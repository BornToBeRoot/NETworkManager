using System;

namespace NETworkManager.Models.RemoteDesktop;

/// <summary>
///     Size of a remote desktop session.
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
}
