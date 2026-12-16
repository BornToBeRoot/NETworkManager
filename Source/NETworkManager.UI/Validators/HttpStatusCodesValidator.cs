using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;

namespace NETworkManager.Validators;

/// <summary>
///     Validates the success status codes of the HTTP check of the Ping Monitor: codes and ranges separated by ";"
///     (e.g. "200-299; 301"), see <see cref="HttpStatusCodeList" />.
/// </summary>
public class HttpStatusCodesValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        return HttpStatusCodeList.TryParse(value as string, out _)
            ? ValidationResult.ValidResult
            : new ValidationResult(false, Strings.EnterValidHttpStatusCodes);
    }
}
