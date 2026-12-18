using System;
using System.Collections.ObjectModel;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.Drawing;
using LiveChartsCore.Kernel.Sketches;
using LiveChartsCore.SkiaSharpView;

namespace NETworkManager.Charts;

/// <summary>
/// Small line chart of live values in a time window up to now (e.g. the latency of the last minute in the dashboard):
/// one series without axes or labels, a gap for a missing value and after a pause, colors of the theme. A tooltip is
/// up to the view (e.g. the WiFi signal: <see cref="Controls.LiveChartsWiFiSignalTooltip" /> reads the
/// <see cref="WiFiSignalPoint" />s added with <see cref="Add(LiveChartsCore.Defaults.DateTimePoint)" />).
/// The times are UTC: a clock change (daylight saving time, NTP correction) doesn't move the time window.
/// </summary>
public class LiveTimeChart
{
    /// <summary>
    /// Values of the chart, the oldest first (<c>null</c>: a gap in the line).
    /// </summary>
    private readonly ObservableCollection<DateTimePoint> _values = [];

    /// <summary>
    /// X axis of the chart, the time window up to now.
    /// </summary>
    private readonly DateTimeAxis _xAxis = new(TimeSpan.FromSeconds(1), _ => string.Empty) { IsVisible = false };

    /// <summary>
    /// Time window of the chart.
    /// </summary>
    private readonly TimeSpan _window;

    /// <summary>
    /// Gets the series of the chart.
    /// </summary>
    public ISeries[] Series { get; }

    /// <summary>
    /// Gets the X axis of the chart.
    /// </summary>
    public ICartesianAxis[] XAxes { get; }

    /// <summary>
    /// Gets the Y axis of the chart.
    /// </summary>
    public ICartesianAxis[] YAxes { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="LiveTimeChart" /> class.
    /// </summary>
    /// <param name="name">Name of the series.</param>
    /// <param name="window">Time window up to now.</param>
    /// <param name="minY">Minimum of the Y axis (e.g. 0 ms), <c>null</c> for the minimum of the values.</param>
    /// <param name="maxY">Maximum of the Y axis (e.g. 100 %), <c>null</c> for the maximum of the values.</param>
    public LiveTimeChart(string name, TimeSpan window, double? minY = 0, double? maxY = null)
    {
        _window = window;

        XAxes = [_xAxis];
        YAxes = [new Axis { IsVisible = false, MinLimit = minY, MaxLimit = maxY }];

        Series =
        [
            new LineSeries<DateTimePoint>
            {
                Name = name,
                Values = _values,
                GeometrySize = 0,
                LineSmoothness = 0.3,
                DataPadding = new LvcPoint(0, 0),
                Stroke = ChartColors.LineStroke(ChartColors.Primary),
                Fill = ChartColors.AreaFill(ChartColors.Primary)
            }
        ];

        UpdateXAxis(DateTime.UtcNow);
    }

    /// <summary>
    /// Adds a value and moves the time window to its time.
    /// </summary>
    /// <param name="timestamp">Time of the value (UTC).</param>
    /// <param name="value">Value, <c>null</c> for a gap (e.g. a lost ping).</param>
    public void Add(DateTime timestamp, double? value)
    {
        Add(new DateTimePoint(timestamp, value));
    }

    /// <summary>
    /// Adds a point (e.g. with more values for a tooltip, see <see cref="WiFiSignalPoint" />) and moves the time window
    /// to its time.
    /// </summary>
    /// <param name="point">Point, its time in UTC.</param>
    public void Add(DateTimePoint point)
    {
        _values.Add(point);

        Trim(point.DateTime);
        UpdateXAxis(point.DateTime);
    }

    /// <summary>
    /// Continues after a pause: removes the values older than the time window and ends the line at the last value (a
    /// gap until the next one).
    /// </summary>
    public void Resume()
    {
        var now = DateTime.UtcNow;

        Trim(now);

        if (_values.Count > 0 && _values[^1].Value != null)
            _values.Add(new DateTimePoint(_values[^1].DateTime.AddMilliseconds(1), null));

        UpdateXAxis(now);
    }

    /// <summary>
    /// Removes all values.
    /// </summary>
    public void Clear()
    {
        _values.Clear();

        UpdateXAxis(DateTime.UtcNow);
    }

    /// <summary>
    /// Applies the chart colors of the current theme (the paints don't follow the theme).
    /// </summary>
    public void ApplyColors()
    {
        if (Series[0] is not LineSeries<DateTimePoint> series)
            return;

        series.Stroke = ChartColors.LineStroke(ChartColors.Primary);
        series.Fill = ChartColors.AreaFill(ChartColors.Primary);
    }

    /// <summary>
    /// Removes the values older than the time window.
    /// </summary>
    private void Trim(DateTime now)
    {
        // Keep one point before the window, so the line starts at the left edge
        while (_values.Count > 1 && _values[1].DateTime < now - _window)
            _values.RemoveAt(0);
    }

    /// <summary>
    /// Moves the X axis to the time window up to <paramref name="now" />.
    /// </summary>
    private void UpdateXAxis(DateTime now)
    {
        _xAxis.MinLimit = (now - _window).Ticks;
        _xAxis.MaxLimit = now.Ticks;
    }
}
