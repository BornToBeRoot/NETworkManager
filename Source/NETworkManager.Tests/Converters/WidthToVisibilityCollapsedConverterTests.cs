using NETworkManager.Converters;
using Xunit;

namespace NETworkManager.Tests.Converters;

/// <summary>
///     Tests of <see cref="WidthToVisibilityCollapsedConverter.IsAtLeast" />.
/// </summary>
public class WidthToVisibilityCollapsedConverterTests
{
    [Theory]
    [InlineData(1000.0, "1000", true)]
    [InlineData(1280.5, "1000", true)]
    [InlineData(999.9, "1000", false)]
    [InlineData(1000.0, "999.5", true)]
    [InlineData(1000.0, 1000.0, true)]
    [InlineData(800.0, 1000, false)]
    public void ComparesTheWidthWithTheMinimum(object width, object minWidth, bool expected)
    {
        Assert.Equal(expected, WidthToVisibilityCollapsedConverter.IsAtLeast(width, minWidth));
    }

    [Theory]
    [InlineData(null, "1000")]
    [InlineData(1000.0, null)]
    [InlineData(1000.0, "abc")]
    [InlineData("1000", "1000")]
    public void IsFalseWithoutANumber(object width, object minWidth)
    {
        Assert.False(WidthToVisibilityCollapsedConverter.IsAtLeast(width, minWidth));
    }
}
