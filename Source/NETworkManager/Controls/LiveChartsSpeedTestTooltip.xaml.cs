using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Media;
using LiveChartsCore;
using LiveChartsCore.Kernel;
using LiveChartsCore.Kernel.Sketches;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace NETworkManager.Controls;

public partial class LiveChartsSpeedTestTooltip : IChartTooltip
{
    private readonly ChartTooltipPopup _popup;

    public LiveChartsSpeedTestTooltip()
    {
        InitializeComponent();
        DataContext = this;
        _popup = new ChartTooltipPopup(this);
    }

    public ObservableCollection<TooltipEntry> TooltipEntries { get; } = [];

    public void Show(IEnumerable<ChartPoint> tooltipPoints, Chart chart)
    {
        var points = tooltipPoints.ToList();
        if (points.Count == 0) return;

        TooltipEntries.Clear();
        foreach (var point in points)
        {
            var value = point.Context.DataSource is double mbps ? $"{mbps:F1} Mbps" : "-/-";
            TooltipEntries.Add(new TooltipEntry(
                ChartTooltipPopup.ToBrush(GetSeriesColor(point)),
                value,
                point.Context.Series.Name ?? string.Empty));
        }

        _popup.Show(chart);
    }

    public void Hide(Chart chart)
    {
        _popup.Hide();
    }

    private static SKColor GetSeriesColor(ChartPoint point)
    {
        return point.Context.Series is LineSeries<double> { Stroke: SolidColorPaint paint } ? paint.Color : SKColors.Gray;
    }

    public record TooltipEntry(Brush SeriesColor, string Value, string SeriesName);
}
