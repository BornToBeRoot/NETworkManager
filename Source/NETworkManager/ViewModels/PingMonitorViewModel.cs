using LiveChartsCore;
using LiveChartsCore.Drawing;
using LiveChartsCore.Kernel;
using LiveChartsCore.SkiaSharpView;
using log4net;
using MahApps.Metro.SimpleChildWindow;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Export;
using NETworkManager.Models.Network;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Ping = NETworkManager.Models.Network.Ping;

namespace NETworkManager.ViewModels;

/// <summary>
/// ViewModel for the Ping Monitor feature, representing a single monitored host.
/// </summary>
public class PingMonitorViewModel : ViewModelBase, IPingMonitorHostStatus
{
    #region Contructor, load settings

    /// <summary>
    /// Initializes a new instance of the <see cref="PingMonitorViewModel"/> class.
    /// </summary>
    /// <param name="hostId">The unique identifier for the host.</param>
    /// <param name="removeHostByGuid">Action to remove the host by its GUID.</param>
    /// <param name="host">Tuple containing the IP address and hostname.</param>
    /// <param name="group">The group name the host belongs to.</param>
    /// <param name="method">Method of the check (ICMP or TCP connect).</param>
    /// <param name="port">Port of a TCP check, ignored for ICMP.</param>
    /// <param name="url">URL of an HTTP check, ignored for the other methods.</param>
    /// <param name="httpOptions">Options of an HTTP check from a profile or group, null for the settings (applied on
    ///     every start, like the timeout).</param>
    public PingMonitorViewModel(Guid hostId, Action<Guid> removeHostByGuid,
        (IPAddress ipAddress, string hostname) host, string group, HostMonitorMethod method = HostMonitorMethod.ICMP,
        int port = 0, Uri url = null, HttpCheckOptions httpOptions = null)
    {
        HostId = hostId;
        _removeHostByGuid = removeHostByGuid;

        Url = method == HostMonitorMethod.HTTP ? url : null;
        _httpOptions = httpOptions;

        // HTTP: the URL (the IP address resolved when the host was added can differ from the one the HTTP client
        // connects to, e.g. a CDN), otherwise "hostname # IP address"
        Title = Url != null
            ? UrlText
            : string.IsNullOrEmpty(host.hostname)
                ? host.ipAddress.ToString()
                : $"{host.hostname} # {host.ipAddress}";

        IPAddress = host.ipAddress;
        Hostname = host.hostname;
        Group = group;
        Method = method;
        Port = port;

        InitialTimeChart();

        ExpandHostView = SettingsManager.Current.PingMonitor_ExpandHostView;

        SettingsManager.Current.PropertyChanged += SettingsManager_PropertyChanged;
        AppearanceManager.ThemeResourcesChanged += AppearanceManager_ThemeResourcesChanged;
    }

    #endregion

    #region Variables
    private static readonly ILog Log = LogManager.GetLogger(typeof(PingMonitorViewModel));

    private CancellationTokenSource _cancellationTokenSource;
    private HostMonitor _hostMonitor;
    private int _maxPingValues;
    private bool _updatingAxisFromCode;

    public readonly Guid HostId;
    private readonly Action<Guid> _removeHostByGuid;

    private List<PingInfo> _pingInfoList = [];

    // Status (up / down) with the notification thresholds, see PingMonitorStatusTracker
    private readonly PingMonitorStatusTracker _statusTracker = new();

    // Minimum / average / maximum / jitter of all replies since the start
    private readonly LatencyAccumulator _latency = new();

    // Day on which StatusTimeText was last updated: after midnight it gets the date (long running monitor)
    private DateTime _statusTimeTextDate;

    // Wait time of the running pings (settings apply when the host is started)
    private int _waitTime = SettingsManager.Current.PingMonitor_WaitTime;

    /// <summary>
    /// Gets the method of the check (ICMP or TCP connect), fixed when the host is added.
    /// </summary>
    public HostMonitorMethod Method { get; }

    /// <summary>
    /// Gets the port of a TCP check, 0 for ICMP.
    /// </summary>
    public int Port { get; }

    /// <summary>
    /// Gets the tag shown next to the title, lowercase and technical: "icmp" or "443/tcp".
    /// </summary>
    public string MethodText => Method switch
    {
        HostMonitorMethod.TCP => PingMonitorPortProfile.Format(Port),
        HostMonitorMethod.HTTP => Url.Scheme,
        _ => HostMonitorMethod.ICMP.ToString().ToLowerInvariant()
    };

    /// <summary>
    /// Gets the URL of an HTTP check, null for the other methods.
    /// </summary>
    public Uri Url { get; }

    /// <summary>
    /// Gets whether the host is checked with HTTP(S) (e.g. the URL in the context menu).
    /// </summary>
    public bool IsHttp => Url != null;

    /// <summary>
    /// Gets the URL of an HTTP check as text (title, copy), null for the other methods.
    /// </summary>
    public string UrlText => Url?.AbsoluteUri;

    /// <summary>
    /// Gets the tooltip of the title of an HTTP check: the full URL (the title may be shortened) and the IP address of the
    /// connection that answered the last check (after a redirect the one of its target, behind a proxy the proxy). Null
    /// for the other methods.
    /// </summary>
    public string TitleToolTip => Url == null
        ? null
        : ConnectedIPAddress == null
            ? UrlText
            : $"{UrlText}{Environment.NewLine}{Strings.IPAddress}: {ConnectedIPAddress}{(_usesProxy ? $" ({Strings.Proxy})" : string.Empty)}";

    /// <summary>
    /// Gets the IP address of the connection that answered the last HTTP check (e.g. the load balancer or CDN node; the
    /// proxy if one is used), null for the other methods and before the first connection. The name is resolved by the
    /// request, not when the host is added.
    /// </summary>
    public IPAddress ConnectedIPAddress
    {
        get;
        private set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TitleToolTip));
            OnPropertyChanged(nameof(ShownIPAddress));
        }
    }

    /// <summary>
    /// Gets the IP address of the host (copy): the one it was added with, for HTTP the one of the connection that
    /// answered the last check.
    /// </summary>
    public IPAddress ShownIPAddress => IPAddress ?? ConnectedIPAddress;

    // HTTP: the requests go through a proxy, the connected IP address is the one of the proxy
    private bool _usesProxy;

    // Options of the HTTP check from a profile or group, null for the settings
    private readonly HttpCheckOptions _httpOptions;

    /// <summary>
    /// Gets the options of the running HTTP check (e.g. "GET · 200-399 · Follow redirects"), null for the other methods.
    /// Set when the host is (re)started.
    /// </summary>
    public string HttpCheckText
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(StatusTimeToolTip));
            OnPropertyChanged(nameof(ErrorToolTip));
        }
    }

    /// <summary>
    /// Gets the title of the monitor, typically "Hostname # IP".
    /// </summary>
    public string Title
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
    /// Gets the host display name used as the notification header: the hostname if available,
    /// otherwise the IP address as a fallback. Without a trailing dot (single-label name from DNS like
    /// "gateway." or a hostname entered with a dot).
    /// </summary>
    public string NotificationHostDisplay => Url != null
        ? UrlText
        : DNSClientHelper.SanitizeHostname(Hostname) is { Length: > 0 } hostname
            ? hostname
            : IPAddress.ToString();

    /// <summary>
    /// IP address in the line of a notification ("10.0.0.1 · Up"), null if the title already is the IP address.
    /// </summary>
    public string NotificationIPAddress =>
        Url != null || NotificationHostDisplay == IPAddress.ToString() ? null : IPAddress.ToString();

    /// <summary>
    /// Gets the hostname of the monitored host.
    /// </summary>
    public string Hostname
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
    /// Gets the IP address of the monitored host.
    /// </summary>
    public IPAddress IPAddress
    {
        get;
        private init
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the group the monitored host belongs to.
    /// </summary>
    public string Group
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the ping monitoring is currently running.
    /// </summary>
    public bool IsRunning
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the host is reachable (responds to ping).
    /// </summary>
    public bool IsReachable
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets a value indicating whether the status of the host is not established yet (after the start, until the
    /// success / failure threshold is reached): shown neither as up nor as down.
    /// </summary>
    public bool IsPending
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = true;

    /// <summary>
    /// Gets the time of the last status update.
    /// </summary>
    public DateTime StatusTime
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            _statusTimeTextDate = DateTime.Today;
            OnPropertyChanged();
            OnPropertyChanged(nameof(StatusTimeText));
            OnPropertyChanged(nameof(StatusTimeToolTip));
        }
    }

    /// <summary>
    /// Gets the time of the last status change, with the date if it is not today (long running monitor).
    /// </summary>
    public string StatusTimeText => DateTimeHelper.DateTimeToTimeOrDateTimeString(StatusTime, DateTime.Now);

    /// <summary>
    /// Gets the tooltip text for the connectivity icon, e.g. "Status change: 14:32:05", with the status text of the last
    /// check in a second line (e.g. "Port closed").
    /// </summary>
    public string StatusTimeToolTip => JoinLines($"{Strings.StatusChange}: {StatusTimeText}", StatusText, HttpCheckText);

    /// <summary>
    /// Gets the tooltip of the error icon: the error of the last check, for HTTP with the options of the check.
    /// </summary>
    public string ErrorToolTip => JoinLines(ErrorMessage, HttpCheckText);

    private static string JoinLines(params string[] lines)
    {
        return string.Join(Environment.NewLine, lines.Where(x => !string.IsNullOrEmpty(x)));
    }

    /// <summary>
    /// Gets the status text of the last check, null if there is none (e.g. "Port closed" for a TCP check of a closed
    /// port). Shown in the tooltip, not an error.
    /// </summary>
    public string StatusText
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(StatusTimeToolTip));
        }
    }

    /// <summary>
    /// Gets the status text of a check (null if there is none).
    /// </summary>
    private string GetStatusText(PingInfo info)
    {
        if (info.Method == HostMonitorMethod.TCP)
            return info.Status == IPStatus.DestinationPortUnreachable ? Strings.PortClosed : null;

        if (info.Method != HostMonitorMethod.HTTP || info.HttpStatusCode == null)
            return null;

        // The status code was fine, the content check failed: what was (not) found
        if (info.ContentCheckFailed && _runningHttpOptions != null)
            return GetContentCheckText(_runningHttpOptions, true);

        var statusText = $"HTTP {info.HttpStatusCode} {info.HttpReasonPhrase}".TrimEnd();

        // A redirect although redirects are followed (more than 10, https to http): down, also if 3xx are success
        // status codes - say why
        if (info.Status != IPStatus.Success && info.HttpStatusCode is >= 300 and <= 399 &&
            _runningHttpOptions is { FollowRedirects: true })
            return $"{statusText} · {Strings.RedirectNotFollowed}";

        // Every response, also a success (e.g. 200 vs. 301 with redirects off)
        return statusText;
    }

    // Options of the running HTTP check (profile / group or settings at the start)
    private HttpCheckOptions _runningHttpOptions;

    /// <summary>
    /// Gets the text of the content check: as configured (e.g. 'Body contains "OK"'), or the failure of the check
    /// (e.g. 'Body doesn't contain "OK"', 'Headers contain "X-Maintenance"').
    /// </summary>
    private static string GetContentCheckText(HttpCheckOptions options, bool failed)
    {
        var contains = options.ContentMode == HttpContentMode.Contains ^ failed;

        var format = options.ContentTarget == HttpContentTarget.Headers
            ? contains ? Strings.HttpHeadersContainX : Strings.HttpHeadersDoNotContainX
            : contains ? Strings.HttpBodyContainsX : Strings.HttpBodyDoesNotContainX;

        return string.Format(format, options.Content);
    }

    /// <summary>
    /// Gets the options of an HTTP check as one line, e.g. "GET · 200-399 · Follow redirects · Body contains "OK"".
    /// </summary>
    private static string GetHttpCheckText(HttpCheckOptions options)
    {
        var parts = new List<string> { options.Method.ToString(), options.StatusCodes };

        if (options.FollowRedirects)
            parts.Add(Strings.FollowRedirects);

        if (options.IgnoreCertificateErrors)
            parts.Add(Strings.IgnoreCertificateErrors);

        if (options.HasContentCheck)
            parts.Add(GetContentCheckText(options, false));

        return string.Join(" · ", parts);
    }

    /// <summary>
    /// Gets the localized message of a failed HTTP check (name resolution, connection, TLS, proxy) with the reason of
    /// .NET (e.g. the certificate error), otherwise the message of the error. The host is the one that failed (e.g. a
    /// redirect target or the proxy), otherwise the one of the URL.
    /// </summary>
    private string GetHttpErrorMessage(HttpRequestException ex, string errorMessage)
    {
        var endPoint = HTTPHostMonitorProbe.GetFailedEndPoint(ex);

        var host = endPoint?.Host ?? Url.IdnHost;
        var authority = endPoint == null
            ? Url.Authority
            : $"{(endPoint.Host.Contains(':') ? $"[{endPoint.Host.Trim('[', ']')}]" : endPoint.Host)}:{endPoint.Port}";

        return ex.HttpRequestError switch
        {
            HttpRequestError.NameResolutionError => string.Format(Strings.CouldNotResolveIPAddressFor, host),
            HttpRequestError.ConnectionError =>
                $"{string.Format(Strings.CouldNotConnectToXXXMessage, authority)}{Environment.NewLine}{errorMessage}",
            HttpRequestError.SecureConnectionError => string.Format(Strings.SecureConnectionCouldNotBeEstablishedX,
                errorMessage),
            HttpRequestError.ProxyTunnelError => string.Format(Strings.ConnectionViaProxyFailedX, errorMessage),
            _ => errorMessage
        };
    }

    /// <summary>
    /// Gets the port of a TCP check for the notification line ("443/tcp"), null for ICMP.
    /// </summary>
    public string NotificationPort => Method == HostMonitorMethod.TCP ? PingMonitorPortProfile.Format(Port) : null;

    /// <summary>
    /// Gets or sets the total number of ping packets transmitted.
    /// </summary>
    public int Transmitted
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets the total number of ping packets received.
    /// </summary>
    public int Received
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
    /// Gets or sets the total number of ping packets lost.
    /// </summary>
    public int Lost
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the percentage of packet loss.
    /// </summary>
    public double PacketLoss
    {
        get;
        set
        {
            if (Math.Abs(value - field) < 0.01)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets the round-trip time of the last ping, e.g. "4 ms", "<1 ms", or "-/-" without a reply.
    /// </summary>
    public string TimeText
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
    /// Gets the lowest round-trip time since the start, e.g. "4 ms", "-/-" without a reply.
    /// </summary>
    public string MinimumTimeText => LatencyStatistics.FormatTime(_latency.Minimum);

    /// <summary>
    /// Gets the average round-trip time since the start, e.g. "12 ms", "-/-" without a reply.
    /// </summary>
    public string AverageTimeText => LatencyStatistics.FormatTime(_latency.Average);

    /// <summary>
    /// Gets the highest round-trip time since the start, e.g. "40 ms", "-/-" without a reply.
    /// </summary>
    public string MaximumTimeText => LatencyStatistics.FormatTime(_latency.Maximum);

    /// <summary>
    /// Gets the jitter (average difference of consecutive round-trip times) since the start, "-/-" with less than two
    /// replies.
    /// </summary>
    public string JitterText => LatencyStatistics.FormatTime(_latency.Jitter);

    /// <summary>
    /// Gets the tooltip of the counters: minimum, average, maximum and jitter since the start.
    /// </summary>
    public string StatisticsToolTip =>
        $"{Strings.Minimum}: {MinimumTimeText}{Environment.NewLine}{Strings.AverageTime}: {AverageTimeText}{Environment.NewLine}{Strings.Maximum}: {MaximumTimeText}{Environment.NewLine}{Strings.Jitter}: {JitterText}";

    /// <summary>
    /// Raises the change notifications of the statistics (after a reply or a reset).
    /// </summary>
    private void OnStatisticsChanged()
    {
        OnPropertyChanged(nameof(MinimumTimeText));
        OnPropertyChanged(nameof(AverageTimeText));
        OnPropertyChanged(nameof(MaximumTimeText));
        OnPropertyChanged(nameof(JitterText));
        OnPropertyChanged(nameof(StatisticsToolTip));
    }

    /// <summary>
    /// Occurs when the host went up or down (after the thresholds; not for the initial status). The Ping Monitor shows
    /// one notification for the changes of all hosts within a short time.
    /// </summary>
    public event EventHandler StatusChanged;

    private ObservableCollection<LvlChartsDefaultInfo> _pingValues;

    /// <summary>
    /// Initializes the time chart configuration.
    /// </summary>
    private void InitialTimeChart()
    {
        _pingValues = [];

        var chartColor = ChartColors.Primary;

        Series =
        [
            new LineSeries<LvlChartsDefaultInfo>
            {
                Name = Strings.Time,
                Values = _pingValues,
                Mapping = (info, _) => double.IsNaN(info.Value)
                    ? Coordinate.Empty
                    : new((info.DateTime - _sessionStartTime).TotalSeconds, info.Value),
                GeometrySize = 0,
                LineSmoothness = 0.3,
                DataPadding = new LvcPoint(0, 0),
                Stroke = ChartColors.LineStroke(chartColor),
                Fill = ChartColors.AreaFill(chartColor)
            }
        ];

        PingXAxes =
        [
            new Axis
            {
                Labeler = value => DateTimeHelper.DateTimeToTimeString(
                    _sessionStartTime.AddSeconds(value)),
                TextSize = 10,
                Padding = new Padding(0, 4, 0, 0),
                LabelsPaint = ChartColors.LabelPaint(),
                SeparatorsPaint = ChartColors.SeparatorPaint(),
                MinStep = SettingsManager.Current.PingMonitor_ChartTime / 4.0,
                ForceStepToMin = true
            }
        ];

        PingYAxes =
        [
            new Axis
            {
                MinLimit = 0,
                MinStep = 25,
                ForceStepToMin = true,
                Labeler = value => $"{value} ms",
                TextSize = 11,
                Padding = new Padding(4, 0),
                LabelsPaint = ChartColors.LabelPaint(),
                SeparatorsPaint = ChartColors.SeparatorPaint()
            }
        ];

        PingXAxes[0].PropertyChanged += (_, args) =>
        {
            if (_updatingAxisFromCode)
                return;

            if (args.PropertyName is not (nameof(Axis.MinLimit) or nameof(Axis.MaxLimit)))
                return;

            IsLiveMode = false;

            var axis = PingXAxes[0];
            if (axis.MinLimit.HasValue && axis.MaxLimit.HasValue)
            {
                _updatingAxisFromCode = true;
                axis.MinStep = (axis.MaxLimit.Value - axis.MinLimit.Value) / 4.0;
                _updatingAxisFromCode = false;
            }
        };
    }

    /// <summary>
    /// Gets or sets the series collection for the chart.
    /// </summary>
    public ISeries[] Series { get; private set; }

    /// <summary>
    /// Gets the X-axes configuration for the ping time chart.
    /// </summary>
    public Axis[] PingXAxes { get; private set; }

    /// <summary>
    /// Gets the Y-axes configuration for the ping time chart.
    /// </summary>
    public Axis[] PingYAxes { get; private set; }

    /// <summary>
    /// Gets or sets a value indicating whether the chart is in live (auto-scrolling) mode.
    /// </summary>
    public bool IsLiveMode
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
    /// Gets the error message of the last ping, if it failed with an error (e.g. no network). Cleared by the next ping
    /// without an error.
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
            OnPropertyChanged(nameof(ErrorToolTip));
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the error message is displayed (instead of the status icon).
    /// </summary>
    public bool IsErrorMessageDisplayed
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the host view is expanded.
    /// </summary>
    public bool ExpandHostView
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #region ICommands & Actions

    /// <summary>
    /// Gets the command to start or stop the ping monitoring.
    /// </summary>
    public ICommand PingCommand => new RelayCommand(_ => PingAction());

    /// <summary>
    /// Action to start or stop the ping monitoring.
    /// </summary>
    private void PingAction()
    {
        if (IsRunning)
            Stop();
        else
            Start();
    }

    /// <summary>
    /// Gets the command to close the monitor and remove the host.
    /// </summary>
    public ICommand CloseCommand => new RelayCommand(_ => CloseAction());

    private void CloseAction()
    {
        _removeHostByGuid(HostId);
    }

    /// <summary>
    /// Gets the command to open the host in another application (e.g. Port Scanner, Remote Desktop).
    /// </summary>
    public ICommand RedirectDataToApplicationCommand => new RelayCommand(RedirectDataToApplicationAction);

    private void RedirectDataToApplicationAction(object name)
    {
        if (name is not ApplicationName applicationName)
            return;

        // The hostname (without a trailing dot from DNS), otherwise the IP address
        var host = DNSClientHelper.SanitizeHostname(Hostname) is { Length: > 0 } hostname
            ? hostname
            : ShownIPAddress?.ToString();

        // A TCP host opens the Port Scanner with its port, an HTTP host with the port of its URL; an HTTP host opens the
        // Web Console with its URL
        NavigationManager.Open(applicationName switch
        {
            ApplicationName.WebConsole when Url != null => new ApplicationRequest(applicationName)
                { Target = Url.AbsoluteUri },
            ApplicationName.PortScanner when Method == HostMonitorMethod.TCP => new PortScannerRequest
                { Target = host, Ports = Port.ToString(CultureInfo.InvariantCulture) },
            ApplicationName.PortScanner when Url != null => new PortScannerRequest
                { Target = host, Ports = Url.Port.ToString(CultureInfo.InvariantCulture) },
            _ => new ApplicationRequest(applicationName) { Target = host }
        });
    }

    /// <summary>
    /// Gets the command to export the ping monitoring results of this host.
    /// </summary>
    public ICommand ExportCommand => new RelayCommand(_ => ExportAction());

    private void ExportAction()
    {
        _ = Export();
    }

    /// <summary>
    /// Gets the command to return the chart to live (auto-scrolling) mode.
    /// </summary>
    public ICommand GoLiveCommand => new RelayCommand(_ => GoLiveAction());

    private void GoLiveAction()
    {
        IsLiveMode = true;

        // Samples received while inspecting were not added to the chart, so rebuild the
        // rolling buffer from the most recent history to resume at the current time.
        var recent = _pingInfoList
            .Skip(Math.Max(0, _pingInfoList.Count - _maxPingValues))
            .Select(info => new LvlChartsDefaultInfo(
                info.Timestamp, info.Status == IPStatus.Success ? info.Time : double.NaN));

        _pingValues = new ObservableCollection<LvlChartsDefaultInfo>(recent);
        ((LineSeries<LvlChartsDefaultInfo>)Series[0]).Values = _pingValues;

        UpdateXAxisWindow(DateTime.Now);
        UpdateYAxis();
    }

    #endregion

    #region Methods

    /// <summary>
    /// Starts the ping monitoring.
    /// </summary>
    public void Start()
    {
        // The previous run must have ended (Stopped) - otherwise two loops would update this host
        if (IsRunning)
            return;

        IsErrorMessageDisplayed = false;
        ErrorMessage = null;
        StatusText = null;
        IsRunning = true;
        IsLiveMode = true;

        // Reset history
        _pingInfoList = [];

        // Reset the latest results
        StatusTime = DateTime.Now;
        Transmitted = 0;
        Received = 0;
        Lost = 0;
        PacketLoss = 0;
        TimeText = "-/-";
        _latency.Reset();
        OnStatisticsChanged();

        // The status is established again (silently, pending until then). IsReachable is cleared too, so the state of
        // the previous run can't linger.
        _statusTracker.Reset();
        IsPending = true;
        IsReachable = false;

        // Settings of the ping apply when the host is (re)started
        _waitTime = Method switch
        {
            HostMonitorMethod.TCP => SettingsManager.Current.PingMonitor_TCPWaitTime,
            // Seconds (HTTP), milliseconds (ICMP / TCP)
            HostMonitorMethod.HTTP => SettingsManager.Current.PingMonitor_HTTPWaitTime * 1000,
            _ => SettingsManager.Current.PingMonitor_WaitTime
        };

        // Reset chart
        _sessionStartTime = DateTime.Now;
        ResetTimeChart();

        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = new CancellationTokenSource();

        UpdateMaxPingValues();

        // HTTP: the options of the profile / group, otherwise the current settings (shown in the status tooltip)
        _runningHttpOptions = Url != null
            ? _httpOptions ?? NETworkManager.Profiles.Application.PingMonitor.GetHttpOptions(SettingsManager.Current)
            : null;
        HttpCheckText = _runningHttpOptions != null ? GetHttpCheckText(_runningHttpOptions) : null;
        // Set in the background once the monitor runs (proxy auto-detection can take seconds)
        _usesProxy = false;

        IHostMonitorProbe probe;

        try
        {
            probe = Method switch
            {
                HostMonitorMethod.TCP => new TCPHostMonitorProbe(IPAddress, Port,
                    SettingsManager.Current.PingMonitor_TCPTimeout),
                HostMonitorMethod.HTTP => new HTTPHostMonitorProbe(Url,
                    SettingsManager.Current.PingMonitor_HTTPTimeout * 1000, _runningHttpOptions),
                _ => new ICMPHostMonitorProbe(IPAddress, SettingsManager.Current.PingMonitor_Timeout,
                    GlobalStaticConfiguration.LimitICMPBuffer(SettingsManager.Current.PingMonitor_Buffer),
                    SettingsManager.Current.PingMonitor_TTL, SettingsManager.Current.PingMonitor_DontFragment)
            };
        }
        catch (ArgumentException ex)
        {
            // E.g. invalid status codes of a hand-edited settings / profile file: shown, the host stays paused
            Log.Error($"Could not start the check of {Title}", ex);

            ErrorMessage = Method switch
            {
                HostMonitorMethod.TCP => Strings.EnterValidPortOrPortProfile,
                HostMonitorMethod.HTTP => HttpStatusCodeList.TryParse(_runningHttpOptions.StatusCodes, out _)
                    ? Strings.HeadRequestHasNoBodyMessage
                    : Strings.EnterValidHttpStatusCodes,
                _ => ex.Message
            };
            IsErrorMessageDisplayed = true;
            IsRunning = false;
            IsPending = false;

            return;
        }

        // The known hostname (typed, from DNS or resolved before) is kept, the PTR record is only resolved without one
        _hostMonitor = new HostMonitor(IPAddress, Hostname, probe)
        {
            WaitTime = _waitTime
        };

        _hostMonitor.PingReceived += HostMonitor_PingReceived;
        _hostMonitor.HostnameResolved += HostMonitor_HostnameResolved;
        _hostMonitor.Stopped += HostMonitor_Stopped;

        _hostMonitor.Start(_cancellationTokenSource.Token);

        if (Url != null)
            _ = UpdateUsesProxyAsync(Url, _hostMonitor);
    }

    /// <summary>
    /// Checks in the background if the requests of an HTTP check go through a proxy (shown in the tooltip of the title):
    /// the system proxy can be detected automatically (WPAD / PAC script), which can take seconds.
    /// </summary>
    /// <param name="url">URL of the check.</param>
    /// <param name="hostMonitor">Monitor of the run (a restart checks again).</param>
    private async Task UpdateUsesProxyAsync(Uri url, HostMonitor hostMonitor)
    {
        var usesProxy = await Task.Run(() => HTTPHostMonitorProbe.UsesProxy(url));

        // Back on the UI thread; a later run has its own check
        if (!ReferenceEquals(hostMonitor, _hostMonitor))
            return;

        _usesProxy = usesProxy;
        OnPropertyChanged(nameof(TitleToolTip));
    }

    /// <summary>
    /// Stops the ping monitoring.
    /// </summary>
    public void Stop()
    {
        if (!IsRunning)
            return;

        _cancellationTokenSource?.Cancel();

        // Paused right away (the button switches, Resume works at once); the last events of the stopping monitor are
        // ignored (sender is no longer _hostMonitor)
        _hostMonitor = null;
        IsRunning = false;

        // The error of the last check (e.g. the network adapter is disabled) belongs to the run: paused shows the paused
        // icon, not the error icon. An error that stopped the monitor (HostMonitor_Stopped) or the start is kept.
        IsErrorMessageDisplayed = false;
        ErrorMessage = null;
    }

    private DateTime _sessionStartTime;

    private void ResetTimeChart()
    {
        if (_pingValues == null)
            return;

        _pingValues.Clear();
        UpdateXAxisWindow(DateTime.Now);
    }

    private void UpdateXAxisWindow(DateTime now)
    {
        _updatingAxisFromCode = true;
        var axis = PingXAxes[0];
        var chartTime = SettingsManager.Current.PingMonitor_ChartTime;
        var elapsed = (now - _sessionStartTime).TotalSeconds;
        axis.MinStep = chartTime / 4.0;
        axis.MinLimit = elapsed - chartTime;
        axis.MaxLimit = elapsed;
        _updatingAxisFromCode = false;
    }

    /// <summary>
    /// Exports the ping monitoring results to a file.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public Task Export()
    {
        var childWindow = new ExportChildWindow();

        var childWindowViewModel = new ExportViewModel(async instance =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;

            try
            {
                // Copied on the UI thread (the history is updated there while pinging), exported in the background
                var results = _pingInfoList.ToList();

                await Task.Run(() => ExportManager.Export(instance.FilePath, instance.FileType, results, Method));
            }
            catch (Exception ex)
            {
                Log.Error("Error while exporting data as " + instance.FileType, ex);

                await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error,
                   Strings.AnErrorOccurredWhileExportingTheData + Environment.NewLine +
                   Environment.NewLine + ex.Message, ChildWindowIcon.Error);
            }

            SettingsManager.Current.PingMonitor_ExportFileType = instance.FileType;
            SettingsManager.Current.PingMonitor_ExportFilePath = instance.FilePath;
        }, _ =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;
        }, [
            ExportFileType.Csv, ExportFileType.Xml, ExportFileType.Json
        ], false,
        SettingsManager.Current.PingMonitor_ExportFileType,
        SettingsManager.Current.PingMonitor_ExportFilePath);

        childWindow.Title = Strings.Export;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.Current.IsChildWindowOpen = true;

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    #endregion

    #region Events

    /// <summary>
    /// Handles the PingReceived event (thread pool thread): the ping is processed on the UI thread, where every state of
    /// this host is changed (statistics, status, history, chart), so nothing is changed concurrently.
    /// </summary>
    /// <param name="sender">The host monitor that sent the ping.</param>
    /// <param name="e">The <see cref="PingReceivedArgs"/> instance containing the event data.</param>
    private void HostMonitor_PingReceived(object sender, PingReceivedArgs e)
    {
        // Null exception may occur when the application is closing
        Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
        {
            // A late ping of a previous run (or of a closed host)
            if (!ReferenceEquals(sender, _hostMonitor))
                return;

            OnPingReceived(e);
        });
    }

    /// <summary>
    /// Shows the time of the last status change with the date once a day passed (long running monitor). Called for
    /// every ping and by the view when the tooltip / context menu opens (a paused host gets no pings).
    /// </summary>
    public void RefreshStatusTimeText()
    {
        if (_statusTimeTextDate == DateTime.Today)
            return;

        _statusTimeTextDate = DateTime.Today;
        OnPropertyChanged(nameof(StatusTimeText));
        OnPropertyChanged(nameof(StatusTimeToolTip));
    }

    /// <summary>
    /// Updates statistics, status, history and the chart with a ping. Runs on the UI thread.
    /// </summary>
    /// <param name="e">The <see cref="PingReceivedArgs"/> instance containing the event data.</param>
    private void OnPingReceived(PingReceivedArgs e)
    {
        // A check that failed with an error has no method / port (HostMonitor) - the export and the status text need it
        e.Args.Method ??= Method;

        if (Method == HostMonitorMethod.TCP)
            e.Args.Port ??= Port;

        if (Url != null)
        {
            e.Args.Url ??= Url.AbsoluteUri;

            if (e.Args.IPAddress != null)
                ConnectedIPAddress = e.Args.IPAddress;
        }

        RefreshStatusTimeText();

        // Calculate statistics
        Transmitted++;

        var success = e.Args.Status == IPStatus.Success;

        if (success)
        {
            Received++;

            _latency.Add(e.Args.Time);
            OnStatisticsChanged();
        }
        else
        {
            Lost++;
        }

        var change = _statusTracker.Add(success, SettingsManager.Current.PingMonitor_NotificationSuccessThreshold,
            SettingsManager.Current.PingMonitor_NotificationFailureThreshold);

        if (change != PingMonitorStatusChange.None)
        {
            StatusTime = DateTime.Now;
            IsReachable = _statusTracker.IsReachable;
            IsPending = false;
        }

        // The initial status is established silently, only later changes are notified (combined by the Ping Monitor)
        if (change is PingMonitorStatusChange.Up or PingMonitorStatusChange.Down)
            StatusChanged?.Invoke(this, EventArgs.Empty);

        var timeInfo = new LvlChartsDefaultInfo(e.Args.Timestamp, success ? e.Args.Time : double.NaN);

        PacketLoss = Math.Round((double)Lost / Transmitted * 100, 2);
        TimeText = Ping.TimeToString(e.Args.Status, e.Args.Time);

        // A ping that failed with an error (e.g. no network) is counted as lost, the host keeps being pinged. The error
        // is shown (status icon tooltip) until a ping works again.
        StatusText = GetStatusText(e.Args);
        ErrorMessage = e.Error is HttpRequestException httpRequestException && Url != null
            ? GetHttpErrorMessage(httpRequestException, e.ErrorMessage)
            : e.ErrorMessage;
        IsErrorMessageDisplayed = e.ErrorMessage != null;

        // Add to history, limited by age (PingMonitor_HistoryHours)
        _pingInfoList.Add(e.Args);
        PingMonitorHistory.Trim(_pingInfoList, DateTime.Now,
            TimeSpan.FromHours(SettingsManager.Current.PingMonitor_HistoryHours));

        // While the user is inspecting the chart (zoomed/panned, i.e. not live), keep
        // the chart frozen: ignore new samples here so the view does not move and the
        // buffer does not grow. The sample is still recorded in the history above and
        // becomes visible again when the user returns to live mode (see GoLiveAction).
        if (!IsLiveMode)
            return;

        _pingValues.Add(timeInfo);
        if (_pingValues.Count > _maxPingValues)
            _pingValues.RemoveAt(0);

        UpdateXAxisWindow(timeInfo.DateTime);
        UpdateYAxis();
    }

    /// <summary>
    /// Handles the Stopped event of the host monitor (paused, closed or an unexpected error).
    /// </summary>
    /// <param name="sender">The host monitor that stopped.</param>
    /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
    private void HostMonitor_Stopped(object sender, EventArgs e)
    {
        // After the pings of this run (same priority, processed in order)
        Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
        {
            if (!ReferenceEquals(sender, _hostMonitor))
                return;

            IsRunning = false;

            // Stopped by an unexpected error (not paused / closed): show why instead of a silent "paused"
            if (sender is HostMonitor { StopErrorMessage: { } errorMessage })
            {
                ErrorMessage = errorMessage;
                IsErrorMessageDisplayed = true;
            }
        });
    }

    /// <summary>
    /// Handles the HostnameResolved event (only raised without a known hostname). Updates the hostname and title.
    /// </summary>
    /// <param name="sender">The host monitor that resolved the hostname.</param>
    /// <param name="e">The <see cref="HostnameArgs"/> instance containing the event data.</param>
    private void HostMonitor_HostnameResolved(object sender, HostnameArgs e)
    {
        Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
        {
            if (!ReferenceEquals(sender, _hostMonitor))
                return;

            // HTTP: the title stays the URL, the DNS name is shown in its tooltip
            if (Url == null)
                Title = $"{DNSClientHelper.SanitizeHostname(e.Hostname)} # {IPAddress}";

            Hostname = e.Hostname;
            OnPropertyChanged(nameof(TitleToolTip));
        });
    }

    /// <summary>
    /// Unsubscribes from global settings and theme changes. Must be called when the host is removed,
    /// so this transient view model is not kept alive by the long-lived settings singleton.
    /// </summary>
    public void Cleanup()
    {
        // Late events of the (stopped) monitor are ignored
        _hostMonitor = null;

        SettingsManager.Current.PropertyChanged -= SettingsManager_PropertyChanged;
        AppearanceManager.ThemeResourcesChanged -= AppearanceManager_ThemeResourcesChanged;
    }

    /// <summary>
    /// Colors of the chart for the new theme (the paints don't follow the theme).
    /// </summary>
    private void AppearanceManager_ThemeResourcesChanged(object sender, EventArgs e)
    {
        var chartColor = ChartColors.Primary;

        if (Series[0] is LineSeries<LvlChartsDefaultInfo> series)
        {
            series.Stroke = ChartColors.LineStroke(chartColor);
            series.Fill = ChartColors.AreaFill(chartColor);
        }

        ChartColors.ApplyAxisColors(PingXAxes[0]);
        ChartColors.ApplyAxisColors(PingYAxes[0]);
    }

    private void SettingsManager_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(SettingsInfo.PingMonitor_ChartTime):
                UpdateMaxPingValues();
                if (IsRunning && IsLiveMode)
                    UpdateXAxisWindow(DateTime.Now);
                break;
        }
    }

    /// <summary>
    /// Extra share of samples kept beyond the visible window so the chart has a little
    /// off-screen history (smoother left edge while live + minor pan-back headroom).
    /// </summary>
    private const double PingValuesHeadroom = 1.1;

    private void UpdateMaxPingValues()
    {
        // With the wait time of the running pings (a changed setting applies when the host is started again)
        var visibleValues = (double)SettingsManager.Current.PingMonitor_ChartTime * 1000 / _waitTime;

        _maxPingValues = (int)Math.Ceiling(visibleValues * PingValuesHeadroom);
    }

    /// <summary>
    /// Rescales the Y axis to the current values. The step is derived from a 20% padded
    /// max and MaxLimit is set to step * 3, so the 4th label lands exactly on MaxLimit and
    /// is never cut off by rounding.
    /// </summary>
    private void UpdateYAxis()
    {
        var maxVal = _pingValues.Where(p => !double.IsNaN(p.Value)).Select(p => p.Value).DefaultIfEmpty(0).Max();
        if (!(maxVal > 0))
            return;

        var yAxis = PingYAxes[0];
        var step = Math.Ceiling(maxVal * 1.2 / 3.0);
        yAxis.MinStep = step;
        yAxis.MaxLimit = step * 3;
    }

    #endregion
}
