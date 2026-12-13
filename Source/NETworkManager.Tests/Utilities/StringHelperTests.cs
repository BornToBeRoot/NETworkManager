using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class StringHelperTests
{
    [Theory]
    [InlineData(null, 5, null, 0)]
    [InlineData("", 5, "", 0)]
    [InlineData("a", 5, "a", 0)]
    [InlineData("a\r\nb\r\nc", 3, "a\r\nb\r\nc", 0)]
    [InlineData("a\r\nb\r\nc\r\nd", 2, "a\r\nb", 2)]
    [InlineData("a\nb\nc", 1, "a", 2)]
    // 0 = all lines
    [InlineData("a\nb\nc", 0, "a\nb\nc", 0)]
    public void GetFirstLines(string text, int maxLines, string expected, int expectedHiddenLines)
    {
        Assert.Equal(expected, StringHelper.GetFirstLines(text, maxLines, out var hiddenLines));
        Assert.Equal(expectedHiddenLines, hiddenLines);
    }
}
