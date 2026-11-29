using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;

namespace NETworkManager.Validators;

/// <summary>
///     Validates the port of a port profile of the Ping Monitor ("443" or "443/tcp"), with the same parser that reads
///     it, see <see cref="PingMonitorPortProfile.TryParsePort" />.
/// </summary>
public class PingMonitorPortValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        return PingMonitorPortProfile.TryParsePort(value as string, out _)
            ? ValidationResult.ValidResult
            : new ValidationResult(false, Strings.EnterValidPort);
    }
}
