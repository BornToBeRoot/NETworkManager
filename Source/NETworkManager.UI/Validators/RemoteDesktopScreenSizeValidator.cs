using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.RemoteDesktop;

namespace NETworkManager.Validators;

/// <summary>
///     Checks if the value is a width or height supported by the RDP client.
/// </summary>
public class RemoteDesktopScreenSizeValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        return int.TryParse(value as string, out var size) &&
               size is >= RemoteDesktopDisplay.MinSize and <= RemoteDesktopDisplay.MaxSize
            ? ValidationResult.ValidResult
            : new ValidationResult(false, Strings.EnterValidScreenSize);
    }
}
