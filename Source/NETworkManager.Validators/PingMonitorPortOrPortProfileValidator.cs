using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;
using NETworkManager.Settings;

namespace NETworkManager.Validators;

/// <summary>
///     Validates the port of the TCP checks of the Ping Monitor: a port ("443" or "443/tcp") or the name of a port
///     profile of the Ping Monitor, see <see cref="PingMonitorPortProfile.TryResolvePort" />.
/// </summary>
public class PingMonitorPortOrPortProfileValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        return PingMonitorPortProfile.TryResolvePort(value as string, SettingsManager.Current.PingMonitor_PortProfiles,
            out _)
            ? ValidationResult.ValidResult
            : new ValidationResult(false, Strings.EnterValidPortOrPortProfile);
    }
}
