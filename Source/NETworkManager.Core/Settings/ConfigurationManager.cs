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

    private static bool _isDialogOpen;

    /// <summary>
    ///     Method can be called before opening a dialog to fix airspace issues.
    ///     Call the <see cref="OnDialogClose" /> method after the dialog has been closed.
    /// </summary>
    public static void OnDialogOpen()
    {
        _isDialogOpen = true;

        switch (Current.CurrentApplication)
        {
            case ApplicationName.RemoteDesktop when Current.RemoteDesktopTabCount > 0:
            case ApplicationName.PowerShell when Current.PowerShellTabCount > 0:
            case ApplicationName.PuTTY when Current.PuTTYTabCount > 0:
            case ApplicationName.TigerVNC when Current.TigerVNCTabCount > 0:
            case ApplicationName.WebConsole when Current.WebConsoleTabCount > 0:
                Current.FixAirspace = true;
                break;
        }
    }

    /// <summary>
    ///     Method must be called after closing a dialog if <see cref="OnDialogOpen" /> was called before.
    /// </summary>
    public static void OnDialogClose()
    {
        _isDialogOpen = false;

        Current.FixAirspace = false;
    }

    /// <summary>
    ///     Method must be called after another application is shown. A dialog can still be open (e.g. the run command),
    ///     which would be hidden behind an embedded window of the application.
    /// </summary>
    public static void OnApplicationChanged()
    {
        if (!_isDialogOpen)
            return;

        // Reset, so that the view that is shown now is updated as well
        Current.FixAirspace = false;

        OnDialogOpen();
    }

    /// <summary>
    ///     Method must be called after a tab with an embedded window is shown. A dialog can still be open (e.g. the run
    ///     command), which would be hidden behind the first tab.
    /// </summary>
    public static void OnTabOpened()
    {
        // The view is already replaced if there were other tabs
        if (_isDialogOpen && !Current.FixAirspace)
            OnDialogOpen();
    }
}