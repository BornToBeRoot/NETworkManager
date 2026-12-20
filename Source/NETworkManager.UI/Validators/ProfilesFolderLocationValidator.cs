using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Settings;
using NETworkManager.Utilities;

namespace NETworkManager.Validators;

/// <summary>
///     Validates that a folder can be used as location of the profiles: it's not the folder of the settings or of the
///     local settings (all JSON files in it are listed as profile files, a profile could overwrite the settings).
/// </summary>
public class ProfilesFolderLocationValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        if (DirectoryHelper.IsSameFolder($"{value}", SettingsManager.GetSettingsFolderLocation()))
            return new ValidationResult(false, Strings.FolderIsUsedForTheSettingsMessage);

        return DirectoryHelper.IsSameFolder($"{value}", LocalSettingsManager.GetSettingsFolderLocation())
            ? new ValidationResult(false, Strings.FolderIsUsedForTheLocalSettingsMessage)
            : ValidationResult.ValidResult;
    }
}
