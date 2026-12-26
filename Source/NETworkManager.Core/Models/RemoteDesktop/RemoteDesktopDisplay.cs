using System;

namespace NETworkManager.Models.RemoteDesktop;

/// <summary>
///     Size and scaling of a remote desktop session.
/// </summary>
public static class RemoteDesktopDisplay
{
    /// <summary>
    ///     Minimum width and height supported by the RDP client.
    /// </summary>
    public const int MinSize = 200;

    /// <summary>
    ///     Maximum width and height supported by the RDP client.
    /// </summary>
    public const int MaxSize = 8192;

    /// <summary>
    ///     Get the width or height of the session in physical pixels: scaled, even and in the range supported by the RDP
    ///     client.
    /// </summary>
    /// <param name="size">Width or height in device independent pixels.</param>
    /// <param name="scaleFactor">DPI scale factor in percent (e.g. 150).</param>
    /// <returns>Width or height of the session.</returns>
    public static int GetDesktopSize(double size, int scaleFactor)
    {
        var scaledSize = Math.Floor(size * scaleFactor / 100 / 2) * 2;

        return (int)Math.Clamp(scaledSize, MinSize, MaxSize);
    }

    /// <summary>
    ///     Get the DPI scale factor in percent (e.g. 150).
    /// </summary>
    /// <param name="pixelsPerDip">Pixels per device independent pixel (e.g. 1.5).</param>
    /// <returns>DPI scale factor.</returns>
    public static int GetScaleFactor(double pixelsPerDip)
    {
        return (int)Math.Round(pixelsPerDip * 100);
    }

    /// <summary>
    ///     Get the scale factor of the desktop in the session. The RDP client supports 100 to 500.
    ///     Docs:
    ///     https://learn.microsoft.com/en-us/windows/win32/termserv/imsrdpextendedsettings-property --> DesktopScaleFactor
    /// </summary>
    /// <param name="scaleFactor">DPI scale factor in percent (e.g. 150).</param>
    /// <returns>Desktop scale factor.</returns>
    public static uint GetDesktopScaleFactor(int scaleFactor)
    {
        return (uint)Math.Clamp(scaleFactor, 100, 500);
    }

    /// <summary>
    ///     Get the scale factor of the device. The RDP client only supports 100, 140 and 180.
    ///     Docs:
    ///     https://learn.microsoft.com/en-us/windows/win32/termserv/imsrdpextendedsettings-property --> DeviceScaleFactor
    /// </summary>
    /// <param name="scaleFactor">DPI scale factor in percent (e.g. 150).</param>
    /// <returns>Device scale factor.</returns>
    public static uint GetDeviceScaleFactor(int scaleFactor)
    {
        return scaleFactor switch
        {
            >= 200 => 180,
            >= 125 => 140,
            _ => 100
        };
    }
}
