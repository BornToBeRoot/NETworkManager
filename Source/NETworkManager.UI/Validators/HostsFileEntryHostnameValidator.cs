using NETworkManager.Localization.Resources;
using NETworkManager.Models.HostsFileEditor;
using System.Globalization;
using System.Windows.Controls;

namespace NETworkManager.Validators;

public class HostsFileEntryHostnameValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        return HostsFileContent.AreHostnames(value as string)
            ? ValidationResult.ValidResult
            : new ValidationResult(false, Strings.EnterValidHostsFileEntryHostname);
    }
}
