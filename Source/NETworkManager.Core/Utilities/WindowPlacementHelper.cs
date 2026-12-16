using System.Collections.Generic;
using System.Drawing;

namespace NETworkManager.Utilities;

public static class WindowPlacementHelper
{
    /// <summary>
    ///     Part of the title bar that has to be on a screen to restore a saved window position.
    /// </summary>
    private const double MinVisibleTitleBar = 0.75;

    /// <summary>
    ///     Checks whether the title bar of a window is on the screens (at least three quarters of it), e.g. after a
    ///     monitor was removed or the resolution was changed. Otherwise the window could not be moved with the mouse.
    /// </summary>
    /// <param name="titleBar">Title bar of the window in screen coordinates (device pixels).</param>
    /// <param name="workAreas">Work areas of all monitors in screen coordinates (device pixels), they don't overlap.</param>
    /// <returns><see langword="true" /> if enough of the title bar is on the screens.</returns>
    public static bool IsTitleBarVisible(Rectangle titleBar, IEnumerable<Rectangle> workAreas)
    {
        if (titleBar.Width <= 0 || titleBar.Height <= 0)
            return false;

        long visible = 0;

        foreach (var workArea in workAreas)
        {
            var intersection = Rectangle.Intersect(titleBar, workArea);

            if (!intersection.IsEmpty)
                visible += (long)intersection.Width * intersection.Height;
        }

        return visible >= MinVisibleTitleBar * titleBar.Width * titleBar.Height;
    }
}
