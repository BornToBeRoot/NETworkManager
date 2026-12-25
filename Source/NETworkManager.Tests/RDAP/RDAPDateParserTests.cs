using System;
using System.Globalization;
using NETworkManager.Models.RDAP;
using Xunit;

namespace NETworkManager.Tests.RDAP;

public class RDAPDateParserTests
{
    [Theory]
    [InlineData("2027-08-13T10:20:30Z", "2027-08-13T10:20:30Z")]
    [InlineData("2027-08-13T10:20:30.123+02:00", "2027-08-13T08:20:30.123Z")]
    [InlineData("2027-08-13T10:20:30", "2027-08-13T10:20:30Z")]
    public void TryParse_AcceptsTheFormatsOfTheServers(string value, string expected)
    {
        Assert.True(RDAPDateParser.TryParse(value, out var date));
        Assert.Equal(DateTimeOffset.Parse(expected, CultureInfo.InvariantCulture), date);
    }

    [Fact]
    public void ToLocalString_KeepsDatesWithoutATime()
    {
        Assert.Equal(new DateOnly(2027, 8, 13).ToString(CultureInfo.CurrentCulture), RDAPDateParser.ToLocalString("2027-08-13"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("unknown")]
    public void ToLocalString_ReturnsOtherValuesUnchanged(string value)
    {
        Assert.Equal(value, RDAPDateParser.ToLocalString(value));
    }
}
