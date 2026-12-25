using System;
using System.IO;

namespace NETworkManager.Models.Firewall;

/// <summary>
/// Represents a program associated with a firewall rule.
/// </summary>
public class FirewallRuleProgram
{
    /// <summary>
    /// Path of the program (as stored in the rule).
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Construct program reference for firewall rule.
    /// The path is converted to a full path, because Windows Firewall matches programs by their full path.
    /// Paths with environment variables (e.g. <c>%SystemRoot%\System32\svchost.exe</c>) and the keyword
    /// <c>System</c> (used by Windows built-in rules) are kept as they are, because they would otherwise be
    /// resolved relative to the current directory.
    /// </summary>
    /// <param name="pathToExe">Path of the program.</param>
    public FirewallRuleProgram(string pathToExe)
    {
        ArgumentNullException.ThrowIfNull(pathToExe);

        Name = pathToExe.Contains('%') || pathToExe.Equals("System", StringComparison.OrdinalIgnoreCase)
            ? pathToExe
            : Path.GetFullPath(pathToExe);
    }

    /// <summary>
    /// Returns the path of the program (as stored in the rule).
    /// </summary>
    public override string ToString() => Name;
}
