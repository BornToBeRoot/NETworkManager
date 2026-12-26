using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Utilities;

namespace NETworkManager.Validators;

public class MACAddressValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        return MACAddressHelper.IsMACAddress(value as string)
            ? ValidationResult.ValidResult
            : new ValidationResult(false, Strings.EnterValidMACAddress);
    }
}