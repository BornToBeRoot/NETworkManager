using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Firewall;

namespace NETworkManager.Validators;

/// <summary>
/// Validates that the input is empty (meaning all ports) or contains ports and port ranges of a firewall rule, see
/// <see cref="FirewallRuleParser.AreValidPorts"/>.
/// </summary>
public class EmptyOrFirewallPortValidator : ValidationRule
{
    /// <inheritdoc />
    public override ValidationResult Validate(object value, CultureInfo cultureInfo) =>
        FirewallRuleParser.AreValidPorts(value as string)
            ? ValidationResult.ValidResult
            : new ValidationResult(false, Strings.EnterValidPortOrPortRange);
}
