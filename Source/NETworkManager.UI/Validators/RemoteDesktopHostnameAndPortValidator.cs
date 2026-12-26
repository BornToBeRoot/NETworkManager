using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.RemoteDesktop;

namespace NETworkManager.Validators;

public class RemoteDesktopHostnameAndPortValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        var hostnameAndPort = value as string ?? string.Empty;

        if (RemoteDesktopHost.TryParse(hostnameAndPort, out _, out _))
            return ValidationResult.ValidResult;

        return new ValidationResult(false,
            hostnameAndPort.Contains(':') ? Strings.EnterValidHostnameAndPort : Strings.EnterValidHostname);
    }
}
