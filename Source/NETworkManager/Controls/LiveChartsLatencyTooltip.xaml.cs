using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.Kernel;
using LiveChartsCore.Kernel.Sketches;
using NETworkManager.Utilities;

namespace NETworkManager.Controls;

/// <summary>
/// Tooltip of a small latency chart (<see cref="LiveTimeChart" />: a hop of the Traceroute, a target of the latency
/// widget): time of the ping and the round-trip time in ms.
/// </summary>
public partial class LiveChartsLatencyTooltip : IChartTooltip, INotifyPropertyChanged
{
    private readonly Popup _popup;

    public LiveChartsLatencyTooltip()
    {
        InitializeComponent();
        DataContext = this;
        // Below the chart at the mouse position, not at the mouse point: the chart is only 24 px high, a popup over it
        // takes the mouse, the chart closes the tooltip (mouse leave) and opens it again on the next move
        _popup = new Popup
        {
            AllowsTransparency = true,
            Placement = PlacementMode.Relative,
            StaysOpen = true,
            IsHitTestVisible = false,
            Child = this
        };
    }

    public event PropertyChangedEventHandler PropertyChanged;

    /// <summary>
    /// Gets the time of the ping (local time).
    /// </summary>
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

    /// <summary>
    /// Gets the round-trip time, e.g. "12 ms".
    /// </summary>
    public string Value
    {
        get;
        private set
        {
            if (field == value) return;
            field = value;
            OnPropertyChanged();
        }
    }

    public void Show(IEnumerable<ChartPoint> tooltipPoints, Chart chart)
    {
        // A gap (lost ping) has no point
        if (tooltipPoints.FirstOrDefault()?.Context.DataSource is not DateTimePoint { Value: { } value } point)
        {
            _popup.IsOpen = false;
            return;
        }

        HeaderText = DateTimeHelper.DateTimeToTimeString(point.DateTime.ToLocalTime());
        Value = $"{value} ms";

        if (chart.View is not FrameworkElement view)
            return;

        SetView(view);

        _popup.HorizontalOffset = Mouse.GetPosition(view).X + 8;
        _popup.VerticalOffset = view.ActualHeight + 4;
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
    /// tab, minimized), the chart gets no mouse leave then. Only one view at a time (no handlers left on earlier views).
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
}
