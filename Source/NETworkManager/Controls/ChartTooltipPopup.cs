using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using LiveChartsCore;
using SkiaSharp;

namespace NETworkManager.Controls;

/// <summary>
/// Popup of a LiveCharts tooltip (<see cref="LiveChartsCore.Kernel.Sketches.IChartTooltip" />): opened for the chart
/// view (LiveCharts calls <c>Show</c> on every mouse move, throttled to 50 ms - no delay like a WPF tooltip) and closed
/// when the view is hidden while the mouse is over it (another tool, tab, widget hidden, minimized), the chart gets no
/// mouse leave then. The popup never takes the mouse.
/// </summary>
public class ChartTooltipPopup
{
    private readonly Popup _popup;

    /// <summary>
    /// Below the chart at the mouse position instead of at the mouse point.
    /// </summary>
    private readonly bool _belowChart;

    /// <summary>
    /// Chart view the popup is shown for. Only one view at a time (no handlers left on earlier views).
    /// </summary>
    private FrameworkElement _view;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChartTooltipPopup" /> class.
    /// </summary>
    /// <param name="content">Content of the popup (the tooltip control).</param>
    /// <param name="belowChart">
    /// <c>true</c> to show it below the chart at the mouse position (small charts, e.g. 24 px high: a popup over the
    /// chart would take the mouse, the chart closes the tooltip and opens it again on the next move), <c>false</c> at
    /// the mouse point.
    /// </param>
    public ChartTooltipPopup(UIElement content, bool belowChart = false)
    {
        _belowChart = belowChart;

        _popup = new Popup
        {
            AllowsTransparency = true,
            Placement = belowChart ? PlacementMode.Relative : PlacementMode.MousePoint,
            StaysOpen = true,
            IsHitTestVisible = false,
            Child = content
        };
    }

    /// <summary>
    /// Opens the popup for the view of the chart (or moves it to the mouse position).
    /// </summary>
    /// <param name="chart">Chart of the tooltip.</param>
    public void Show(Chart chart)
    {
        if (chart.View is not FrameworkElement view)
            return;

        SetView(view);

        if (_belowChart)
        {
            _popup.HorizontalOffset = Mouse.GetPosition(view).X + 8;
            _popup.VerticalOffset = view.ActualHeight + 4;
        }

        _popup.IsOpen = true;
    }

    /// <summary>
    /// Closes the popup.
    /// </summary>
    public void Hide()
    {
        _popup.IsOpen = false;
    }

    /// <summary>
    /// Brush of a series color (e.g. the line in front of a value).
    /// </summary>
    /// <param name="color">Color of the series.</param>
    /// <returns>Brush with the color.</returns>
    public static Brush ToBrush(SKColor color)
    {
        return new SolidColorBrush(Color.FromArgb(color.Alpha, color.Red, color.Green, color.Blue));
    }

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
}
