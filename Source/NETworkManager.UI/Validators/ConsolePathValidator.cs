using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Terminal;

namespace NETworkManager.Validators;

/// <summary>
///     Validates that the file is a console that can be embedded (PowerShell, Windows PowerShell, Command Prompt, WSL).
/// </summary>
public class ConsolePathValidator : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        return ConsoleManager.IsSupported(value as string)
            ? ValidationResult.ValidResult
            : new ValidationResult(false, Strings.NoValidConsolePath);
    }
}