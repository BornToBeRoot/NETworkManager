using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using log4net;
using Microsoft.Win32;
using NETworkManager.Models.Network;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Terminal;

/// <summary>
///     Detects the installed consoles and finds the console to use.
/// </summary>
public static class ConsoleManager
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(ConsoleManager));

    // Fixed IDs of the detected consoles: a profile that uses one of them also works on other computers. Never change them.
    public static readonly Guid PowerShellId = new("6f1c5a0e-3b0d-4a53-9a57-0d1c8f0e7a01");
    public static readonly Guid WindowsPowerShellId = new("6f1c5a0e-3b0d-4a53-9a57-0d1c8f0e7a02");
    public static readonly Guid CommandPromptId = new("6f1c5a0e-3b0d-4a53-9a57-0d1c8f0e7a03");
    public static readonly Guid WslId = new("6f1c5a0e-3b0d-4a53-9a57-0d1c8f0e7a04");

    /// <summary>
    ///     File name of the Command Prompt.
    /// </summary>
    private const string CommandPromptFileName = "cmd.exe";

    /// <summary>
    ///     File name of the Windows Subsystem for Linux.
    /// </summary>
    private const string WslFileName = "wsl.exe";

    /// <summary>
    ///     Checks if the path is a supported console (by the file name): others, e.g. Windows Terminal, can't be embedded.
    /// </summary>
    /// <param name="filePath">Path of the executable.</param>
    /// <returns><c>true</c> if the console is supported.</returns>
    public static bool IsSupported(string filePath)
    {
        return IsPowerShell(filePath) || HasFileName(filePath, CommandPromptFileName) ||
               HasFileName(filePath, WslFileName);
    }

    /// <summary>
    ///     Checks if the path is PowerShell or Windows PowerShell (by the file name).
    /// </summary>
    /// <param name="filePath">Path of the executable.</param>
    /// <returns><c>true</c> if the console is PowerShell.</returns>
    public static bool IsPowerShell(string filePath)
    {
        return HasFileName(filePath, Terminal.PwshFileName) ||
               HasFileName(filePath, Terminal.WindowsPowerShellFileName);
    }

    private static bool HasFileName(string filePath, string fileName)
    {
        return string.Equals(GetFileName(filePath), fileName, StringComparison.OrdinalIgnoreCase);
    }

    private static string GetFileName(string filePath)
    {
        // Not Path.GetFileName: it depends on the platform (unit tests)
        return filePath?[(filePath.LastIndexOfAny(['\\', '/']) + 1)..].Trim();
    }

    /// <summary>
    ///     Detects the installed consoles (no process is started).
    /// </summary>
    /// <returns>Installed consoles, without a default.</returns>
    public static List<ConsoleInfo> Detect()
    {
        var systemFolder = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

        // PowerShell 7 from the Microsoft Store: the path of the alias. The real path contains the version, it is gone
        // after every update.
        var consoles = Create(
            GetExistingFile(Path.Combine(programFiles, "PowerShell", "7", Terminal.PwshFileName)) ??
            ApplicationHelper.Find(Terminal.PwshFileName),
            GetExistingFile(Path.Combine(systemFolder, "WindowsPowerShell", "v1.0", Terminal.WindowsPowerShellFileName)),
            GetExistingFile(Path.Combine(systemFolder, CommandPromptFileName)),
            HasWslDistribution() ? GetExistingFile(Path.Combine(systemFolder, WslFileName)) : null);

        Log.Info($"Detected consoles: {string.Join(", ", consoles.Select(x => $"\"{x.FilePath}\""))}");

        return consoles;
    }

    /// <summary>
    ///     Creates the list of the detected consoles from their paths (<c>null</c> if a console isn't installed).
    /// </summary>
    public static List<ConsoleInfo> Create(string powerShellPath, string windowsPowerShellPath, string commandPromptPath,
        string wslPath)
    {
        // Product names, not translated
        return
        [
            .. new[]
            {
                new ConsoleInfo(PowerShellId, "PowerShell", powerShellPath),
                new ConsoleInfo(WindowsPowerShellId, "Windows PowerShell", windowsPowerShellPath),
                new ConsoleInfo(CommandPromptId, "Command Prompt", commandPromptPath),
                new ConsoleInfo(WslId, "WSL", wslPath, "~")
            }.Where(x => !string.IsNullOrEmpty(x.FilePath))
        ];
    }

    private static string GetExistingFile(string filePath)
    {
        return File.Exists(filePath) ? filePath : null;
    }

    /// <summary>
    ///     wsl.exe is part of Windows, but it is only useful with an installed distribution.
    /// </summary>
    private static bool HasWslDistribution()
    {
        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Lxss");

            return key?.GetValue("DefaultDistribution") != null;
        }
        catch (Exception ex)
        {
            Log.Warn("Could not check if a WSL distribution is installed.", ex);

            return false;
        }
    }

    /// <summary>
    ///     Creates the list of a new installation, or of an update from a version with only one path (PowerShell).
    /// </summary>
    /// <param name="detectedConsoles">Installed consoles.</param>
    /// <param name="previousFilePath">Path that was used before, <c>null</c> if there is none or it doesn't exist.</param>
    /// <returns>Consoles with one default: the previous one, PowerShell or the first.</returns>
    public static List<ConsoleInfo> CreateInitialList(IEnumerable<ConsoleInfo> detectedConsoles,
        string previousFilePath = null)
    {
        List<ConsoleInfo> consoles = [.. detectedConsoles];

        ConsoleInfo defaultConsole = null;

        if (IsPowerShell(previousFilePath))
        {
            defaultConsole = consoles.FirstOrDefault(x =>
                x.FilePath.Equals(previousFilePath, StringComparison.OrdinalIgnoreCase));

            if (defaultConsole == null)
            {
                defaultConsole = new ConsoleInfo(Guid.NewGuid(), GetUniqueName(consoles, "PowerShell"), previousFilePath);
                consoles.Add(defaultConsole);
            }
        }

        defaultConsole ??= consoles.FirstOrDefault(x => x.IsPowerShell) ?? consoles.FirstOrDefault();

        SetDefault(consoles, defaultConsole);

        return consoles;
    }

    /// <summary>
    ///     Replaces the real path of PowerShell 7 of the Microsoft Store by its alias: the real path contains the version,
    ///     it is gone after every update.
    /// </summary>
    /// <param name="filePath">Path of PowerShell, can be gone already.</param>
    /// <param name="storeAlias">Alias, <c>null</c> if there is none.</param>
    /// <returns>Alias, or the path if it isn't from the Microsoft Store.</returns>
    // TODO (2028): Remove with PowerShellRename (only for the path of an old settings file)
    public static string ReplaceStorePath(string filePath, string storeAlias)
    {
        return storeAlias != null && IsStorePowerShell(filePath) ? storeAlias : filePath;
    }

    /// <summary>
    ///     Gets the alias of PowerShell 7 of the Microsoft Store.
    /// </summary>
    /// <returns>Path, <c>null</c> if it doesn't exist.</returns>
    // TODO (2028): Remove with PowerShellRename (only for the path of an old settings file)
    public static string GetStoreAlias()
    {
        return GetExistingFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "WindowsApps", Terminal.PwshFileName));
    }

    /// <summary>
    ///     PowerShell 7 of the Microsoft Store: ...\WindowsApps\Microsoft.PowerShell_7.x.x.x_x64__8wekyb3d8bbwe\pwsh.exe.
    /// </summary>
    // TODO (2028): Remove with PowerShellRename (only for the path of an old settings file)
    private static bool IsStorePowerShell(string filePath)
    {
        return HasFileName(filePath, Terminal.PwshFileName) &&
               filePath.Contains(@"\WindowsApps\Microsoft.PowerShell_", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Gets a name that is not used in the list, e.g. "PowerShell (2)".
    /// </summary>
    public static string GetUniqueName(IReadOnlyCollection<ConsoleInfo> consoles, string name)
    {
        var uniqueName = name;

        for (var i = 2; NamedReferenceInput.FindByName(consoles, uniqueName) != null; i++)
            uniqueName = $"{name} ({i})";

        return uniqueName;
    }

    /// <summary>
    ///     Gets the ID of a console after it was edited: the same one, so profiles that reference the console still find it
    ///     (also with a new name). The fixed ID of a detected console is only kept for the same program, otherwise e.g. a
    ///     shared profile with WSL would start it.
    /// </summary>
    /// <param name="console">Console before it was edited.</param>
    /// <param name="filePath">New path of the executable.</param>
    /// <returns>ID of the edited console.</returns>
    public static Guid GetEditedId(ConsoleInfo console, string filePath)
    {
        var isDetected = console.Id == PowerShellId || console.Id == WindowsPowerShellId ||
                         console.Id == CommandPromptId || console.Id == WslId;

        return isDetected && !HasFileName(filePath, GetFileName(console.FilePath)) ? Guid.NewGuid() : console.Id;
    }

    /// <summary>
    ///     Gets the detected consoles that are missing in the list (neither the ID nor the path without arguments).
    /// </summary>
    public static List<ConsoleInfo> GetMissing(IReadOnlyCollection<ConsoleInfo> consoles,
        IEnumerable<ConsoleInfo> detectedConsoles)
    {
        return
        [
            .. detectedConsoles.Where(detected => !consoles.Any(x => x.Id == detected.Id ||
                                                                     (string.IsNullOrWhiteSpace(x.Arguments) &&
                                                                      string.Equals(x.FilePath, detected.FilePath,
                                                                          StringComparison.OrdinalIgnoreCase))))
        ];
    }

    /// <summary>
    ///     Makes a console the default, the others lose it.
    /// </summary>
    public static void SetDefault(IReadOnlyCollection<ConsoleInfo> consoles, ConsoleInfo defaultConsole)
    {
        foreach (var console in consoles)
            console.IsDefault = ReferenceEquals(console, defaultConsole);
    }

    /// <summary>
    ///     Gets the default console.
    /// </summary>
    /// <param name="consoles">Consoles of the settings.</param>
    /// <param name="requiresPowerShell">
    ///     The session needs PowerShell (remote console or command): the first PowerShell if the default is another console.
    /// </param>
    /// <returns>Console, <c>null</c> if there is none.</returns>
    public static ConsoleInfo GetDefault(IReadOnlyCollection<ConsoleInfo> consoles, bool requiresPowerShell = false)
    {
        var defaultConsole = consoles.FirstOrDefault(x => x.IsDefault) ?? consoles.FirstOrDefault();

        return requiresPowerShell && defaultConsole is not { IsPowerShell: true }
            ? consoles.FirstOrDefault(x => x.IsPowerShell)
            : defaultConsole;
    }

    /// <summary>
    ///     Finds the console a profile or group uses: by the ID, otherwise by the name (e.g. a shared profile file and a
    ///     console that was added on each computer).
    /// </summary>
    /// <returns>Console, <c>null</c> if it isn't configured.</returns>
    public static ConsoleInfo Find(IReadOnlyCollection<ConsoleInfo> consoles, Guid id, string name)
    {
        return consoles.FirstOrDefault(x => x.Id != Guid.Empty && x.Id == id) ??
               NamedReferenceInput.FindByName(consoles, name);
    }

    /// <summary>
    ///     Gets the current version of a console: it is replaced by a new object with the same ID when it is edited.
    /// </summary>
    /// <returns>
    ///     Current console. The console itself if it was deleted, or changed to another program, e.g. from Command Prompt
    ///     to WSL (the arguments of the session don't fit anymore).
    /// </returns>
    public static ConsoleInfo GetCurrent(IReadOnlyCollection<ConsoleInfo> consoles, ConsoleInfo console)
    {
        return consoles.FirstOrDefault(x => x.Id == console.Id && IsSameProgram(x.FilePath, console.FilePath)) ?? console;
    }

    /// <summary>
    ///     Checks if both paths are the same program (by the file name). PowerShell and Windows PowerShell have the same
    ///     arguments.
    /// </summary>
    private static bool IsSameProgram(string filePath, string otherFilePath)
    {
        return (IsPowerShell(filePath) && IsPowerShell(otherFilePath)) ||
               HasFileName(filePath, GetFileName(otherFilePath));
    }

    /// <summary>
    ///     Gets the consoles that can be selected in a profile or group and the selected one. A console that isn't
    ///     configured on this computer is added without a path, so it isn't lost when the profile is saved.
    /// </summary>
    /// <param name="consoles">Consoles of the settings.</param>
    /// <param name="id">ID of the saved console, empty for none.</param>
    /// <param name="name">Name of the saved console.</param>
    /// <returns>Consoles and the selected one (the default if none was saved).</returns>
    public static (List<ConsoleInfo> Consoles, ConsoleInfo Selected) GetSelection(
        IReadOnlyCollection<ConsoleInfo> consoles, Guid id, string name)
    {
        List<ConsoleInfo> selection = [.. consoles];

        if (id == Guid.Empty && string.IsNullOrEmpty(name))
            return (selection, GetDefault(selection));

        var selected = Find(selection, id, name);

        if (selected == null)
        {
            selected = new ConsoleInfo(id, name, null);
            selection.Add(selected);
        }

        return (selection, selected);
    }

    /// <summary>
    ///     Gets the path of a console that exists on this computer: a detected console can be installed in another folder
    ///     (e.g. shared settings). Not if its path was changed to another program.
    /// </summary>
    /// <returns>Path, the configured one if none exists.</returns>
    public static string GetFilePath(ConsoleInfo console)
    {
        if (File.Exists(console.FilePath))
            return console.FilePath;

        return Detect().FirstOrDefault(x => x.Id == console.Id &&
                                            HasFileName(x.FilePath, GetFileName(console.FilePath)))?.FilePath ??
               console.FilePath;
    }
}
