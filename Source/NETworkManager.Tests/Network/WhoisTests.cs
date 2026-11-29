using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class WhoisTests
{
    [Theory]
    [InlineData("borntoberoot.net", "borntoberoot.net")]
    [InlineData("www.borntoberoot.net", "borntoberoot.net")]
    [InlineData("a.b.borntoberoot.net", "borntoberoot.net")]
    [InlineData("www.bbc.co.uk", "bbc.co.uk")]
    [InlineData(" WWW.BornToBeRoot.net. ", "borntoberoot.net")]
    // A public suffix itself is queried as it is.
    [InlineData("co.uk", "co.uk")]
    public void GetQueryDomain(string domain, string expected)
    {
        Assert.Equal(expected, Whois.GetQueryDomain(domain));
    }
}
