using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using LiveChartsCore;
using LiveChartsCore.Kernel;
using LiveChartsCore.Kernel.Sketches;
using NETworkManager.Converters;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;
using NETworkManager.Utilities;

namespace NETworkManager.Controls;

/// <summary>
/// Tooltip of the signal chart of the WiFi widget: time, signal strength in dBm and quality in percent, and the
/// rating of the signal strength (<see cref="WiFi.GetSignalStrength" />).
/// </summary>
public partial class LiveChartsWiFiSignalTooltip : IChartTooltip, INotifyPropertyChanged
{
    private readonly Popup _popup;

    public LiveChartsWiFiSignalTooltip()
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

    /// <summary>
    /// Gets the time of the read (local time).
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
    /// Gets the signal, e.g. "-54 dBm (92 %)".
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

    /// <summary>
    /// Gets the rating of the signal strength, e.g. "Good".
    /// </summary>
    public string Rating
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
    /// Gets the status level of the rating (dot).
    /// </summary>
    public StatusLevel StatusLevel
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
        // A gap (not connected) has no point
        if (tooltipPoints.FirstOrDefault()?.Context.DataSource is not WiFiSignalPoint point)
        {
            _popup.IsOpen = false;
            return;
        }

        HeaderText = DateTimeHelper.DateTimeToTimeString(point.DateTime.ToLocalTime());
        Value = $"{point.Rssi} dBm ({point.Value:F0} %)";
        Rating = WiFi.GetSignalStrength(point.Rssi) switch
        {
            WiFiSignalStrength.Good => Strings.WiFiSignalStrength_Good,
            WiFiSignalStrength.Fair => Strings.WiFiSignalStrength_Fair,
            _ => Strings.WiFiSignalStrength_Weak
        };
        StatusLevel = WiFiRssiToStatusLevelConverter.ToStatusLevel(point.Rssi);

        _popup.PlacementTarget = chart.View as FrameworkElement;
        _popup.IsOpen = true;
    }

    public void Hide(Chart chart)
    {
        _popup.IsOpen = false;
    }

    protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
