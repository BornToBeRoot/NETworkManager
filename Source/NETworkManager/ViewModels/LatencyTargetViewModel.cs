using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using LiveChartsCore;
using LiveChartsCore.Kernel.Sketches;
using log4net;
using NETworkManager.Charts;
using NETworkManager.Controls;
using NETworkManager.Localization;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Network;
using NETworkManager.Navigation;
using NETworkManager.Settings;
using NETworkManager.Utilities.WPF;
using NETworkManager.Utilities;

namespace NETworkManager.ViewModels;

/// <summary>
/// One target of the latency widget: resolves the host, pings it in a loop while the widget runs and keeps
/// the pings of the last minute for the value, the statistics and the chart.
/// </summary>
public class LatencyTargetViewModel : ViewModelBase
{
    #region Variables

    private static readonly ILog Log = LogManager.GetLogger(typeof(LatencyTargetViewModel));


    // Range of the interval in seconds (Settings > Dashboard > Latency)
    public const int MinInterval = 1;
    public const int MaxInterval = 10;

    // All times are UTC: a clock change (daylight saving time, NTP correction) doesn't move the time window

    /// <summary>
    /// Pings in the time window (<see cref="GlobalStaticConfiguration.Dashboard_LatencyWindow" />), the oldest
    /// first.
    /// </summary>
    private readonly List<LatencySample> _samples = [];

    /// <summary>
    /// Chart of the pings in the time window (round-trip time, a gap for a lost ping).
    /// </summary>
    private readonly LiveTimeChart _chart;

    /// <summary>
    /// Gets the name of the target (the host if no name is configured).
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the host name or IP address of the target ("Gateway" for the default gateway, see
    /// <see cref="ResolvedIPAddress" />).
    /// </summary>
    public string Host { get; }

    /// <summary>
    /// Gets the target of the settings (the widget keeps the target when the list changes and it is the same),
    /// <c>null</c> for the default gateway.
    /// </summary>
    public LatencyTargetInfo Info { get; }

    /// <summary>
    /// Gets a value indicating whether the default gateway is pinged (setting <c>Dashboard_LatencyPingGateway</c>,
    /// detected when the pings start, see <see cref="ResolvedIPAddress" />).
    /// </summary>
    public bool IsGateway => Info == null;

    /// <summary>
    /// Gets the pinged IP address (resolved from the host), <c>null</c> before it is resolved.
    /// </summary>
    public string ResolvedIPAddress
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets the value shown in the widget: the round-trip time of the last ping, the status of a failed ping or
    /// <c>-/-</c>.
    /// </summary>
    public string Value
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = "-/-";

    /// <summary>
    /// Gets the status of the target (dot in front of the name).
    /// </summary>
    public StatusLevel StatusLevel
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets the error why the target is not pinged (the host name could not be resolved), <c>null</c> otherwise.
    /// </summary>
    public string ErrorMessage
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets the statistics of the pings in the time window (tooltip).
    /// </summary>
    public LatencyStatisticsInfo Statistics
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = LatencyStatistics.Calculate([]);

    /// <summary>
    /// Gets the series of the chart.
    /// </summary>
    public ISeries[] Series => _chart.Series;

    /// <summary>
    /// Gets the X axis of the chart.
    /// </summary>
    public ICartesianAxis[] XAxes => _chart.XAxes;

    /// <summary>
    /// Gets the Y axis of the chart (from 0 ms).
    /// </summary>
    public ICartesianAxis[] YAxes => _chart.YAxes;

    #endregion

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="LatencyTargetViewModel" /> class.
    /// </summary>
    /// <param name="info">Target of the settings, <c>null</c> for the default gateway.</param>
    public LatencyTargetViewModel(LatencyTargetInfo info)
    {
        Info = info;
        Host = IsGateway ? Strings.Gateway : info.Host?.Trim();
        Name = IsGateway || string.IsNullOrWhiteSpace(info.Name) ? Host : info.Name.Trim();

        _chart = new LiveTimeChart(Name, GlobalStaticConfiguration.Dashboard_LatencyWindow);
    }

    #endregion

    #region ICommands & Actions

    /// <summary>
    /// Gets the command to open the host in another tool (context menu, parameter: <see cref="ApplicationName" />).
    /// </summary>
    public ICommand OpenCommand => new RelayCommand(parameter =>
    {
        if (parameter is ApplicationName application && Target != null)
            NavigationManager.Open(application, Target);
    }, _ => Target != null);

    /// <summary>
    /// Gets the command to copy the host.
    /// </summary>
    public ICommand CopyCommand => new RelayCommand(_ => ClipboardHelper.SetClipboard(Target), _ => Target != null);

    /// <summary>
    /// Host that is opened / copied: the host, or the detected IP address of the gateway (<c>null</c> before it is
    /// detected).
    /// </summary>
    private string Target => IsGateway ? ResolvedIPAddress : Host;

    #endregion

    #region Methods

    /// <summary>
    /// Resolves the host and pings it until the token is canceled.
    /// </summary>
    /// <param name="keepHistory">Keep the pings of the last minute (resumed after a pause, e.g. another tool was
    ///     shown): the pause is a gap in the chart and doesn't count as lost pings. Otherwise they are removed (e.g.
    ///     after a network change the latencies of another route would be mixed).</param>
    /// <param name="cancellationToken">Stops the pings (dashboard hidden, check disabled, network changed).</param>
    public async Task RunAsync(bool keepHistory, CancellationToken cancellationToken)
    {
        if (keepHistory)
            ResumeHistory();
        else
            ClearHistory();

        try
        {
            var ipAddress = await ResolveAsync(cancellationToken);

            // Not resolved (e.g. the DNS server of a new network is not reachable yet right after a network change):
            // try again until it works, 5, 15, 30 s, then every minute (the error is shown meanwhile)
            for (var failedAttempts = 1; ipAddress == null; failedAttempts++)
            {
                await Task.Delay(LatencyStatistics.GetRetryDelay(failedAttempts), cancellationToken);

                ipAddress = await ResolveAsync(cancellationToken);
            }

            var buffer = new byte[GlobalStaticConfiguration.Dashboard_PingBuffer];

            while (!cancellationToken.IsCancellationRequested)
            {
                PingInfo pingInfo;

                try
                {
                    // Continues on the UI thread (the values are bound)
                    pingInfo = await PingProbe.PingAsync(ipAddress, GlobalStaticConfiguration.Dashboard_PingTimeout, 1,
                        buffer, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // An unexpected error is a failed ping: the loop goes on (the task is not awaited by anyone)
                    Log.Error($"Latency: ping of {ipAddress} failed.", ex);
                    pingInfo = new PingInfo(DateTime.UtcNow, ipAddress, System.Net.NetworkInformation.IPStatus.Unknown);
                }

                if (cancellationToken.IsCancellationRequested)
                    return;

                AddSample(new LatencySample(DateTime.UtcNow, pingInfo.Status == System.Net.NetworkInformation.IPStatus.Success,
                    pingInfo.Time), pingInfo.Status);

                // Range of the settings (a value edited in the settings file: no tight loop, no invalid delay)
                await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(SettingsManager.Current.Dashboard_LatencyInterval,
                    MinInterval, MaxInterval)), cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Stopped
        }
        catch (Exception ex)
        {
            // Not expected (ping and lookup errors are handled above): the task is not awaited by anyone, so log it
            // instead of losing it - this target stops until the pings start again (e.g. the dashboard is shown again)
            Log.Error($"Latency: pinging {Host} stopped.", ex);
        }
    }

    /// <summary>
    /// Resolves the host name with the DNS settings of the application (an IP address is used as it is).
    /// </summary>
    /// <returns>IP address, <c>null</c> if the host name could not be resolved (the error is shown).</returns>
    private async Task<IPAddress> ResolveAsync(CancellationToken cancellationToken)
    {
        if (IsGateway)
            return await DetectGatewayAsync(cancellationToken);

        if (IPAddress.TryParse(Host, out var ipAddress))
        {
            ResolvedIPAddress = ipAddress.ToString();
            return ipAddress;
        }

        string error;

        try
        {
            var dnsResult = await DNSClientHelper.ResolveAorAaaaAsync(Host,
                SettingsManager.Current.Network_ResolveHostnamePreferIPv4);

            cancellationToken.ThrowIfCancellationRequested();

            if (!dnsResult.HasError)
            {
                ErrorMessage = null;
                ResolvedIPAddress = dnsResult.Value.ToString();

                // Status from the pings of the time window again (not red until the next ping)
                UpdateStatistics();

                return dnsResult.Value;
            }

            error = DNSClientHelper.FormatDNSClientResultError(Host, dnsResult);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // E.g. the DNS client is not configured: an error like a failed lookup (the task is not awaited by anyone)
            Log.Error($"Latency: resolving {Host} failed.", ex);

            error = string.Format(Strings.CouldNotResolveIPAddressFor, Host);
        }

        // Stopped meanwhile (the lookup can't be canceled): a new run may already use this target, its values stay
        cancellationToken.ThrowIfCancellationRequested();

        // Resolved again later (see RunAsync); no IP address, value, statistics or chart of an earlier run next to the
        // error (e.g. resumed after a pause while the DNS server doesn't work)
        ClearHistory();

        ErrorMessage = error;
        StatusLevel = StatusLevel.Error;

        Log.Warn($"Latency: {ErrorMessage}");

        return null;
    }

    /// <summary>
    /// Detects the default gateway of the network adapter that is used for the internet (route to the public IPv4
    /// address of the network connection settings), like the network connection check.
    /// </summary>
    /// <returns>Gateway, <c>null</c> if there is none (e.g. a VPN without a gateway; shown as information, detected
    ///     again later).</returns>
    private async Task<IPAddress> DetectGatewayAsync(CancellationToken cancellationToken)
    {
        IPAddress gateway = null;

        try
        {
            var remote = IPAddress.TryParse(SettingsManager.Current.Dashboard_PublicIPv4Address, out var address)
                ? address
                : IPAddress.Parse(GlobalStaticConfiguration.Dashboard_PublicIPv4Address);

            gateway = await NetworkInterface.DetectGatewayBasedOnRoutingAsync(remote);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Error("Latency: detecting the default gateway failed.", ex);
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (gateway != null)
        {
            ErrorMessage = null;
            ResolvedIPAddress = gateway.ToString();
            UpdateStatistics();

            return gateway;
        }

        // Not an error of the target: gray, like the network connection without a gateway (no values of the gateway
        // of an earlier network)
        ClearHistory();

        ErrorMessage = Strings.ConnectionCheckReason_NoGateway;

        return null;
    }

    /// <summary>
    /// Adds a ping: updates the value, the status, the statistics and the chart.
    /// </summary>
    /// <param name="sample">Ping.</param>
    /// <param name="status">Status of the ping (shown if it failed).</param>
    private void AddSample(LatencySample sample, System.Net.NetworkInformation.IPStatus status)
    {
        _samples.Add(sample);
        _chart.Add(sample.Timestamp, sample.IsSuccess ? sample.Time : null);

        LatencyStatistics.RemoveOutdated(_samples, sample.Timestamp, GlobalStaticConfiguration.Dashboard_LatencyWindow);

        Value = sample.IsSuccess
            ? FormatTime(sample.Time)
            : ResourceTranslator.Translate(ResourceIdentifier.IPStatus, status);

        UpdateStatistics();
    }

    /// <summary>
    /// Continues after a pause: removes the pings older than the time window and ends the line of the chart at the
    /// last ping (a gap until the next one). The last value stays until the next ping, unless it is outside the
    /// window.
    /// </summary>
    private void ResumeHistory()
    {
        ErrorMessage = null;

        LatencyStatistics.RemoveOutdated(_samples, DateTime.UtcNow, GlobalStaticConfiguration.Dashboard_LatencyWindow);
        _chart.Resume();

        if (_samples.Count == 0)
            Value = "-/-";

        UpdateStatistics();
    }

    /// <summary>
    /// Updates the status dot and the statistics from the pings in the time window.
    /// </summary>
    private void UpdateStatistics()
    {
        StatusLevel = LatencyStatistics.GetState(_samples) switch
        {
            LatencyState.Ok => StatusLevel.Success,
            LatencyState.Lost => StatusLevel.Warning,
            LatencyState.Failed => StatusLevel.Error,
            _ => StatusLevel.None
        };

        Statistics = LatencyStatistics.Calculate(_samples);
    }

    /// <summary>
    /// Shows samples without pinging (screenshot mode).
    /// </summary>
    /// <param name="samples">Pings, the oldest first.</param>
    public void SetSamples(IEnumerable<LatencySample> samples)
    {
        ClearHistory();

        // Host is "Gateway" for the gateway: a sample IP address to open / copy (context menu)
        ResolvedIPAddress = IsGateway ? ScreenshotData.RouterIPv4 : Host;

        foreach (var sample in samples)
            AddSample(sample, sample.IsSuccess
                ? System.Net.NetworkInformation.IPStatus.Success
                : System.Net.NetworkInformation.IPStatus.TimedOut);
    }

    /// <summary>
    /// Applies the chart colors of the current theme.
    /// </summary>
    public void ApplyChartColors()
    {
        _chart.ApplyColors();
    }

    /// <summary>
    /// Text of the copy all button: name, host, IP address, last value and statistics. The host and the IP address
    /// are only added if they differ from the name (a target without a name, the gateway).
    /// </summary>
    public string ToCopyText()
    {
        var details = new List<string>();

        // The host of the gateway is its name, a target without a name is named after its host
        if (!IsGateway && Host != Name)
            details.Add(Host);

        if (ResolvedIPAddress != null && ResolvedIPAddress != Host)
            details.Add(ResolvedIPAddress);

        var label = details.Count == 0 ? Name : $"{Name} ({string.Join(", ", details)})";
        var value = ErrorMessage ?? Value;
        var stats = Statistics;

        return stats.Count == 0
            ? $"{label}: {value}"
            : $"{label}: {value} - {Strings.Minimum} {FormatTime(stats.Minimum)}, " +
              $"{Strings.AverageTime} {FormatTime(stats.Average)}, " +
              $"{Strings.Maximum} {FormatTime(stats.Maximum)}, " +
              $"{Strings.PacketLoss} {stats.PacketLoss.ToString("F0", CultureInfo.CurrentCulture)} %";
    }

    // Like the tooltip (LatencyTimeToStringConverter): "<1 ms" for the gateway
    private static string FormatTime(double? milliseconds) => LatencyStatistics.FormatTime(milliseconds);

    /// <summary>
    /// Removes the pings, the value, the status and the error (e.g. the check was disabled).
    /// </summary>
    public void ClearHistory()
    {
        _samples.Clear();
        _chart.Clear();

        Value = "-/-";
        StatusLevel = StatusLevel.None;
        ErrorMessage = null;
        ResolvedIPAddress = null;
        Statistics = LatencyStatistics.Calculate([]);
    }

    #endregion
}
