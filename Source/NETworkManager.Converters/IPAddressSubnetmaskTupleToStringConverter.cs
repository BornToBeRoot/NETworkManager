using System;
using System.Globalization;
using System.Net;
using System.Windows.Data;
using NETworkManager.Models.Network;

namespace NETworkManager.Converters;

/// <summary>
///     Convert an IPv4 address with subnet mask (<see cref="Tuple{IPAddress, IPAddress}" />) to a string in the CIDR
///     notation (e.g. "192.168.178.20/24"), one line of the IPv4 addresses in the Network Interface.
/// </summary>
public sealed class IPAddressSubnetmaskTupleToStringConverter : IValueConverter
{
    /// <summary>
    ///     Convert an IPv4 address with subnet mask to a string.
    /// </summary>
    /// <param name="value">IPv4 address with subnet mask as <see cref="Tuple{IPAddress, IPAddress}" />.</param>
    /// <param name="targetType"></param>
    /// <param name="parameter"></param>
    /// <param name="culture"></param>
    /// <returns>IPv4 address with the CIDR, "-/-" for other values.</returns>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is Tuple<IPAddress, IPAddress> ipAddress
            ? IPv4Address.ConvertIPAddressWithSubnetmaskListToString([ipAddress])
            : "-/-";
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
