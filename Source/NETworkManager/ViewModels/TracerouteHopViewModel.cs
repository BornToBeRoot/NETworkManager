using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Input;

namespace NETworkManager.ViewModels;

/// <summary>
///     A hop in the hop list of the Traceroute: the hop of a trace or, in the continuous mode, its statistics, state, a
///     small chart of the last minute in the row (<see cref="LiveTimeChart" />, like the dashboard) and the chart of the
///     details (<see cref="PingTimeChart" />, like the Ping Monitor; created when the hop is expanded for the first
///     time).
/// </summary>
public class TracerouteHopViewModel : ViewModelBase
{
    #region Variables

    /// <summary>
    ///     Time window of the chart in the row.
    /// </summary>
    private static readonly TimeSpan SparklineWindow = TimeSpan.FromSeconds(60);

    // Round-trip times of the continuous mode (NaN = lost), limited by age (Traceroute_HistoryHours)
    private readonly List<LvlChartsDefaultInfo> _history = [];

    // Start of the continuous mode (X axis of the chart in seconds since the start)
    private readonly DateTime _sessionStartTime;

    // Wait time of the running monitor (number of values in the chart window)
    private readonly int _waitTime;

    private bool _isClosed;

    /// <summary>
    ///     Gets the hop (address, hostname, IP geolocation, times of a trace, statistics of the continuous mode).
    /// </summary>
    public TracerouteHopInfo Info { get; }

    /// <summary>
    ///     Gets whether the hop is pinged continuously (statistics and charts instead of the three times of a trace).
    /// </summary>
    public bool IsContinuous => Info.Statistics != null;

    /// <summary>
    ///     Gets the state of the hop in the continuous mode (loss, rate limited, ...), see
    ///     <see cref="TracerouteMonitorHelper.GetHopState" />.
    /// </summary>
    public TracerouteHopState State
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
    ///     Gets or sets whether the details (IP geolocation, chart) are shown. The chart is created when the hop is
    ///     expanded for the first time.
    /// </summary>
    public bool IsExpanded
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;

            if (value && IsContinuous)
                ShowChart();

            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Gets the chart of the details (continuous mode), <see langword="null" /> until the hop is expanded.
    /// </summary>
    public PingTimeChart Chart
    {
        get;
        private set
        {
            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Gets the chart of the last minute in the row (continuous mode), <see langword="null" /> for a trace.
    /// </summary>
    public LiveTimeChart Sparkline { get; }

    /// <summary>
    ///     Gets the location of the hop: "continent › country" of the IP geolocation, "Local" for a private / local
    ///     address (not looked up), empty without a geolocation.
    /// </summary>
    public string LocationText
    {
        get
        {
            if (Info.IPGeolocationResult?.Info is { } info)
                return string.IsNullOrEmpty(info.Continent) ? info.Country : $"{info.Continent} › {info.Country}";

            return Info.IPAddress != null && !TracerouteHop.IsPublicAddress(Info.IPAddress) ? Strings.Local : string.Empty;
        }
    }

    /// <summary>
    ///     Gets the AS number of the IP geolocation (e.g. "AS15169"), <see langword="null" /> without one.
    /// </summary>
    public string ASN => TracerouteHop.GetASN(Info.IPGeolocationResult?.Info?.As);

    #endregion

    #region Constructor

    /// <summary>
    ///     Creates a hop of the hop list.
    /// </summary>
    /// <param name="info">Hop of the trace or the continuous mode (with <see cref="TracerouteHopInfo.Statistics" />).</param>
    /// <param name="sessionStartTime">Start of the continuous mode.</param>
    /// <param name="waitTime">Wait time between the pings of the continuous mode in milliseconds.</param>
    public TracerouteHopViewModel(TracerouteHopInfo info, DateTime sessionStartTime = default, int waitTime = 1000)
    {
        Info = info;
        _sessionStartTime = sessionStartTime;
        _waitTime = Math.Max(1, waitTime);

        // Hostname / IP geolocation of the continuous mode arrive after the hop is shown
        Info.PropertyChanged += Info_PropertyChanged;

        if (IsContinuous)
        {
            Sparkline = new LiveTimeChart(Strings.Time, SparklineWindow);

            AppearanceManager.ThemeResourcesChanged += AppearanceManager_ThemeResourcesChanged;
            SettingsManager.Current.PropertyChanged += SettingsManager_PropertyChanged;
        }

        IsExpanded = SettingsManager.Current.Traceroute_ExpandHopView;
    }

    #endregion

    #region ICommands & Actions

    /// <summary>
    ///     Gets the command to return the chart of the details to the live mode.
    /// </summary>
    public ICommand GoLiveCommand => new RelayCommand(_ => Chart?.GoLive(_history));

    #endregion

    #region Methods

    /// <summary>
    ///     Adds a ping of the continuous mode to the statistics (shown with <see cref="NotifyChanged" />), the history and
    ///     the charts. Called on the UI thread.
    /// </summary>
    /// <param name="probe">Result of the ping.</param>
    /// <param name="timestamp">Time of the ping.</param>
    /// <returns><see langword="true" /> if the ping was answered by an address not seen before for this hop.</returns>
    public bool AddSample(TracerouteProbe probe, DateTime timestamp)
    {
        var isNewAddress = Info.Statistics.Add(probe);
        var hasReply = Ping.HasReply(probe.Status);

        var value = new LvlChartsDefaultInfo(timestamp, hasReply ? probe.Time : double.NaN);

        _history.Add(value);
        TrimHistory(timestamp);

        // The window of the row chart is in UTC (see LiveTimeChart)
        Sparkline.Add(timestamp.ToUniversalTime(), hasReply ? probe.Time : null);

        // Ignored while the user inspects the chart (see GoLiveCommand)
        Chart?.Add(value.DateTime, value.Value);

        return isNewAddress;
    }

    /// <summary>
    ///     Updates the statistics in the view and the state of the hop (once per UI update, not per ping).
    /// </summary>
    /// <param name="state">State of the hop.</param>
    public void NotifyChanged(TracerouteHopState state)
    {
        Info.Statistics?.NotifyChanged();
        State = state;
    }

    /// <summary>
    ///     Gets the values of the hop as one line separated by tabs (copy of the selected hops): hop, IP address,
    ///     hostname, the times of a trace or the statistics of the continuous mode, location and AS number.
    /// </summary>
    public string ToCopyText()
    {
        var values = new List<string> { $"{Info.Hop}", Info.IPAddress?.ToString() ?? "-/-", Info.Hostname ?? string.Empty };

        if (Info.Statistics is { } statistics)
        {
            values.AddRange([
                $"{statistics.PacketLoss} %", $"{statistics.Sent}", $"{statistics.Received}", statistics.LastText,
                statistics.AverageText, statistics.MinimumText, statistics.MaximumText, statistics.JitterText
            ]);
        }
        else
        {
            values.AddRange([
                Ping.TimeToString(Info.Status1, Info.Time1), Ping.TimeToString(Info.Status2, Info.Time2),
                Ping.TimeToString(Info.Status3, Info.Time3)
            ]);
        }

        if (SettingsManager.Current.Traceroute_CheckIPApiIPGeolocation)
            values.AddRange([LocationText, Info.IPGeolocationResult?.Info?.Isp ?? string.Empty, ASN ?? string.Empty]);

        return string.Join("\t", values);
    }

    /// <summary>
    ///     Removes the values older than the history (Traceroute_HistoryHours), not on every ping (see
    ///     <see cref="PingMonitorHistory.Trim" />).
    /// </summary>
    private void TrimHistory(DateTime now)
    {
        var maxAge = TimeSpan.FromHours(SettingsManager.Current.Traceroute_HistoryHours);
        var cutoff = now - maxAge;

        if (_history.Count == 0 || _history[0].DateTime >= cutoff - maxAge / 100)
            return;

        var count = 0;

        while (count < _history.Count && _history[count].DateTime < cutoff)
            count++;

        _history.RemoveRange(0, count);
    }

    /// <summary>
    ///     Creates the chart of the details when the hop is expanded for the first time (with the history).
    /// </summary>
    private void ShowChart()
    {
        if (Chart != null || _isClosed)
            return;

        var chart = new PingTimeChart(() => SettingsManager.Current.Traceroute_ChartTime);

        chart.Start(_sessionStartTime, _waitTime);
        chart.GoLive(_history);

        Chart = chart;
    }

    private void Info_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(TracerouteHopInfo.IPAddress) or nameof(TracerouteHopInfo.IPGeolocationResult)))
            return;

        OnPropertyChanged(nameof(LocationText));
        OnPropertyChanged(nameof(ASN));
    }

    /// <summary>
    ///     Colors of the charts for the new theme (the paints don't follow the theme).
    /// </summary>
    private void AppearanceManager_ThemeResourcesChanged(object sender, EventArgs e)
    {
        Sparkline?.ApplyColors();
        Chart?.ApplyColors();
    }

    private void SettingsManager_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsInfo.Traceroute_ChartTime))
            Chart?.UpdateChartTime(true);
    }

    /// <summary>
    ///     Detaches the hop from the theme, the settings and its info (the hop is removed from the list or the tab is
    ///     closed).
    /// </summary>
    public void Close()
    {
        if (_isClosed)
            return;

        _isClosed = true;

        Info.PropertyChanged -= Info_PropertyChanged;

        if (!IsContinuous)
            return;

        AppearanceManager.ThemeResourcesChanged -= AppearanceManager_ThemeResourcesChanged;
        SettingsManager.Current.PropertyChanged -= SettingsManager_PropertyChanged;
    }

    #endregion
}
