using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using LiveChartsCore;
using LiveChartsCore.Kernel;
using LiveChartsCore.Kernel.Sketches;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using NETworkManager.Utilities;
using SkiaSharp;

namespace NETworkManager.Controls;

public partial class LiveChartsPingTimeTooltip : IChartTooltip, INotifyPropertyChanged
{
    private readonly Popup _popup;

    public LiveChartsPingTimeTooltip()
    {
        InitializeComponent();
        DataContext = this;
        _popup = new Popup
        {
            AllowsTransparency = true,
            Placement = PlacementMode.MousePoint,
            StaysOpen = true,
            Child = this
        };
    }

    public event PropertyChangedEventHandler PropertyChanged;

    public string HeaderText
    {
        get;
        private set
        {
            if (field == value) return;
            field = value;
            OnPropertyChanged();
        }
    }

    public ObservableCollection<TooltipEntry> TooltipEntries { get; } = [];

    public void Show(IEnumerable<ChartPoint> tooltipPoints, Chart chart)
    {
        var points = tooltipPoints.ToList();
        if (points.Count == 0) return;

        if (points[0].Context.DataSource is LvlChartsDefaultInfo firstInfo)
            HeaderText = DateTimeHelper.DateTimeToTimeString(firstInfo.DateTime);

        TooltipEntries.Clear();
        foreach (var point in points)
        {
            var value = point.Context.DataSource is LvlChartsDefaultInfo info
                ? $"{info.Value} ms"
                : "-/-";
            TooltipEntries.Add(new TooltipEntry(
                SkColorToBrush(GetSeriesColor(point)),
                value,
                point.Context.Series.Name ?? string.Empty));
        }

        if (chart.View is FrameworkElement view)
            SetView(view);

        _popup.IsOpen = true;
    }

    public void Hide(Chart chart)
    {
        _popup.IsOpen = false;
    }

    /// <summary>
    /// Chart view the popup is shown for (closed when it is hidden, see <see cref="View_IsVisibleChanged" />).
    /// </summary>
    private FrameworkElement _view;

    /// <summary>
    /// Follows the chart view: closes the popup when the view is hidden while the mouse is over it (another tool,
    /// widget hidden, minimized), the chart gets no mouse leave then. Only one view at a time (no handlers left on
    /// earlier views).
    /// </summary>
    private void SetView(FrameworkElement view)
    {
        if (ReferenceEquals(_view, view))
            return;

        if (_view != null)
            _view.IsVisibleChanged -= View_IsVisibleChanged;

        _view = view;
        _view.IsVisibleChanged += View_IsVisibleChanged;

        _popup.PlacementTarget = view;
    }

    private void View_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is false)
            _popup.IsOpen = false;
    }

    protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private static SKColor GetSeriesColor(ChartPoint point)
    {
        if (point.Context.Series is LineSeries<LvlChartsDefaultInfo> { Stroke: SolidColorPaint paint })
            return paint.Color;
        return SKColors.Gray;
    }

    private static Brush SkColorToBrush(SKColor color)
        => new SolidColorBrush(Color.FromArgb(color.Alpha, color.Red, color.Green, color.Blue));

    public record TooltipEntry(Brush SeriesColor, string Value, string SeriesName);
}
