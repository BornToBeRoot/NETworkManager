using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Firewall;

namespace NETworkManager.Validators;

/// <summary>
/// Validates that the input is empty (meaning "Any") or contains addresses of a firewall rule, see
/// <see cref="FirewallRuleParser.AreValidAddresses"/>.
/// </summary>
public class EmptyOrFirewallAddressValidator : ValidationRule
{
    /// <summary>
    /// Validate a local address. <c>New-NetFirewallRule</c> / <c>Set-NetFirewallRule</c> reject all keywords
    /// except <c>Any</c> for <c>-LocalAddress</c> (e.g. <c>LocalSubnet</c> is only valid for <c>-RemoteAddress</c>).
    /// </summary>
    public bool IsLocalAddress { get; set; }

    /// <inheritdoc />
    public override ValidationResult Validate(object value, CultureInfo cultureInfo) =>
        FirewallRuleParser.AreValidAddresses(value as string, IsLocalAddress)
            ? ValidationResult.ValidResult
            : new ValidationResult(false, IsLocalAddress ? Strings.EnterValidFirewallLocalAddress : Strings.EnterValidFirewallAddress);
}
