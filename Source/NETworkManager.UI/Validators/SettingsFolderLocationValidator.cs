using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Settings;

namespace NETworkManager.Validators;

/// <summary>
///     Validates that a folder can be used as location of the settings (it's not the folder of the local settings).
/// </summary>
public class SettingsFolderLocationValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        return SettingsManager.IsLocalSettingsFolder($"{value}")
            ? new ValidationResult(false, Strings.FolderIsUsedForTheLocalSettingsMessage)
            : ValidationResult.ValidResult;
    }
}
