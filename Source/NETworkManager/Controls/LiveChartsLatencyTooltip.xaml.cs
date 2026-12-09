using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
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
    private readonly ChartTooltipPopup _popup;

    public LiveChartsLatencyTooltip()
    {
        InitializeComponent();
        DataContext = this;
        _popup = new ChartTooltipPopup(this, belowChart: true);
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
            _popup.Hide();
            return;
        }

        HeaderText = DateTimeHelper.DateTimeToTimeString(point.DateTime.ToLocalTime());
        Value = $"{value} ms";

        _popup.Show(chart);
    }

    public void Hide(Chart chart)
    {
        _popup.Hide();
    }

    protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
