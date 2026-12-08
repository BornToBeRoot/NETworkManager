using LiveChartsCore;
using LiveChartsCore.Drawing;
using LiveChartsCore.Kernel;
using LiveChartsCore.SkiaSharpView;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;

namespace NETworkManager.ViewModels;

/// <summary>
///     A hop in the hop list of the Traceroute: the hop of a trace or, in the continuous mode, its statistics, state and
///     the chart of its round-trip times (created when the hop is expanded for the first time, like the chart of a host
///     in the Ping Monitor).
/// </summary>
public class TracerouteHopViewModel : ViewModelBase
{
    #region Variables

    // Round-trip times of the continuous mode (NaN = lost), limited by age (Traceroute_HistoryHours)
    private readonly List<LvlChartsDefaultInfo> _history = [];

    // Start of the continuous mode (x axis of the chart in seconds since the start)
    private readonly DateTime _sessionStartTime;

    // Wait time of the running monitor (number of values in the chart window)
    private readonly int _waitTime;

    private ObservableCollection<LvlChartsDefaultInfo> _chartValues;
    private int _maxChartValues;
    private bool _updatingAxisFromCode;

    /// <summary>
    ///     Extra share of values kept beyond the visible window (like the Ping Monitor).
    /// </summary>
    private const double ChartValuesHeadroom = 1.1;

    /// <summary>
    ///     Gets the hop (address, hostname, IP geolocation, times of a trace, statistics of the continuous mode).
    /// </summary>
    public TracerouteHopInfo Info { get; }

    /// <summary>
    ///     Gets whether the hop is pinged continuously (statistics and chart instead of the three times of a trace).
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
    ///     Gets the series of the chart (continuous mode, after the hop was expanded).
    /// </summary>
    public ISeries[] Series
    {
        get;
        private set
        {
            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Gets the X axes of the chart.
    /// </summary>
    public Axis[] XAxes
    {
        get;
        private set
        {
            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Gets the Y axes of the chart.
    /// </summary>
    public Axis[] YAxes
    {
        get;
        private set
        {
            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Gets whether the chart follows the new values (not while the user zooms / pans).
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
    } = true;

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

        IsExpanded = SettingsManager.Current.Traceroute_ExpandHopView;
    }

    #endregion

    #region ICommands & Actions

    /// <summary>
    ///     Gets the command to return the chart to the live mode.
    /// </summary>
    public ICommand GoLiveCommand => new RelayCommand(_ => GoLiveAction());

    private void GoLiveAction()
    {
        IsLiveMode = true;

        RebuildChartValues();
    }

    #endregion

    #region Methods

    /// <summary>
    ///     Adds a ping of the continuous mode to the statistics (shown with <see cref="NotifyChanged" />), the history and
    ///     the chart. Called on the UI thread.
    /// </summary>
    /// <param name="probe">Result of the ping.</param>
    /// <param name="timestamp">Time of the ping.</param>
    /// <returns><see langword="true" /> if the ping was answered by an address not seen before for this hop.</returns>
    public bool AddSample(TracerouteProbe probe, DateTime timestamp)
    {
        var isNewAddress = Info.Statistics.Add(probe);

        var value = new LvlChartsDefaultInfo(timestamp, Ping.HasReply(probe.Status) ? probe.Time : double.NaN);

        _history.Add(value);
        TrimHistory(timestamp);

        // Only expanded hops have a chart; frozen while the user inspects it (see GoLiveAction)
        if (_chartValues == null || !IsExpanded || !IsLiveMode)
            return isNewAddress;

        _chartValues.Add(value);

        if (_chartValues.Count > _maxChartValues)
            _chartValues.RemoveAt(0);

        UpdateXAxisWindow(timestamp);
        UpdateYAxis();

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
    ///     Creates the chart when the hop is expanded for the first time, otherwise shows the values received while it was
    ///     collapsed.
    /// </summary>
    private void ShowChart()
    {
        if (Series == null)
            InitialChart();

        IsLiveMode = true;

        RebuildChartValues();
    }

    private void InitialChart()
    {
        _chartValues = [];

        var chartColor = ChartColors.Primary;

        Series =
        [
            new LineSeries<LvlChartsDefaultInfo>
            {
                Name = Strings.Time,
                Values = _chartValues,
                Mapping = (info, _) => double.IsNaN(info.Value)
                    ? Coordinate.Empty
                    : new Coordinate((info.DateTime - _sessionStartTime).TotalSeconds, info.Value),
                GeometrySize = 0,
                LineSmoothness = 0.3,
                DataPadding = new LvcPoint(0, 0),
                Stroke = ChartColors.LineStroke(chartColor),
                Fill = ChartColors.AreaFill(chartColor)
            }
        ];

        XAxes =
        [
            new Axis
            {
                Labeler = value => DateTimeHelper.DateTimeToTimeString(_sessionStartTime.AddSeconds(value)),
                TextSize = 10,
                Padding = new Padding(0, 4, 0, 0),
                LabelsPaint = ChartColors.LabelPaint(),
                SeparatorsPaint = ChartColors.SeparatorPaint(),
                MinStep = SettingsManager.Current.Traceroute_ChartTime / 4.0,
                ForceStepToMin = true
            }
        ];

        YAxes =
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

        // Zoom / pan by the user: stop following the new values until "Live"
        XAxes[0].PropertyChanged += (_, args) =>
        {
            if (_updatingAxisFromCode)
                return;

            if (args.PropertyName is not (nameof(Axis.MinLimit) or nameof(Axis.MaxLimit)))
                return;

            IsLiveMode = false;

            var axis = XAxes[0];

            if (!axis.MinLimit.HasValue || !axis.MaxLimit.HasValue)
                return;

            _updatingAxisFromCode = true;
            axis.MinStep = (axis.MaxLimit.Value - axis.MinLimit.Value) / 4.0;
            _updatingAxisFromCode = false;
        };

        AppearanceManager.ThemeResourcesChanged += AppearanceManager_ThemeResourcesChanged;
        SettingsManager.Current.PropertyChanged += SettingsManager_PropertyChanged;
    }

    /// <summary>
    ///     Fills the chart with the latest values of the history (chart window of the settings).
    /// </summary>
    private void RebuildChartValues()
    {
        if (_chartValues == null)
            return;

        _maxChartValues = (int)Math.Ceiling(
            (double)SettingsManager.Current.Traceroute_ChartTime * 1000 / _waitTime * ChartValuesHeadroom);

        _chartValues = new ObservableCollection<LvlChartsDefaultInfo>(
            _history.Skip(Math.Max(0, _history.Count - _maxChartValues)));

        ((LineSeries<LvlChartsDefaultInfo>)Series[0]).Values = _chartValues;

        UpdateXAxisWindow(_history.Count > 0 ? _history[^1].DateTime : DateTime.Now);
        UpdateYAxis();
    }

    private void UpdateXAxisWindow(DateTime now)
    {
        _updatingAxisFromCode = true;

        var axis = XAxes[0];
        var chartTime = SettingsManager.Current.Traceroute_ChartTime;
        var elapsed = (now - _sessionStartTime).TotalSeconds;

        axis.MinStep = chartTime / 4.0;
        axis.MinLimit = elapsed - chartTime;
        axis.MaxLimit = elapsed;

        _updatingAxisFromCode = false;
    }

    /// <summary>
    ///     Rescales the Y axis to the values (like the Ping Monitor: 20 % above the maximum, 3 steps).
    /// </summary>
    private void UpdateYAxis()
    {
        var maxValue = _chartValues.Where(x => !double.IsNaN(x.Value)).Select(x => x.Value).DefaultIfEmpty(0).Max();

        if (!(maxValue > 0))
            return;

        var step = Math.Ceiling(maxValue * 1.2 / 3.0);

        YAxes[0].MinStep = step;
        YAxes[0].MaxLimit = step * 3;
    }

    /// <summary>
    ///     Colors of the chart for the new theme (the paints don't follow the theme).
    /// </summary>
    private void AppearanceManager_ThemeResourcesChanged(object sender, EventArgs e)
    {
        var chartColor = ChartColors.Primary;

        if (Series[0] is LineSeries<LvlChartsDefaultInfo> series)
        {
            series.Stroke = ChartColors.LineStroke(chartColor);
            series.Fill = ChartColors.AreaFill(chartColor);
        }

        ChartColors.ApplyAxisColors(XAxes[0]);
        ChartColors.ApplyAxisColors(YAxes[0]);
    }

    private void SettingsManager_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsInfo.Traceroute_ChartTime) && IsLiveMode)
            RebuildChartValues();
    }

    /// <summary>
    ///     Detaches the chart from the theme and the settings (the hop is removed from the list or the tab is closed).
    /// </summary>
    public void Close()
    {
        if (Series == null)
            return;

        AppearanceManager.ThemeResourcesChanged -= AppearanceManager_ThemeResourcesChanged;
        SettingsManager.Current.PropertyChanged -= SettingsManager_PropertyChanged;
    }

    #endregion
}
