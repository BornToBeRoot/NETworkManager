using System.Threading.Tasks;
using Microsoft.Win32;

namespace NETworkManager.Settings;

/// <summary>
///     Class to manage the autostart of the application
/// </summary>
public static class AutostartManager
{
    // Key where the autorun entries for the current user are stored
    private const string RunKeyCurrentUser = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>
    ///     Indicates if the application autostart is enabled.
    /// </summary>
    public static bool IsEnabled
    {
        get
        {
            using var registryKey = Registry.CurrentUser.OpenSubKey(RunKeyCurrentUser);

            return registryKey?.GetValue(ConfigurationManager.Current.ApplicationName) != null;
        }
    }

    /// <summary>
    ///     Enable the autostart of the application async.
    /// </summary>
    /// <returns><see cref="Task" /> to wait for.</returns>
    public static Task EnableAsync()
    {
        return Task.Run(() => Enable());
    }

    /// <summary>
    ///     Enable the autostart of the application.
    /// </summary>
    public static void Enable()
    {
        // Created if it doesn't exist
        using var registryKey = Registry.CurrentUser.CreateSubKey(RunKeyCurrentUser, true);

        registryKey.SetValue(ConfigurationManager.Current.ApplicationName,
            GetCommand(ConfigurationManager.Current.ApplicationFullName));
    }

    /// <summary>
    ///     Gets the command for the autostart entry.
    /// </summary>
    /// <param name="applicationFullName">Path of the .exe.</param>
    /// <returns>Command with the quoted path (it can contain spaces, e.g. "C:\Program Files\...").</returns>
    public static string GetCommand(string applicationFullName)
    {
        return $"\"{applicationFullName}\" {CommandLineManager.ParameterAutostart}";
    }

    /// <summary>
    ///     Disable the autostart of the application async.
    /// </summary>
    /// <returns><see cref="Task" /> to wait for.</returns>
    public static Task DisableAsync()
    {
        return Task.Run(() => Disable());
    }

    /// <summary>
    ///     Disable the autostart of the application.
    /// </summary>
    public static void Disable()
    {
        using var registryKey = Registry.CurrentUser.OpenSubKey(RunKeyCurrentUser, true);

        // Nothing to disable
        registryKey?.DeleteValue(ConfigurationManager.Current.ApplicationName, false);
    }
}