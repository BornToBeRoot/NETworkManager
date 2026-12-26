using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;

namespace NETworkManager.Validators;

/// <summary>
///     Checks if the value can be the username of a Windows account, see <see cref="WindowsLogon.IsValidUsername" />.
/// </summary>
public class WindowsAccountNameValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        return WindowsLogon.IsValidUsername(value as string)
            ? ValidationResult.ValidResult
            : new ValidationResult(false, Strings.EnterValidUsername);
    }
}
