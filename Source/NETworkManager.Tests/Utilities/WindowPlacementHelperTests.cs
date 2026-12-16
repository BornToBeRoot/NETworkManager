using System.Drawing;
using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class WindowPlacementHelperTests
{
    // Two monitors side by side (1920 x 1080, taskbar at the bottom)
    private static readonly Rectangle[] WorkAreas =
    [
        new(0, 0, 1920, 1040),
        new(1920, 0, 1920, 1040)
    ];

    [Theory]
    // Inside one monitor
    [InlineData(100, 100, 1024, 30, true)]
    // Across both monitors
    [InlineData(1400, 100, 1024, 30, true)]
    // A small part outside the screens (right edge)
    [InlineData(3000, 100, 1024, 30, true)]
    // Mostly outside the screens (on a removed monitor on the right)
    [InlineData(3500, 100, 1024, 30, false)]
    // Completely outside the screens
    [InlineData(4000, 100, 1024, 30, false)]
    // Above the screens (title bar not reachable)
    [InlineData(100, -100, 1024, 30, false)]
    // Half the title bar above the screens
    [InlineData(100, -15, 1024, 30, false)]
    // Below the work area (behind the taskbar)
    [InlineData(100, 1040, 1024, 30, false)]
    // Empty title bar
    [InlineData(100, 100, 0, 30, false)]
    public void IsTitleBarVisible(int x, int y, int width, int height, bool expected)
    {
        Assert.Equal(expected, WindowPlacementHelper.IsTitleBarVisible(new Rectangle(x, y, width, height), WorkAreas));
    }

    [Fact]
    public void IsTitleBarVisible_NoScreens()
    {
        Assert.False(WindowPlacementHelper.IsTitleBarVisible(new Rectangle(100, 100, 1024, 30), []));
    }
}
