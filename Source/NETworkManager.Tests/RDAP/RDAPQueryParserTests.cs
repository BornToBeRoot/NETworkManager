using NETworkManager.Models.RDAP;
using Xunit;

namespace NETworkManager.Tests.RDAP;

public class RDAPQueryParserTests
{
    private static RDAPQuery Parse(string input, RDAPQueryType type = RDAPQueryType.Auto)
    {
        RDAPQueryParser.TryParse(type, input, out var query);

        return query;
    }

    [Theory]
    [InlineData("8.8.8.8", RDAPQueryType.IPAddress, "ip/8.8.8.8")]
    [InlineData("192.0.2.77/24", RDAPQueryType.IPAddress, "ip/192.0.2.0/24")]
    [InlineData("fe80::1%eth0", RDAPQueryType.IPAddress, "ip/fe80::1")]
    [InlineData("AS15169", RDAPQueryType.ASN, "autnum/15169")]
    [InlineData("1.10", RDAPQueryType.ASN, "autnum/65546")]
    [InlineData(".de", RDAPQueryType.TLD, "domain/de")]
    [InlineData("ORG-RIEN1-RIPE", RDAPQueryType.Entity, "entity/ORG-RIEN1-RIPE")]
    [InlineData("Bücher.example", RDAPQueryType.Domain, "domain/xn--bcher-kva.example")]
    public void TryParse_DetectsTheType(string input, RDAPQueryType type, string path)
    {
        var query = Parse(input);

        Assert.Equal(type, query.Type);
        Assert.Equal(path, query.PathSegment);
    }

    [Theory]
    [InlineData("010.0.0.1")]
    [InlineData("8.8.8.08")]
    [InlineData("256.0.0.1")]
    [InlineData("1.2.3")]
    public void TryParse_RejectsInvalidIPv4Addresses(string input)
    {
        Assert.Null(Parse(input, RDAPQueryType.IPAddress));
        Assert.Null(Parse(input));
    }

    [Theory]
    [InlineData("::ffff:192.0.2.1", "192.0.2.1")]
    [InlineData("::ffff:192.0.2.1/120", "192.0.2.0/24")]
    [InlineData("::ffff:192.0.2.1/128", "192.0.2.1/32")]
    [InlineData("::ffff:192.0.2.1/24", null)]
    [InlineData("::ffff:192.0.2.1/129", null)]
    public void TryParse_ConvertsIPv4MappedNetworks(string input, string expected)
    {
        Assert.Equal(expected, Parse(input, RDAPQueryType.IPAddress)?.Value);
    }

    [Theory]
    [InlineData("example\u3002com")]
    [InlineData("example\uFF0Ecom")]
    [InlineData("example\uFF61com")]
    public void TryParse_AcceptsIDNSeparators(string input)
    {
        Assert.Equal(RDAPQueryType.Domain, RDAPQueryParser.DetectType(input));
        Assert.Equal("example.com", Parse(input).Value);
        Assert.Equal("example.com", Parse(input, RDAPQueryType.Domain).Value);
    }

    [Theory]
    [InlineData("_dmarc.Example.com", "_dmarc.example.com", "example.com")]
    [InlineData("my_host.bücher.co.uk", "my_host.xn--bcher-kva.co.uk", "xn--bcher-kva.co.uk")]
    [InlineData("my_domain.com", null, null)]
    [InlineData("_tcp", null, null)]
    [InlineData("my_host..com", null, null)]
    [InlineData("my_host.exa mple.com", null, null)]
    public void TryParse_AcceptsUnderscoresBelowTheRegisteredDomain(string input, string expected, string registered)
    {
        var query = Parse(input, RDAPQueryType.Domain);

        Assert.Equal(expected, query?.Value);
        Assert.Equal(registered, query == null ? null : RDAPQueryParser.GetRegisteredDomain(query)?.Value);
    }

    [Theory]
    [InlineData("www.bbc.co.uk", "bbc.co.uk")]
    [InlineData("example.com", null)]
    [InlineData("john.smith.name", null)]
    [InlineData("www.john.smith.name", "john.smith.name")]
    [InlineData("_dmarc.john.smith.name", "john.smith.name")]
    [InlineData("2.0.192.in-addr.arpa", null)]
    [InlineData("8.b.d.0.1.0.0.2.ip6.arpa", null)]
    public void GetRegisteredDomain_ShortensOnlySubdomains(string input, string expected)
    {
        Assert.Equal(expected, RDAPQueryParser.GetRegisteredDomain(Parse(input))?.Value);
    }

    [Theory]
    [InlineData("2.0.192.in-addr.arpa", "192.0.2.0/24")]
    [InlineData("192.in-addr.arpa", "192.0.0.0/8")]
    [InlineData("0-127.2.0.192.in-addr.arpa", "192.0.2.0/24")]
    [InlineData("8.b.d.0.1.0.0.2.ip6.arpa", "2001:db8::/32")]
    [InlineData("b.d.0.1.0.0.2.ip6.arpa", "2001:db0::/28")]
    [InlineData("in-addr.arpa", null)]
    [InlineData("example.com", null)]
    public void TryParseReverseZone_GetsTheNetwork(string domain, string expected)
    {
        var isZone = RDAPQueryParser.TryParseReverseZone(domain, out var address, out var prefixLength);

        Assert.Equal(expected, isZone ? $"{address}/{prefixLength}" : null);
    }
}
