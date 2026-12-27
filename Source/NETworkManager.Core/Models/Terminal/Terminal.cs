using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using log4net;
using Microsoft.Win32;

namespace NETworkManager.Models.Terminal;

/// <summary>
///     Class with static methods for the consoles of the Terminal.
/// </summary>
public static class Terminal
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(Terminal));

    /// <summary>
    /// Windows PowerShell file name.
    /// </summary>
    public const string WindowsPowerShellFileName = "powershell.exe";

    /// <summary>
    /// PowerShell Core file name.
    /// </summary>
    public const string PwshFileName = "pwsh.exe";

    /// <summary>
    ///     Default SZ registry keys for the global console profile.
    /// </summary>
    private static readonly List<Tuple<string, string>> DefaultProfileRegkeysSzBase =
        [
            new("FaceName", "Consolas")
        ];

    /// <summary>
    ///     Default DWORD registry keys for the global console profile.
    /// </summary>
    private static readonly List<Tuple<string, int>> DefaultProfileRegkeysDwordBase =
    [
        new("CursorType", 1),
        new("FontFamily", 54),    // 36
        new("FontSize", 1179648), // 120000
        new("FontWeight", 400)    // 190
    ];

    /// <summary>
    ///     Default DWORD registry keys for the global console profile to delete.
    /// </summary>
    private static readonly List<string> DefaultProfileRegkeysDwordDelete = [
        "ScreenColors"
    ];

    /// <summary>
    ///     Real paths of App Execution Aliases (Microsoft Store), resolved once per start of the application (the real
    ///     path contains the version and changes with every update). Lazy, so parallel calls start the alias only once;
    ///     a failed resolve is removed and tried again next time.
    /// </summary>
    private static readonly ConcurrentDictionary<string, Lazy<string>> ResolvedAliases = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     Write default (global) console profile to registry: the console settings of Windows (conhost) in
    ///     HKCU\Console\&lt;title&gt;, the title is the path of the started executable (\ replaced by _, the Windows
    ///     directory as %SystemRoot%).
    ///
    ///     PowerShell from the Microsoft Store is started via an App Execution Alias (e.g.
    ///     %LocalAppData%\Microsoft\WindowsApps\Microsoft.PowerShell_8wekyb3d8bbwe\pwsh.exe), which starts the real
    ///     executable in C:\Program Files\WindowsApps\Microsoft.PowerShell_7.x.x.0_x64__8wekyb3d8bbwe\pwsh.exe - write
    ///     the profile for the real path too (<see cref="ResolveAppExecutionAlias" />), so it applies whichever the
    ///     console uses as title.
    /// </summary>
    /// <param name="background">Background of the console (DefaultBackground, ColorTable00).</param>
    /// <param name="foreground">Text of the console (ColorTable07).</param>
    /// <param name="boldForeground">Bright white text of the console (ColorTable15), not readable on a light background.</param>
    /// <param name="consolePath">Path of the console, e.g. PowerShell, cmd.exe or wsl.exe.</param>
    public static void WriteDefaultProfileToRegistry((byte R, byte G, byte B) background,
        (byte R, byte G, byte B) foreground, (byte R, byte G, byte B) boldForeground, string consolePath)
    {
        WriteProfile(background, foreground, boldForeground, consolePath);
    }

    /// <summary>
    ///     Real path of an App Execution Alias, resolved once per start of the application (the real path contains
    ///     the version and changes with every update). Starts the alias the first time (can take a moment, call it in
    ///     the background); a failed resolve is tried again with the next call.
    /// </summary>
    /// <param name="aliasPath">Path of the App Execution Alias.</param>
    /// <returns>
    ///     Real path, or <see langword="null" /> if it could not be resolved, is the alias itself or the alias is not
    ///     PowerShell (only pwsh.exe / powershell.exe understand the arguments used to resolve it).
    /// </returns>
    public static string ResolveAppExecutionAlias(string aliasPath)
    {
        var fileName = Path.GetFileName(aliasPath);

        if (!string.Equals(fileName, PwshFileName, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(fileName, WindowsPowerShellFileName, StringComparison.OrdinalIgnoreCase))
            return null;

        var resolved = ResolvedAliases.GetOrAdd(aliasPath,
            x => new Lazy<string>(() => StartAndResolveAppExecutionAlias(x)));
        var realPath = resolved.Value;

        // Not resolved (e.g. timeout): try again with the next call
        if (string.IsNullOrEmpty(realPath))
        {
            ResolvedAliases.TryRemove(new KeyValuePair<string, Lazy<string>>(aliasPath, resolved));

            return null;
        }

        return string.Equals(realPath, aliasPath, StringComparison.OrdinalIgnoreCase) ? null : realPath;
    }

    /// <summary>
    ///     Whether the path is an App Execution Alias of an app from the Microsoft Store
    ///     (%LocalAppData%\Microsoft\WindowsApps\...).
    /// </summary>
    public static bool IsAppExecutionAlias(string path)
    {
        var aliasFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "WindowsApps") + Path.DirectorySeparatorChar;

        return !string.IsNullOrEmpty(path) && path.StartsWith(aliasFolder, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Resolves the real executable of an App Execution Alias: starts it and asks for the path of its own process
    ///     (works with Windows PowerShell and PowerShell 7).
    /// </summary>
    /// <returns>Real path or <see langword="null" /> if it could not be resolved.</returns>
    private static string StartAndResolveAppExecutionAlias(string aliasPath)
    {
        try
        {
            ProcessStartInfo info = new()
            {
                FileName = aliasPath,
                Arguments = "-NoLogo -NoProfile -NonInteractive -Command \"(Get-Process -Id $PID).Path\"",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(info);

            if (process == null)
                return null;

            // Read asynchronously, so the timeout also applies if the process doesn't end (ReadToEnd would block)
            var outputTask = process.StandardOutput.ReadToEndAsync();

            if (!process.WaitForExit(10000))
            {
                process.Kill(true);
                Log.Warn($"Timeout while resolving the App Execution Alias \"{aliasPath}\".");

                return null;
            }

            if (!outputTask.Wait(2000))
                return null;

            var output = outputTask.Result.Trim();

            Log.Info($"App Execution Alias \"{aliasPath}\" resolved to \"{output}\".");

            return File.Exists(output) ? output : null;
        }
        catch (Exception ex)
        {
            Log.Error($"Could not resolve the App Execution Alias \"{aliasPath}\".", ex);

            return null;
        }
    }

    /// <summary>
    ///     Writes the profile for the console title of the executable path.
    /// </summary>
    private static void WriteProfile((byte R, byte G, byte B) background, (byte R, byte G, byte B) foreground,
        (byte R, byte G, byte B) boldForeground, string consolePath)
    {
        var registryPath = @"Console\";

        var systemRoot = Environment.ExpandEnvironmentVariables("%SystemRoot%");

        // Windows PowerShell --> HKCU:\Console\%SystemRoot%_System32_WindowsPowerShell_v1.0_powershell.exe
        if (consolePath.StartsWith(systemRoot, StringComparison.OrdinalIgnoreCase))
            registryPath += "%SystemRoot%" + consolePath.Substring(systemRoot.Length).Replace(@"\", "_");
        // PWSH -->  HKCU:\Console\C:_Program Files_PowerShell_7_pwsh.exe
        else
            registryPath += consolePath.Replace(@"\", "_");

        Log.Info($"Registry path for console profile: \"{registryPath}\"");

        var registryKey = Registry.CurrentUser.OpenSubKey(registryPath, true);

        registryKey ??= Registry.CurrentUser.CreateSubKey(registryPath);

        if (registryKey != null)
        {
            foreach (var item in DefaultProfileRegkeysDwordBase)
                registryKey.SetValue(item.Item1, item.Item2);

            // Colors of the application theme (COLORREF: 0x00BBGGRR), the console blends into the application
            registryKey.SetValue("DefaultBackground", ToColorRef(background));
            registryKey.SetValue("ColorTable00", ToColorRef(background));
            registryKey.SetValue("ColorTable07", ToColorRef(foreground));
            registryKey.SetValue("ColorTable15", ToColorRef(boldForeground));

            foreach (var item in DefaultProfileRegkeysSzBase)
                registryKey.SetValue(item.Item1, item.Item2);

            foreach (var item in DefaultProfileRegkeysDwordDelete) registryKey.DeleteValue(item, false);
        }

        registryKey?.Close();
    }

    private static int ToColorRef((byte R, byte G, byte B) color) => color.R | (color.G << 8) | (color.B << 16);

    /// <summary>
    ///     Build command line arguments based on a <see cref="TerminalSessionInfo" />.
    /// </summary>
    /// <param name="sessionInfo">Instance of <see cref="TerminalSessionInfo" />.</param>
    /// <returns>Command line arguments like "-NoExit -ExecutionPolicy RemoteSigned ...".</returns>
    public static string BuildCommandLine(TerminalSessionInfo sessionInfo)
    {
        var isPowerShell = sessionInfo.Console.IsPowerShell;

        // Executed in the scope of the prompt (dot sourcing), so its variables and functions can be used afterwards
        var command = isPowerShell switch
        {
            true when sessionInfo.EnableRemoteConsole => $"Enter-PSSession -ComputerName {sessionInfo.Host}",
            true when !string.IsNullOrWhiteSpace(sessionInfo.Command) => $". {{{sessionInfo.Command}}}",
            _ => null
        };

        string[] arguments =
        [
            isPowerShell ? $"-NoExit -ExecutionPolicy {sessionInfo.ExecutionPolicy}" : null,
            sessionInfo.Console.Arguments?.Trim(),
            sessionInfo.AdditionalCommandLine?.Trim(),
            command == null ? null : $"-Command \"{EscapeQuotes(command)}\""
        ];

        return string.Join(" ", arguments.Where(x => !string.IsNullOrEmpty(x)));
    }

    /// <summary>
    ///     Creates the start info of the console of a session (its own window, in the user folder).
    /// </summary>
    /// <param name="sessionInfo">Session, <see cref="TerminalSessionInfo.Console" /> is set.</param>
    /// <returns>Start info.</returns>
    public static ProcessStartInfo CreateStartInfo(TerminalSessionInfo sessionInfo)
    {
        return new ProcessStartInfo
        {
            FileName = ConsoleManager.GetFilePath(sessionInfo.Console),
            Arguments = BuildCommandLine(sessionInfo),
            // Otherwise the folder of the application
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        };
    }

    /// <summary>
    ///     Escapes the quotes of an argument, and the backslashes before them, for the command line.
    /// </summary>
    private static string EscapeQuotes(string argument)
    {
        return Regex.Replace(argument, @"(\\*)(""|$)", x => x.Groups[1].Value + x.Groups[1].Value +
                                                          (x.Groups[2].Length > 0 ? "\\\"" : string.Empty));
    }
}
