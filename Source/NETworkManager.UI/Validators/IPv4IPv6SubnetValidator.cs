using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Utilities;

namespace NETworkManager.Validators;

public class IPv4IPv6SubnetValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        return IPAddressHelper.TryParseSubnet(value as string, out _)
            ? ValidationResult.ValidResult
            : new ValidationResult(false, Strings.EnterValidSubnet);
    }
}