using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using LiveChartsCore;
using LiveChartsCore.Kernel.Sketches;
using log4net;
using NETworkManager.Controls;
using NETworkManager.Converters;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Network;
using NETworkManager.Settings;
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
    /// The network changed while the widget didn't run: the next start removes the chart of the last minute.
    /// </summary>
    private bool _isHistoryOutdated;

    /// <summary>
    /// Number of reads that keep the last connection while the adapter is (re)connecting (roaming takes well below a
    /// second, a longer reconnect is shown as not connected).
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
        Start(true);
    }

    /// <summary>
    /// Starts reading the connection.
    /// </summary>
    /// <param name="keepHistory">Keep the chart of the last minute.</param>
    private void Start(bool keepHistory)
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

        keepHistory &= !_isHistoryOutdated;
        _isHistoryOutdated = false;

        _ = RunAsync(keepHistory, _cancellationTokenSource.Token);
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
    /// Starts again if it runs and removes the chart (e.g. after a network change: another network or access
    /// point). If it doesn't run, the next start removes it.
    /// </summary>
    public void Restart()
    {
        if (!IsRunning)
        {
            _isHistoryOutdated = true;
            return;
        }

        Stop();
        Start(false);
    }

    /// <summary>
    /// Reads the connection until the token is canceled.
    /// </summary>
    private async Task RunAsync(bool keepHistory, CancellationToken cancellationToken)
    {
        if (keepHistory)
            _chart.Resume();
        else
            _chart.Clear();

        // Band and channel of the same access point are kept (no BSS list), not across a network change
        var previous = keepHistory ? Info : null;

        // Reads in a row while the adapter is (re)connecting
        var connectingReads = 0;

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
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // The task is not awaited by anyone: an error state, read again after the interval
                    Log.Error("WiFi: reading the current connection failed.", ex);
                    (state, info) = (WiFiConnectionState.Error, null);
                }

                // Stopped meanwhile: a new run may already show its values
                if (cancellationToken.IsCancellationRequested)
                    return;

                // Roaming / re-authentication: keep the last connection for a few reads (no "not connected" and no
                // gap for a moment), then show it as not connected
                if (state == WiFiConnectionState.Connecting)
                {
                    if (Info != null && ++connectingReads <= MaxConnectingReads)
                    {
                        await Task.Delay(GlobalStaticConfiguration.Dashboard_WiFiInterval, cancellationToken);
                        continue;
                    }

                    state = WiFiConnectionState.NotConnected;
                }
                else
                {
                    connectingReads = 0;
                }

                previous = info;

                Info = info;
                State = state;
                IsLoaded = true;

                // A gap while not connected; the signal strength for the tooltip
                if (info == null)
                    _chart.Add(DateTime.UtcNow, null);
                else
                    _chart.Add(new WiFiSignalPoint(DateTime.UtcNow, info.SignalQuality, info.Rssi));

                await Task.Delay(GlobalStaticConfiguration.Dashboard_WiFiInterval, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Stopped
        }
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
