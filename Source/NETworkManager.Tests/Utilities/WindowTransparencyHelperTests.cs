using NETworkManager.Utilities.WPF;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class WindowTransparencyHelperTests
{
    [Theory]
    [InlineData(0, 255)]
    [InlineData(5, 242)]
    [InlineData(15, 217)]
    [InlineData(30, 179)]
    [InlineData(100, 0)]
    public void ConvertsTransparencyToAlpha(int transparency, byte expectedAlpha)
    {
        Assert.Equal(expectedAlpha, WindowTransparencyHelper.GetAlpha(transparency));
    }

    [Theory]
    [InlineData(-10, 255)]
    [InlineData(150, 0)]
    public void ClampsTransparency(int transparency, byte expectedAlpha)
    {
        Assert.Equal(expectedAlpha, WindowTransparencyHelper.GetAlpha(transparency));
    }
}
