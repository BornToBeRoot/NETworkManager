using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class DNSLookupResultFilterTests
{
    private static readonly DNSLookupRecordInfo Record =
        new("www.example.com.", 300, "IN", "CNAME", "example.com.", "1.1.1.1", "one.one.one.one.", 53)
        {
            Query = "www.example.com"
        };

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("WWW.EXAMPLE")]
    [InlineData("cname")]
    [InlineData("example.com.")]
    [InlineData("one.one")]
    [InlineData("1.1.1.1:53")]
    public void Matches(string search)
    {
        Assert.True(DNSLookupResultFilter.Matches(Record, search));
    }

    [Theory]
    [InlineData("AAAA")]
    [InlineData("8.8.8.8")]
    public void DoesNotMatch(string search)
    {
        Assert.False(DNSLookupResultFilter.Matches(Record, search));
    }
}
