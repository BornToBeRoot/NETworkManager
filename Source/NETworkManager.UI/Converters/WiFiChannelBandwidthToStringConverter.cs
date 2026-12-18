using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Models.Network;

namespace NETworkManager.Converters;

/// <summary>
///     Channel width of a WiFi network (<see cref="WiFiNetworkInfo" />) as text, e.g. "80 MHz", or "~80 MHz" if it was
///     estimated (see <see cref="WiFiNetworkInfo.IsChannelBandwidthEstimated" />).
/// </summary>
public sealed class WiFiChannelBandwidthToStringConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is not WiFiNetworkInfo info ? "-/-" : Format(info);
    }

    /// <summary>
    ///     Gets the channel width of a network as text (e.g. "80 MHz", "~80 MHz" if estimated).
    /// </summary>
    public static string Format(WiFiNetworkInfo info)
    {
        return Format(info.ChannelBandwidth, info.IsChannelBandwidthEstimated);
    }

    /// <summary>
    ///     Gets a channel width as text (e.g. "80 MHz", "~80 MHz" if estimated).
    /// </summary>
    /// <param name="channelBandwidth">Channel width in MHz.</param>
    /// <param name="isEstimated">The width is estimated from the band and the WiFi standard.</param>
    public static string Format(int channelBandwidth, bool isEstimated)
    {
        return $"{(isEstimated ? "~" : string.Empty)}{channelBandwidth} MHz";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}