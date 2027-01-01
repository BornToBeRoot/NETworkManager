using System.Globalization;
using System.Net.Sockets;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Utilities;

namespace NETworkManager.Validators;

public class IPv4SubnetValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        return IPAddressHelper.TryParseSubnet(value as string, out var network) &&
               network.AddressFamily == AddressFamily.InterNetwork
            ? ValidationResult.ValidResult
            : new ValidationResult(false, Strings.EnterValidSubnet);
    }
}