using System.Management.Automation.Language;

namespace NETworkManager.Utilities;

public static class PowerShellHelper
{
    /// <summary>
    ///     Escapes a string for safe embedding inside a PowerShell single-quoted string by doubling any single-quote
    ///     characters. PowerShell also accepts typographic quotes (e.g. <c>’</c>) as the end of the string.
    /// </summary>
    public static string EscapeSingleQuotes(string value) => CodeGeneration.EscapeSingleQuotedStringContent(value);
}
