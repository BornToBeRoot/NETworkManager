using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using LiveChartsCore;
using LiveChartsCore.Drawing;
using LiveChartsCore.Kernel;
using LiveChartsCore.SkiaSharpView;
using NETworkManager.Localization.Resources;
using NETworkManager.Utilities;

namespace NETworkManager;

/// <summary>
/// Chart of the round-trip times of pings (e.g. a host of the Ping Monitor, a hop of the Traceroute): time axis since
/// the start, ms axis from 0, a gap for a lost ping (<see cref="double.NaN" />), zoom / pan (stops following the new
/// values until <see cref="GoLive" />) and the colors of the theme (<see cref="ApplyColors" />). Shows the values of the
/// chart time (setting of the tool) plus a little headroom; the history is kept by the owner.
/// </summary>
public class PingTimeChart : PropertyChangedBase
{
    /// <summary>
    /// Extra share of values kept beyond the visible window, so the chart has a little off-screen history (smoother
    /// left edge while live, minor pan-back headroom).
    /// </summary>
    private const double ValuesHeadroom = 1.1;

    private readonly Func<int> _getChartTime;

    private ObservableCollection<LvlChartsDefaultInfo> _values = [];

    // Start of the run: the X axis is in seconds since the start
    private DateTime _startTime = DateTime.Now;

    // Wait time between the pings (number of values in the window)
    private int _waitTime = 1000;

    private int _maxValues;
    private bool _updatingAxisFromCode;

    /// <summary>
    /// Initializes a new instance of the <see cref="PingTimeChart" /> class.
    /// </summary>
    /// <param name="getChartTime">Gets the time range of the chart in seconds (setting of the tool).</param>
    public PingTimeChart(Func<int> getChartTime)
    {
        _getChartTime = getChartTime;

        var chartColor = ChartColors.Primary;

        Series =
        [
            new LineSeries<LvlChartsDefaultInfo>
            {
                Name = Strings.Time,
                Values = _values,
                Mapping = (info, _) => double.IsNaN(info.Value)
                    ? Coordinate.Empty
                    : new Coordinate((info.DateTime - _startTime).TotalSeconds, info.Value),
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
                Labeler = value => DateTimeHelper.DateTimeToTimeString(_startTime.AddSeconds(value)),
                TextSize = 10,
                Padding = new Padding(0, 4, 0, 0),
                LabelsPaint = ChartColors.LabelPaint(),
                SeparatorsPaint = ChartColors.SeparatorPaint(),
                MinStep = getChartTime() / 4.0,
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

        // Zoom / pan by the user: stop following the new values until GoLive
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

        UpdateMaxValues();
    }

    /// <summary>
    /// Gets the series of the chart.
    /// </summary>
    public ISeries[] Series { get; }

    /// <summary>
    /// Gets the X axis (time).
    /// </summary>
    public Axis[] XAxes { get; }

    /// <summary>
    /// Gets the Y axis (ms, from 0).
    /// </summary>
    public Axis[] YAxes { get; }

    /// <summary>
    /// Gets a value indicating whether the chart follows the new values (not while the user zooms / pans).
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

    /// <summary>
    /// Starts a new run: removes the values, follows the new values again.
    /// </summary>
    /// <param name="startTime">Start of the run (X axis in seconds since the start).</param>
    /// <param name="waitTime">Wait time between the pings in milliseconds.</param>
    public void Start(DateTime startTime, int waitTime)
    {
        _startTime = startTime;
        _waitTime = Math.Max(1, waitTime);

        IsLiveMode = true;

        _values.Clear();

        UpdateMaxValues();
        UpdateXAxisWindow(DateTime.Now);
    }

    /// <summary>
    /// Adds a round-trip time and moves the window to its time. Ignored while the user inspects the chart (not live):
    /// the view does not move, <see cref="GoLive" /> shows the values of the history again.
    /// </summary>
    /// <param name="timestamp">Time of the ping.</param>
    /// <param name="value">Round-trip time in ms, <see cref="double.NaN" /> for a lost ping (gap).</param>
    public void Add(DateTime timestamp, double value)
    {
        if (!IsLiveMode)
            return;

        _values.Add(new LvlChartsDefaultInfo(timestamp, value));

        if (_values.Count > _maxValues)
            _values.RemoveAt(0);

        UpdateXAxisWindow(timestamp);
        UpdateYAxis();
    }

    /// <summary>
    /// Follows the new values again and shows the latest values of the history (also the ones received while the
    /// chart was inspected).
    /// </summary>
    /// <param name="history">Round-trip times of the run, the oldest first (NaN for a lost ping).</param>
    public void GoLive(IEnumerable<LvlChartsDefaultInfo> history)
    {
        IsLiveMode = true;

        _values = new ObservableCollection<LvlChartsDefaultInfo>(history.TakeLast(_maxValues));
        ((LineSeries<LvlChartsDefaultInfo>)Series[0]).Values = _values;

        UpdateXAxisWindow(DateTime.Now);
        UpdateYAxis();
    }

    /// <summary>
    /// Applies a changed chart time (setting).
    /// </summary>
    /// <param name="moveWindow">Moves the window to now (e.g. while the pings run).</param>
    public void UpdateChartTime(bool moveWindow)
    {
        UpdateMaxValues();

        if (moveWindow && IsLiveMode)
            UpdateXAxisWindow(DateTime.Now);
    }

    /// <summary>
    /// Applies the chart colors of the current theme (the paints don't follow the theme).
    /// </summary>
    public void ApplyColors()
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

    private void UpdateMaxValues()
    {
        _maxValues = (int)Math.Ceiling((double)_getChartTime() * 1000 / _waitTime * ValuesHeadroom);
    }

    private void UpdateXAxisWindow(DateTime now)
    {
        _updatingAxisFromCode = true;

        var axis = XAxes[0];
        var chartTime = _getChartTime();
        var elapsed = (now - _startTime).TotalSeconds;

        axis.MinStep = chartTime / 4.0;
        axis.MinLimit = elapsed - chartTime;
        axis.MaxLimit = elapsed;

        _updatingAxisFromCode = false;
    }

    /// <summary>
    /// Rescales the Y axis to the current values. The step is derived from a 20 % padded maximum and MaxLimit is set
    /// to step * 3, so the 4th label lands exactly on MaxLimit and is never cut off by rounding.
    /// </summary>
    private void UpdateYAxis()
    {
        var maxValue = _values.Where(x => !double.IsNaN(x.Value)).Select(x => x.Value).DefaultIfEmpty(0).Max();

        if (!(maxValue > 0))
            return;

        var step = Math.Ceiling(maxValue * 1.2 / 3.0);

        YAxes[0].MinStep = step;
        YAxes[0].MaxLimit = step * 3;
    }
}
