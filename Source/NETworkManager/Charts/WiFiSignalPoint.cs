using System;
using LiveChartsCore.Defaults;

namespace NETworkManager.Charts;

/// <summary>
/// Point of the signal chart of the WiFi widget: the signal quality (0 - 100 %, the Y value) and the signal strength
/// in dBm of the same read for the tooltip (<see cref="Controls.LiveChartsWiFiSignalTooltip" />).
/// </summary>
public class WiFiSignalPoint : DateTimePoint
{
    /// <summary>
    /// Initializes a new instance of the <see cref="WiFiSignalPoint" /> class.
    /// </summary>
    /// <param name="timestamp">Time of the read (UTC).</param>
    /// <param name="signalQuality">Signal quality in percent.</param>
    /// <param name="rssi">Signal strength in dBm.</param>
    public WiFiSignalPoint(DateTime timestamp, int signalQuality, int rssi) : base(timestamp, signalQuality)
    {
        Rssi = rssi;
    }

    /// <summary>
    /// Gets the signal strength in dBm.
    /// </summary>
    public int Rssi { get; }
}
