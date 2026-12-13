using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class TimeoutHelperTests
{
    [Theory]
    [InlineData(10000, 1, 60, 10)]
    [InlineData(1500, 1, 60, 2)]
    [InlineData(1499, 1, 60, 1)]
    [InlineData(2500, 1, 60, 3)]
    [InlineData(100, 1, 900, 1)]
    [InlineData(0, 1, 900, 1)]
    [InlineData(60000, 1, 900, 60)]
    [InlineData(900000, 1, 900, 900)]
    [InlineData(120000, 1, 60, 60)]
    public void MillisecondsToSeconds(int milliseconds, int minimum, int maximum, int expected)
    {
        Assert.Equal(expected, TimeoutHelper.MillisecondsToSeconds(milliseconds, minimum, maximum));
    }
}
