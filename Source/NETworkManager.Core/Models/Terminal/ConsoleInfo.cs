using System;
using System.Text.Json.Serialization;
using NETworkManager.Models.Network;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Terminal;

/// <summary>
///     Console of the Terminal, e.g. PowerShell or the default distribution of WSL.
/// </summary>
public class ConsoleInfo : PropertyChangedBase, INamedReference
{
    public ConsoleInfo()
    {
    }

    /// <summary>
    ///     Creates a console.
    /// </summary>
    /// <param name="id">Internal ID (see <see cref="Id" />).</param>
    /// <param name="name">Name of the console.</param>
    /// <param name="filePath">Path of the executable.</param>
    /// <param name="arguments">Arguments that are always passed to the console.</param>
    public ConsoleInfo(Guid id, string name, string filePath, string arguments = null)
    {
        Id = id;
        Name = name;
        FilePath = filePath;
        Arguments = arguments;
    }

    /// <summary>
    ///     Internal ID of the console - profiles and groups reference a console by it, so a renamed console is still
    ///     found. Detected consoles have the same ID on every computer (see <see cref="ConsoleManager" />).
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    ///     Name of the console.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    ///     Path of the executable.
    /// </summary>
    public string FilePath { get; set; }

    /// <summary>
    ///     Arguments that are always passed to the console, e.g. "-d Ubuntu".
    /// </summary>
    public string Arguments { get; set; }

    /// <summary>
    ///     Indicates that the console is used if no other is selected.
    /// </summary>
    public bool IsDefault
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Indicates that the console is PowerShell: only PowerShell supports the remote console, a command and the
    ///     execution policy.
    /// </summary>
    [JsonIgnore]
    public bool IsPowerShell => ConsoleManager.IsPowerShell(FilePath);
}
