using System;
using System.Globalization;
using System.Net;
using System.Windows.Data;
using NETworkManager.Models.Network;
using NETworkManager.Utilities;

namespace NETworkManager.Converters;

public sealed class ValidateSubnetCalculatorSubnettingConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        // if Validation.HasError is true...
        if ((bool)values[0] || (bool)values[1])
            return false;

        var subnet = (values[2] as string)?.Trim();
        var newSubnetmaskOrCidr = (values[3] as string)?.Trim();

        // Catch null exceptions...
        if (string.IsNullOrEmpty(subnet) || string.IsNullOrEmpty(newSubnetmaskOrCidr))
            return false;

        if (!IPAddressHelper.TryParseSubnet(subnet, out var network))
            return false;

        // Support subnetmask like 255.255.255.0
        int newCidr = RegexHelper.SubnetmaskRegex().IsMatch(newSubnetmaskOrCidr)
            ? System.Convert.ToByte(Subnetmask.ConvertSubnetmaskToCidr(IPAddress.Parse(newSubnetmaskOrCidr)))
            : System.Convert.ToByte(newSubnetmaskOrCidr.TrimStart('/'));

        // Compare
        return newCidr > network.Cidr;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}