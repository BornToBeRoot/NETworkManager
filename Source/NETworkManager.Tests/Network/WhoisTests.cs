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
    // .name domains are also registered at the third level, reverse zones at any level.
    [InlineData("john.smith.name", "john.smith.name")]
    [InlineData("mail.john.smith.name", "john.smith.name")]
    [InlineData("www.example.name", "www.example.name")]
    [InlineData("example.name", "example.name")]
    [InlineData("2.0.192.in-addr.arpa", "2.0.192.in-addr.arpa")]
    // An IP address is not a domain.
    [InlineData("10.0.0.1", "10.0.0.1")]
    [InlineData("2001:db8::1", "2001:db8::1")]
    // Short numeric forms are not treated as IP addresses (IPAddress.TryParse accepts them).
    [InlineData("1.2", "1.2")]
    [InlineData("www.1.2", "1.2")]
    public void GetQueryDomain(string domain, string expected)
    {
        Assert.Equal(expected, Whois.GetQueryDomain(domain));
    }

    [Theory]
    [InlineData("mail.example.name", "No match for domain \"MAIL.EXAMPLE.NAME\".\r\n", "example.name")]
    [InlineData("john.smith.name", "Domain Name: JOHN.SMITH.NAME\r\nRegistrar: x\r\n", null)]
    [InlineData("john.smith.name", "x\r\n   Domain Name: john.smith.name\r\n", null)]
    [InlineData("example.name", "No match", null)]
    [InlineData("example.net", "No match", null)]
    [InlineData("a.example.net", "No match", null)]
    public void GetFallbackDomain(string domain, string response, string expected)
    {
        Assert.Equal(expected, Whois.GetFallbackDomain(domain, response));
    }
}
