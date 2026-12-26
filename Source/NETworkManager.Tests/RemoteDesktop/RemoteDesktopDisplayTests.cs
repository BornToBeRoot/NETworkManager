using NETworkManager.Models.RemoteDesktop;
using Xunit;

namespace NETworkManager.Tests.RemoteDesktop;

/// <summary>
///     Size of a remote desktop session.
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
}
