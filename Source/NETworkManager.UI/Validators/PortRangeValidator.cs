using System.Globalization;
using System.Linq;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Utilities;

namespace NETworkManager.Validators;

/// <summary>
///     Validates ports and port ranges separated by ";" (e.g. "80; 443; 8000-8100"), see
///     <see cref="PortRangeHelper.IsValidPortOrPortRange" />.
/// </summary>
public class PortRangeValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        return value is string ports && ports.Split(';').All(PortRangeHelper.IsValidPortOrPortRange)
            ? ValidationResult.ValidResult
            : new ValidationResult(false, Strings.EnterValidPortOrPortRange);
    }
}
