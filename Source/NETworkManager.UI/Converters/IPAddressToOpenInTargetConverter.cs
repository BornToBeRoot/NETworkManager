using System;
using System.Globalization;
using System.Net;
using System.Windows.Data;
using NETworkManager.Models;

namespace NETworkManager.Converters;

/// <summary>
///     Convert an IP address (<see cref="IPAddress" /> or an IP address with subnet mask as
///     <see cref="Tuple{IPAddress, IPAddress}" />) to its <see cref="OpenInTarget" /> ("Open in" menu, e.g. of a gateway
///     or DNS server in the Network Interface).
/// </summary>
public sealed class IPAddressToOpenInTargetConverter : IValueConverter
{
    /// <summary>
    ///     Convert an IP address to its <see cref="OpenInTarget" />.
    /// </summary>
    /// <param name="value">IP address as <see cref="IPAddress" /> or <see cref="Tuple{IPAddress, IPAddress}" />.</param>
    /// <param name="targetType"></param>
    /// <param name="parameter"></param>
    /// <param name="culture"></param>
    /// <returns>Target with the IP address and the URL of the Web Console, null for other values.</returns>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var ipAddress = value switch
        {
            IPAddress address => address,
            Tuple<IPAddress, IPAddress> tuple => tuple.Item1,
            _ => null
        };

        // FromHost also sets the URL of the Web Console (e.g. the web interface of the gateway)
        return ipAddress == null ? null : OpenInTarget.FromHost(ipAddress.ToString());
    }

    /// <summary>
    ///     !!! Method not implemented !!!
    /// </summary>
    /// <param name="value"></param>
    /// <param name="targetType"></param>
    /// <param name="parameter"></param>
    /// <param name="culture"></param>
    /// <returns></returns>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
