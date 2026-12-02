using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class HttpStatusCodeListTests
{
    [Theory]
    [InlineData("200")]
    [InlineData("200-399")]
    [InlineData("200-299;301;401")]
    [InlineData(" 200 - 299 ; 401 ")]
    [InlineData("200;")]
    [InlineData("100-599")]
    public void TryParse_Valid(string input)
    {
        Assert.True(HttpStatusCodeList.TryParse(input, out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ; ")]
    [InlineData("abc")]
    [InlineData("99")]
    [InlineData("600")]
    [InlineData("299-200")]
    [InlineData("200-")]
    [InlineData("200-300-400")]
    [InlineData("+200")]
    [InlineData("200,300")]
    public void TryParse_Invalid(string input)
    {
        Assert.False(HttpStatusCodeList.TryParse(input, out _));
    }

    [Theory]
    [InlineData(200, true)]
    [InlineData(299, true)]
    [InlineData(301, true)]
    [InlineData(302, false)]
    [InlineData(401, true)]
    [InlineData(503, false)]
    public void Contains(int statusCode, bool expected)
    {
        Assert.True(HttpStatusCodeList.TryParse("200-299; 301; 401", out var ranges));

        Assert.Equal(expected, HttpStatusCodeList.Contains(ranges, statusCode));
    }
}
