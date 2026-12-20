namespace NETworkManager.Settings;

/// <summary>
///     Position, size and state of the main window, saved in the local settings of the device (see <see cref="LocalSettingsInfo.Window_Placement" />).
///     Values as MahApps.Metro saves them: the position in device pixels (workspace coordinates, i.e. relative to the
///     work area of the monitor), the size in device-independent pixels.
/// </summary>
public record WindowPlacementInfo
{
    /// <summary>
    ///     Show state of the window (Win32 <c>SW_*</c>, e.g. normal or maximized).
    /// </summary>
    public uint ShowCommand { get; set; }

    public double X { get; set; }

    public double Y { get; set; }

    public double Width { get; set; }

    public double Height { get; set; }
}
