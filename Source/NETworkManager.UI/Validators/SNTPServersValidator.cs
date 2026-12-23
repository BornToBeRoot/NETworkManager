using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;
using NETworkManager.Settings;

namespace NETworkManager.Validators;

/// <summary>
///     Validates an SNTP server input: names of SNTP servers and SNTP servers (IP address or hostname, optional port)
///     separated by ";" (e.g. "Cloudflare; 10.0.0.1"), see <see cref="SNTPServer.TryResolveServers" />.
/// </summary>
public class SNTPServersValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        return SNTPServer.TryResolveServers(value as string, SettingsManager.Current.SNTPLookup_SNTPServers, out _,
            out _)
            ? ValidationResult.ValidResult
            : new ValidationResult(false, Strings.EnterValidSNTPServersOrSNTPServerProfiles);
    }
}
