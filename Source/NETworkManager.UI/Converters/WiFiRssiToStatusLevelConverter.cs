using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Controls;
using NETworkManager.Models.Network;
using NETworkManager.Utilities;

namespace NETworkManager.Converters;

/// <summary>
///     Convert a WiFi signal strength in dBm (<see cref="int" /> or <see cref="double" />) to <see cref="StatusLevel" />
///     (see <see cref="WiFi.GetSignalStrength" />): good = success, fair = warning, weak = error.
/// </summary>
public sealed class WiFiRssiToStatusLevelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value switch
        {
            int rssi => ToStatusLevel(rssi),
            double rssi => ToStatusLevel((int)Math.Round(rssi)),
            _ => StatusLevel.None
        };
    }

    /// <summary>
    ///     Gets the status level of a signal strength.
    /// </summary>
    /// <param name="rssi">Signal strength in dBm (e.g. -54).</param>
    public static StatusLevel ToStatusLevel(int rssi)
    {
        return WiFi.GetSignalStrength(rssi) switch
        {
            WiFiSignalStrength.Good => StatusLevel.Success,
            WiFiSignalStrength.Fair => StatusLevel.Warning,
            _ => StatusLevel.Error
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
