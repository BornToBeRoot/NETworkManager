using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Models.Network;

namespace NETworkManager.Converters;

/// <summary>
///     Link speed (receive / transmit rate) of a WiFi connection (<see cref="WiFiConnectionInfo" />) as text, e.g.
///     "1201 / 864.8 Mbit/s".
/// </summary>
public sealed class WiFiLinkSpeedToStringConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value switch
        {
            WiFiConnectionInfo info => Format(info.ReceiveRate, info.TransmitRate),
            _ => "-/-"
        };
    }

    /// <summary>
    ///     Gets the link speed as text.
    /// </summary>
    /// <param name="receiveRate">Receive rate in Mbit/s.</param>
    /// <param name="transmitRate">Transmit rate in Mbit/s.</param>
    /// <returns>E.g. "1201 / 864.8 Mbit/s".</returns>
    public static string Format(double receiveRate, double transmitRate)
    {
        var culture = CultureInfo.CurrentCulture;

        return $"{receiveRate.ToString("0.#", culture)} / {transmitRate.ToString("0.#", culture)} Mbit/s";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
