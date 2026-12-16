using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using MahApps.Metro.Controls;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using Rect = System.Windows.Rect;

namespace NETworkManager;

/// <summary>
///     Stores the position, size and state of the main window in the settings file (<see cref="SettingsInfo.Window_Placement" />)
///     instead of the user.config of .NET, so it is kept with the settings (e.g. portable version). A position whose title
///     bar is not on the screens any more (e.g. a monitor was removed or the resolution changed) is dropped: the window
///     opens centered with the default size.
/// </summary>
/// <param name="window">Window to save the placement of.</param>
public class MainWindowPlacementSettings(MetroWindow window) : IWindowPlacementSettings
{
    /// <summary>
    ///     Settings folder the placement was loaded from. When the location of the settings is changed (or restored),
    ///     the settings are saved before the restart, nothing may be written to the new folder when the window closes.
    /// </summary>
    private string _settingsFolderLocation;

    public WindowPlacementSetting Placement { get; set; }

    public bool UpgradeSettings
    {
        get => false;
        set { }
    }

    public void Reload()
    {
        _settingsFolderLocation = LocalSettingsManager.Current.Settings_FolderLocation;

        var placement = SettingsManager.Current.Window_Placement;

        Placement = placement != null && IsTitleBarVisible(placement)
            ? new WindowPlacementSetting
            {
                showCmd = placement.ShowCommand,
                normalPosition = new Rect(placement.X, placement.Y, placement.Width, placement.Height)
            }
            : null;
    }

    public void Upgrade()
    {
    }

    public void Save()
    {
        if (Placement == null || Placement.normalPosition.IsEmpty)
            return;

        if (!string.Equals(_settingsFolderLocation, LocalSettingsManager.Current.Settings_FolderLocation,
                StringComparison.OrdinalIgnoreCase))
            return;

        // The settings are saved with the other settings when the application is closed
        SettingsManager.Current.Window_Placement = new WindowPlacementInfo
        {
            ShowCommand = Placement.showCmd,
            X = Placement.normalPosition.X,
            Y = Placement.normalPosition.Y,
            Width = Placement.normalPosition.Width,
            Height = Placement.normalPosition.Height
        };
    }

    public void Reset()
    {
        Placement = null;

        SettingsManager.Current.Window_Placement = null;
    }

    /// <summary>
    ///     Checks whether the title bar of the saved window position is on the current screens.
    /// </summary>
    private bool IsTitleBarVisible(WindowPlacementInfo placement)
    {
        if (placement.Width <= 0 || placement.Height <= 0)
            return false;

        // The size is saved in device-independent pixels: scaled with the display scaling of the monitor the window was
        // on. Not with the DPI of the window, it doesn't have its monitor yet (different scaling per monitor).
        var screen = Screen.FromPoint(new System.Drawing.Point((int)placement.X, (int)placement.Y));
        var scale = GetScale(screen);

        var bounds = new Rectangle((int)placement.X, (int)placement.Y, (int)(placement.Width * scale),
            (int)(placement.Height * scale));

        // The position is relative to the work area of the monitor (workspace coordinates), e.g. a taskbar on the left
        bounds.Offset(screen.WorkingArea.X - screen.Bounds.X, screen.WorkingArea.Y - screen.Bounds.Y);

        var titleBar = bounds with { Height = (int)(window.TitleBarHeight * scale) };

        return WindowPlacementHelper.IsTitleBarVisible(titleBar, Screen.AllScreens.Select(x => x.WorkingArea));
    }

    /// <summary>
    ///     Display scaling of a monitor (1.0 = 100 %), the DPI of the window if it can't be read.
    /// </summary>
    private double GetScale(Screen screen)
    {
        var monitor = MonitorFromPoint(new POINT { X = screen.Bounds.X, Y = screen.Bounds.Y }, MonitorDefaultToNearest);

        if (monitor != IntPtr.Zero && GetDpiForMonitor(monitor, MdtEffectiveDpi, out var dpiX, out _) == 0)
            return dpiX / 96.0;

        return System.Windows.Media.VisualTreeHelper.GetDpi(window).DpiScaleX;
    }

    #region Native methods

    private const uint MonitorDefaultToNearest = 2;
    private const int MdtEffectiveDpi = 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    #endregion
}
