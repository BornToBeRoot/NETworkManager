using NETworkManager.Models;
using System.IO;
using System.Security.Principal;

namespace NETworkManager.Settings;

/// <summary>
///     Class includes static and dynamic configuration used in the application
///     across multiple windows, views, dialogs, etc.
/// </summary>
public static class ConfigurationManager
{
    /// <summary>
    ///     Name of the file that indicates that the application is portable.
    /// </summary>
    private const string IsPortableFileName = "IsPortable";

    /// <summary>
    ///     Extension of the file that indicates that the application is portable.
    /// </summary>
    private const string IsPortableExtension = "settings";

    /// <summary>
    ///     Create a new instance of the <see cref="ConfigurationManager" /> class and load static configuration.
    /// </summary>
    static ConfigurationManager()
    {
        Current = new ConfigurationInfo(
            isAdmin: new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator),
            isPortable: File.Exists(Path.Combine(AssemblyManager.Current.Location, $"{IsPortableFileName}.{IsPortableExtension}"))
        );
    }

    /// <summary>
    ///     Current <see cref="ConfigurationInfo" /> that is used in the application.
    /// </summary>
    public static ConfigurationInfo Current { get; }

    /// <summary>
    ///     A dialog is open (<see cref="OnDialogOpen" /> was called, but not <see cref="OnDialogClose" />).
    /// </summary>
    public static bool IsDialogOpen { get; private set; }

    /// <summary>
    ///     Method can be called before opening a dialog to fix airspace issues.
    ///     Call the <see cref="OnDialogClose" /> method after the dialog has been closed.
    /// </summary>
    /// <param name="useScreenshot">
    ///     Show a screenshot of the view, otherwise it is only hidden (another dialog is still visible and would be part
    ///     of the screenshot).
    /// </param>
    public static void OnDialogOpen(bool useScreenshot = true)
    {
        IsDialogOpen = true;

        if (!HasEmbeddedWindow())
            return;

        // Keep the screenshot (or the hidden view) if it is already replaced
        if (!Current.FixAirspace)
            Current.FixAirspaceUseScreenshot = useScreenshot;

        Current.FixAirspace = true;
    }

    /// <summary>
    ///     Method must be called after closing a dialog if <see cref="OnDialogOpen" /> was called before.
    /// </summary>
    public static void OnDialogClose()
    {
        IsDialogOpen = false;

        Current.FixAirspace = false;
    }

    /// <summary>
    ///     Method must be called after another application is shown. A dialog can still be open (e.g. the run command),
    ///     which would be hidden behind an embedded window of the application.
    /// </summary>
    public static void OnApplicationChanged()
    {
        if (!IsDialogOpen)
            return;

        // The screenshot shows the previous application, and a new one would contain the dialog
        Current.FixAirspaceUseScreenshot = false;
        Current.FixAirspace = HasEmbeddedWindow();
    }

    /// <summary>
    ///     Method must be called after a tab with an embedded window is shown. A dialog can still be open (e.g. the run
    ///     command), which would be hidden behind the first tab.
    /// </summary>
    public static void OnTabOpened()
    {
        if (!IsDialogOpen || !HasEmbeddedWindow())
            return;

        // A screenshot that is already shown doesn't contain the new tab
        Current.FixAirspaceUseScreenshot = false;
        Current.FixAirspace = true;
    }

    /// <summary>
    ///     Checks if the current application has a tab with an embedded window, which is always drawn above a dialog.
    /// </summary>
    private static bool HasEmbeddedWindow()
    {
        return Current.CurrentApplication switch
        {
            ApplicationName.RemoteDesktop => Current.RemoteDesktopTabCount > 0,
            ApplicationName.PowerShell => Current.PowerShellTabCount > 0,
            ApplicationName.PuTTY => Current.PuTTYTabCount > 0,
            ApplicationName.TigerVNC => Current.TigerVNCTabCount > 0,
            ApplicationName.WebConsole => Current.WebConsoleTabCount > 0,
            _ => false
        };
    }
}