using System.Drawing;
using System.Linq;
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
    public WindowPlacementSetting Placement { get; set; }

    public bool UpgradeSettings
    {
        get => false;
        set { }
    }

    public void Reload()
    {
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

        // The size is saved in device-independent pixels (MahApps.Metro restores it with the DPI of the window)
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(window);

        var bounds = new Rectangle((int)placement.X, (int)placement.Y, (int)(placement.Width * dpi.DpiScaleX),
            (int)(placement.Height * dpi.DpiScaleY));

        // The position is relative to the work area of the monitor (workspace coordinates), e.g. a taskbar on the left
        var screen = Screen.FromRectangle(bounds);
        bounds.Offset(screen.WorkingArea.X - screen.Bounds.X, screen.WorkingArea.Y - screen.Bounds.Y);

        var titleBar = bounds with { Height = (int)(window.TitleBarHeight * dpi.DpiScaleY) };

        return WindowPlacementHelper.IsTitleBarVisible(titleBar, Screen.AllScreens.Select(x => x.WorkingArea));
    }
}
