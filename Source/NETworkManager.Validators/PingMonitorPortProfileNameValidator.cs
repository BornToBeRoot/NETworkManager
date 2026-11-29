using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;

namespace NETworkManager.Validators;

/// <summary>
///     Validates the name of a port profile of the Ping Monitor, see <see cref="PingMonitorPortProfile.IsValidName" />
///     (the name is entered instead of a port).
/// </summary>
public class PingMonitorPortProfileNameValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        return PingMonitorPortProfile.IsValidName(value as string)
            ? ValidationResult.ValidResult
            : new ValidationResult(false, Strings.ErrorMessage_PingMonitorPortProfileNameInvalid);
    }
}
