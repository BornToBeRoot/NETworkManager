using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;

namespace NETworkManager.Validators;

/// <summary>
/// Validates the name or description of a firewall rule. Windows doesn't allow the character <c>|</c>.
/// </summary>
public class FirewallRuleTextValidator : ValidationRule
{
    /// <summary>
    /// Allow an empty text (description).
    /// </summary>
    public bool AllowEmpty { get; set; }

    /// <inheritdoc />
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        var text = value as string;

        if (!AllowEmpty && string.IsNullOrWhiteSpace(text))
            return new ValidationResult(false, Strings.FieldCannotBeEmpty);

        return text?.Contains('|') == true
            ? new ValidationResult(false, string.Format(Strings.CharacterXIsNotAllowed, "|"))
            : ValidationResult.ValidResult;
    }
}
