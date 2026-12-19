using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Profiles;
using NETworkManager.Settings;
using NETworkManager.Utilities;

namespace NETworkManager.Validators;

/// <summary>
///     Validates that a folder can be used as location of the settings: it's not the folder of the local settings or of
///     the profiles (all JSON files in it are listed as profile files, a profile could overwrite the settings).
/// </summary>
public class SettingsFolderLocationValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        if (SettingsManager.IsLocalSettingsFolder($"{value}"))
            return new ValidationResult(false, Strings.FolderIsUsedForTheLocalSettingsMessage);

        return DirectoryHelper.IsSameFolder($"{value}", ProfileManager.GetProfilesFolderLocation())
            ? new ValidationResult(false, Strings.FolderIsUsedForTheProfilesMessage)
            : ValidationResult.ValidResult;
    }
}
