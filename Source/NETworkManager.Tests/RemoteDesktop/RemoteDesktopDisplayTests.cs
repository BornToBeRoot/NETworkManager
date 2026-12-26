using NETworkManager.Models.RemoteDesktop;
using Xunit;

namespace NETworkManager.Tests.RemoteDesktop;

/// <summary>
///     Size and scaling of a remote desktop session.
/// </summary>
public class RemoteDesktopDisplayTests
{
    [Theory]
    [InlineData(1920, 100, 1920)]
    [InlineData(1920, 150, 2880)]
    // Even
    [InlineData(1081.5, 100, 1080)]
    [InlineData(1001, 125, 1250)]
    // Range of the RDP client, after scaling
    [InlineData(0, 100, 200)]
    [InlineData(150, 100, 200)]
    [InlineData(150, 200, 300)]
    [InlineData(5760, 150, 8192)]
    [InlineData(100000, 100, 8192)]
    public void GetDesktopSize(double size, int scaleFactor, int expected)
    {
        Assert.Equal(expected, RemoteDesktopDisplay.GetDesktopSize(size, scaleFactor));
    }

    [Theory]
    [InlineData(1, 100)]
    [InlineData(1.25, 125)]
    // 1.1 * 100 = 110.00000000000001, 1.15 * 100 = 114.99999999999999
    [InlineData(1.1, 110)]
    [InlineData(1.15, 115)]
    public void GetScaleFactor(double pixelsPerDip, int expected)
    {
        Assert.Equal(expected, RemoteDesktopDisplay.GetScaleFactor(pixelsPerDip));
    }

    [Theory]
    [InlineData(96, 100, 100)]
    [InlineData(100, 100, 100)]
    [InlineData(125, 125, 140)]
    [InlineData(150, 150, 140)]
    [InlineData(175, 175, 140)]
    [InlineData(200, 200, 180)]
    [InlineData(225, 225, 180)]
    [InlineData(300, 300, 180)]
    [InlineData(600, 500, 180)]
    public void GetDesktopAndDeviceScaleFactor(int scaleFactor, uint expectedDesktop, uint expectedDevice)
    {
        Assert.Equal(expectedDesktop, RemoteDesktopDisplay.GetDesktopScaleFactor(scaleFactor));
        Assert.Equal(expectedDevice, RemoteDesktopDisplay.GetDeviceScaleFactor(scaleFactor));
    }

    [Theory]
    [InlineData(true, 1111, 999, 1111, 999)]
    [InlineData(true, 200, 8192, 200, 8192)]
    [InlineData(false, 1111, 999, 1280, 768)]
    [InlineData(true, 0, 0, 1280, 768)] // no custom size entered yet
    [InlineData(true, 1920, 0, 1280, 768)]
    [InlineData(true, 199, 999, 1280, 768)]
    [InlineData(true, 1111, 8193, 1280, 768)]
    public void GetScreenSize(bool useCustomSize, int customWidth, int customHeight, int expectedWidth,
        int expectedHeight)
    {
        Assert.Equal((expectedWidth, expectedHeight),
            RemoteDesktopDisplay.GetScreenSize(useCustomSize, customWidth, customHeight, 1280, 768));
    }
}
