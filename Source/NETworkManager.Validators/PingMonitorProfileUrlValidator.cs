using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Utilities;

namespace NETworkManager.Validators;

/// <summary>
///     Validates the URL of the HTTP checks of a Ping Monitor profile, which may contain the <c>{{Host}}</c>
///     placeholder: with a dummy host, the same rules as the input of the Ping Monitor (http / https, no credentials).
/// </summary>
public class PingMonitorProfileUrlValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        var input = PlaceholderHelper.Replace(value as string ?? string.Empty, PlaceholderHelper.Host,
            "placeholder-host");

        return HttpUrlHelper.TryParse(input, out _)
            ? ValidationResult.ValidResult
            : new ValidationResult(false, Strings.EnterValidWebsiteUri);
    }
}
