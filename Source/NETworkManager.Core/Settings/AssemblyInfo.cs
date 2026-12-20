using System;

namespace NETworkManager.Settings;

/// <summary>
///     Class contains information about the current executing assembly.
/// </summary>
public class AssemblyInfo
{
    /// <summary>
    ///     Version of the current executing assembly.
    ///     Like "2022.12.24.0".
    /// </summary>
    public Version Version { get; init; }

    /// <summary>
    ///     Folder of the current executing assembly.
    ///     Like "C:\Program Files\NETworkManager".
    /// </summary>
    public string Location { get; init; }

    /// <summary>
    ///     Path of the executable of the application.
    ///     Like "C:\Program Files\NETworkManager\NETworkManager.exe".
    /// </summary>
    public string FilePath { get; init; }

    /// <summary>
    ///     Name of the current executing assembly.
    ///     Like "NETworkManager".
    /// </summary>
    public string Name { get; init; }
}
