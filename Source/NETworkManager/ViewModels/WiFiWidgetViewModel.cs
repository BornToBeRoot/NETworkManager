using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using LiveChartsCore;
using LiveChartsCore.Kernel.Sketches;
using log4net;
using NETworkManager.Appearance;
using NETworkManager.Charts;
using NETworkManager.Controls;
using NETworkManager.Converters;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Network;
using NETworkManager.Navigation;
using NETworkManager.Settings;
using NETworkManager.Utilities.WPF;
using NETworkManager.Utilities;
using Windows.System;

namespace NETworkManager.ViewModels;

/// <summary>
/// View model for the WiFi widget: reads the current WiFi connection (no scan) live while the dashboard is shown and
/// keeps the signal quality of the last minute for the chart. The dashboard starts and stops it (<see cref="Start" />,
/// <see cref="Stop" />).
/// </summary>
public class WiFiWidgetViewModel : ViewModelBase
{
    #region Variables

    private static readonly ILog Log = LogManager.GetLogger(typeof(WiFiWidgetViewModel));

    /// <summary>
    /// Stops the reads, <c>null</c> while the widget doesn't run.
    /// </summary>
    private CancellationTokenSource _cancellationTokenSource;

    /// <summary>
    /// SSID of the last read with a connection (kept while not connected): the chart is removed when the adapter
    /// connects to another network, not on every network change (e.g. a VPN) and not when it roams to another access
    /// point of the same network (the signal before and after is of interest).
    /// </summary>
    private string _lastSsid;

    /// <summary>
    /// Number of reads that keep the last connection while the adapter is (re)connecting or a read failed: up to about
    /// 6 s (3 reads every 2 s) the last values stay, no message and no gap in the chart for a short roam,
    /// re-authentication (usually below a second, so mostly one read) or a single failed read; longer is shown as not
    /// connected / the error.
    /// </summary>
    private const int MaxConnectingReads = 3;

    /// <summary>
    /// Chart of the signal quality (0 - 100 %, a gap while not connected).
    /// </summary>
    private readonly LiveTimeChart _chart =
        new(Strings.SignalQuality, GlobalStaticConfiguration.Dashboard_WiFiWindow, 0, 100);

    /// <summary>
    /// Gets a value indicating whether the connection was read at least once (no "not connected" before the first
    /// read).
    /// </summary>
    public bool IsLoaded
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
    /// Gets the state of the connection.
    /// </summary>
    public WiFiConnectionState State
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = WiFiConnectionState.NotConnected;

    /// <summary>
    /// Gets the current connection, <c>null</c> if not connected. Only changed if a value changed (record).
    /// </summary>
    public WiFiConnectionInfo Info
    {
        get;
        private set
        {
            if (value == field)
                return;

            var hasChanged = (value == null) != (field == null);

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Signal));
            OnPropertyChanged(nameof(SignalStatusLevel));
            OnPropertyChanged(nameof(Channel));
            OnPropertyChanged(nameof(LinkSpeed));

            // Copy all: the commands are only queried again after an input, the values are read in the background
            if (hasChanged)
                CommandManager.InvalidateRequerySuggested();
        }
    }

    /// <summary>
    /// Gets the signal strength and quality, e.g. "-54 dBm (92 %)".
    /// </summary>
    public string Signal => Info == null ? "-/-" : $"{Info.Rssi} dBm ({Info.SignalQuality} %)";

    /// <summary>
    /// Gets the rating of the signal strength (dot in front of the signal).
    /// </summary>
    public StatusLevel SignalStatusLevel =>
        Info == null ? StatusLevel.None : WiFiRssiToStatusLevelConverter.ToStatusLevel(Info.Rssi);

    /// <summary>
    /// Gets the channel with the band and the channel width, e.g. "36 (5 GHz, 80 MHz)".
    /// </summary>
    public string Channel => Info == null ? "-/-" : FormatChannel(Info);

    /// <summary>
    /// Gets the link speed (receive / transmit), e.g. "1201 / 864.8 Mbit/s".
    /// </summary>
    public string LinkSpeed => Info == null
        ? "-/-"
        : WiFiLinkSpeedToStringConverter.Format(Info.ReceiveRate, Info.TransmitRate);

    /// <summary>
    /// Gets the series of the signal chart.
    /// </summary>
    public ISeries[] Series => _chart.Series;

    /// <summary>
    /// Gets the X axis of the signal chart.
    /// </summary>
    public ICartesianAxis[] XAxes => _chart.XAxes;

    /// <summary>
    /// Gets the Y axis of the signal chart (0 - 100 %).
    /// </summary>
    public ICartesianAxis[] YAxes => _chart.YAxes;

    /// <summary>
    /// Gets a value indicating whether the connection is read.
    /// </summary>
    public bool IsRunning => _cancellationTokenSource != null;

    #endregion

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="WiFiWidgetViewModel" /> class.
    /// </summary>
    public WiFiWidgetViewModel()
    {
        AppearanceManager.ThemeResourcesChanged += (_, _) => _chart.ApplyColors();
    }

    #endregion

    #region ICommands & Actions

    /// <summary>
    /// Gets the command to open the WiFi tool (context menu).
    /// </summary>
    public ICommand OpenWiFiCommand =>
        new RelayCommand(_ => NavigationManager.Open(new ApplicationRequest(ApplicationName.WiFi)));

    /// <summary>
    /// Gets the command to copy a value (context menu, parameter: the value).
    /// </summary>
    public ICommand CopyCommand => new RelayCommand(parameter =>
    {
        if (parameter is string value && !string.IsNullOrEmpty(value))
            ClipboardHelper.SetClipboard(value);
    });

    /// <summary>
    /// Gets the command to copy all values as text.
    /// </summary>
    public ICommand CopyAllCommand => new RelayCommand(_ => ClipboardHelper.SetClipboard(ToCopyText()),
        _ => Info != null);

    /// <summary>
    /// Gets the command to open the location settings of Windows (access to the WiFi adapter denied).
    /// </summary>
    public ICommand OpenLocationSettingsCommand =>
        new RelayCommand(_ => _ = Launcher.LaunchUriAsync(new Uri("ms-settings:privacy-location")));

    #endregion

    #region Methods

    /// <summary>
    /// Starts reading the connection. Called by the dashboard when it is shown. The chart of the last minute is kept
    /// (the pause is a gap).
    /// </summary>
    public void Start()
    {
        if (IsRunning)
            return;

        // Sample values instead of the real connection (SSID, BSSID)
        if (ScreenshotData.IsEnabled)
        {
            _chart.Clear();

            foreach (var point in ScreenshotData.CreateWiFiSignalSamples())
                _chart.Add(point);

            Info = ScreenshotData.CreateWiFiConnection();
            State = WiFiConnectionState.Connected;
            IsLoaded = true;

            return;
        }

        _cancellationTokenSource = new CancellationTokenSource();

        _ = RunAsync(_cancellationTokenSource.Token);
    }

    /// <summary>
    /// Stops reading the connection (dashboard hidden, window minimized, widget hidden). The values stay.
    /// </summary>
    public void Stop()
    {
        if (!IsRunning)
            return;

        _cancellationTokenSource.Cancel();
        _cancellationTokenSource.Dispose();
        _cancellationTokenSource = null;
    }

    /// <summary>
    /// Reads the connection until the token is canceled.
    /// </summary>
    private async Task RunAsync(CancellationToken cancellationToken)
    {
        _chart.Resume();

        // Band and channel of the same access point are kept (no BSS list, see WiFi.CreateConnectionInfo)
        var previous = Info;

        // Reads in a row while the adapter is (re)connecting or a read failed
        var graceReads = 0;

        // The last connection is only kept for a connection read in this run, not for the values from before the
        // pause (they may be minutes old)
        var hasReadInThisRun = false;

        // An error while showing a read is logged once per run
        var isApplyErrorLogged = false;

        // A failed read is logged once while it fails (also during the grace reads, the state stays connected)
        var isReadErrorLogged = false;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                WiFiConnectionState state;
                WiFiConnectionInfo info;

                try
                {
                    // Native calls: not on the UI thread
                    (state, info) = await Task.Run(() => WiFi.GetCurrentConnection(previous), cancellationToken);
                    isReadErrorLogged = false;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // The task is not awaited by anyone: an error state, read again after the interval (logged once while
                    // it fails, not every 2 s)
                    if (!isReadErrorLogged)
                        Log.Error("WiFi: reading the current connection failed.", ex);

                    isReadErrorLogged = true;
                    (state, info) = (WiFiConnectionState.Error, null);
                }

                // Stopped meanwhile: a new run may already show its values
                if (cancellationToken.IsCancellationRequested)
                    return;

                // Roaming / re-authentication or a single failed read (e.g. a driver hiccup): keep the last
                // connection for a few reads (no message and no gap for a moment), then show it as not connected /
                // the error
                if (state is WiFiConnectionState.Connecting or WiFiConnectionState.Error)
                {
                    if (hasReadInThisRun && Info != null && ++graceReads <= MaxConnectingReads)
                    {
                        await Task.Delay(GlobalStaticConfiguration.Dashboard_WiFiInterval, cancellationToken);
                        continue;
                    }

                    if (state == WiFiConnectionState.Connecting)
                        state = WiFiConnectionState.NotConnected;
                }
                else
                {
                    graceReads = 0;
                }

                // An unexpected error (e.g. of a binding) must not end the loop: the widget would freeze while it
                // counts as running (the task is not awaited by anyone)
                try
                {
                    Apply(state, info);
                }
                catch (Exception ex) when (!isApplyErrorLogged)
                {
                    isApplyErrorLogged = true;
                    Log.Error("WiFi: showing the current connection failed.", ex);
                }
                catch (Exception)
                {
                    // Logged before
                }

                hasReadInThisRun = true;
                previous = info;

                await Task.Delay(GlobalStaticConfiguration.Dashboard_WiFiInterval, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Stopped
        }
    }

    /// <summary>
    /// Shows a read: the values, the state and the point of the chart.
    /// </summary>
    private void Apply(WiFiConnectionState state, WiFiConnectionInfo info)
    {

        Info = info;
        State = state;
        IsLoaded = true;

        // Another network: the chart starts fresh
        if (info != null)
        {
            if (_lastSsid != null && _lastSsid != info.Ssid)
                _chart.Clear();

            _lastSsid = info.Ssid;
        }

        // A gap while not connected; the signal strength for the tooltip
        if (info == null)
            _chart.Add(DateTime.UtcNow, null);
        else
            _chart.Add(new WiFiSignalPoint(DateTime.UtcNow, info.SignalQuality, info.Rssi));
    }

    /// <summary>
    /// Gets the channel with the band and the channel width as text.
    /// </summary>
    /// <param name="info">Connection.</param>
    /// <returns>E.g. "36 (5 GHz, 80 MHz)", "36" if the band is unknown.</returns>
    private static string FormatChannel(WiFiConnectionInfo info)
    {
        if (info.Channel <= 0)
            return "-/-";

        var details = new List<string>();

        var band = info.Radio switch
        {
            WiFiRadio.GHz2dot4 => Strings.GHz2dot4,
            WiFiRadio.GHz5 => Strings.GHz5,
            WiFiRadio.GHz6 => Strings.GHz6,
            _ => null
        };

        if (band != null)
            details.Add(band);

        if (info.ChannelBandwidth > 0)
            details.Add(WiFiChannelBandwidthToStringConverter.Format(info.ChannelBandwidth,
                info.IsChannelBandwidthEstimated));

        return details.Count == 0 ? $"{info.Channel}" : $"{info.Channel} ({string.Join(", ", details)})";
    }

    /// <summary>
    /// Text of the copy all button: all values of the connection.
    /// </summary>
    private string ToCopyText()
    {
        if (Info == null)
            return string.Empty;

        return string.Join(Environment.NewLine,
            $"{Strings.Network}: {Info.Ssid}",
            $"{Strings.BSSID}: {Info.Bssid}",
            $"{Strings.SignalStrength}: {Signal}",
            $"{Strings.Channel}: {Channel}",
            $"{Strings.LinkSpeed}: {LinkSpeed}",
            $"{Strings.PhyKind}: {Info.PhyKind}",
            $"{Strings.Authentication}: {Info.NetworkAuthenticationType}",
            $"{Strings.Interface}: {Info.AdapterDescription}");
    }

    #endregion
}
