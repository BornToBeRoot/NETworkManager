using System.Net;
using DnsClient;
using DnsClient.Protocol;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class DNSLookupTests
{
    private static ResourceRecordInfo Info(ResourceRecordType type, string name = "example.com.")
    {
        return new ResourceRecordInfo(name, type, QueryClass.IN, 300, 0);
    }

    [Theory]
    [InlineData("server-01", new[] { "server-01" })]
    [InlineData(" server-01 ; 10.0.0.1 ", new[] { "server-01", "10.0.0.1" })]
    // Empty entries would be queried as the root zone "."
    [InlineData("server-01;", new[] { "server-01" })]
    [InlineData("server-01;; ;10.0.0.1", new[] { "server-01", "10.0.0.1" })]
    [InlineData("", new string[0])]
    [InlineData(null, new string[0])]
    public void GetHosts(string input, string[] expected)
    {
        Assert.Equal(expected, DNSLookup.GetHosts(input));
    }

    [Theory]
    [InlineData("10.0.0.1", QueryType.A, QueryType.PTR)]
    [InlineData("10.0.0.1; 2001:db8::1", QueryType.MX, QueryType.PTR)]
    [InlineData("server-01.borntoberoot.net", QueryType.MX, QueryType.MX)]
    // PTR needs IP addresses: a hostname gets A (e.g. PTR was the last used type)
    [InlineData("server-01.borntoberoot.net", QueryType.PTR, QueryType.A)]
    [InlineData("10.0.0.1; server-01.borntoberoot.net", QueryType.PTR, QueryType.A)]
    [InlineData("10.0.0.1; server-01.borntoberoot.net", QueryType.AAAA, QueryType.AAAA)]
    public void GetAutomaticQueryType(string hosts, QueryType queryType, QueryType expected)
    {
        Assert.Equal(expected, DNSLookup.GetAutomaticQueryType(hosts, queryType));
    }

    [Theory]
    [InlineData(DnsHeaderResponseCode.NotExistentDomain, "NXDOMAIN")]
    [InlineData(DnsHeaderResponseCode.ServerFailure, "SERVFAIL")]
    [InlineData(DnsHeaderResponseCode.Refused, "REFUSED")]
    [InlineData(DnsHeaderResponseCode.NotImplemented, "NOTIMP")]
    [InlineData((DnsHeaderResponseCode)12, "RCODE 12")]
    public void GetResponseCodeName(DnsHeaderResponseCode responseCode, string expected)
    {
        Assert.Equal(expected, DNSLookup.GetResponseCodeName(responseCode));
    }

    [Fact]
    public void GetResult_A()
    {
        Assert.Equal("192.0.2.1", DNSLookup.GetResult(new ARecord(Info(ResourceRecordType.A), IPAddress.Parse("192.0.2.1"))));
    }

    [Fact]
    public void GetResult_AAAA()
    {
        Assert.Equal("2001:db8::1",
            DNSLookup.GetResult(new AaaaRecord(Info(ResourceRecordType.AAAA), IPAddress.Parse("2001:db8::1"))));
    }

    [Fact]
    public void GetResult_CNAME()
    {
        Assert.Equal("target.example.com.",
            DNSLookup.GetResult(new CNameRecord(Info(ResourceRecordType.CNAME), DnsString.Parse("target.example.com"))));
    }

    [Fact]
    public void GetResult_MX()
    {
        Assert.Equal("10 mail.example.com.",
            DNSLookup.GetResult(new MxRecord(Info(ResourceRecordType.MX), 10, DnsString.Parse("mail.example.com"))));
    }

    [Fact]
    public void GetResult_SOA()
    {
        Assert.Equal("ns1.example.com. hostmaster.example.com. 1 2 3 4 5",
            DNSLookup.GetResult(new SoaRecord(Info(ResourceRecordType.SOA),
                DnsString.Parse("ns1.example.com"), DnsString.Parse("hostmaster.example.com"), 1, 2, 3, 4, 5)));
    }

    [Fact]
    public void GetResult_SRV()
    {
        Assert.Equal("10 5 5060 sip.example.com.",
            DNSLookup.GetResult(new SrvRecord(Info(ResourceRecordType.SRV), 10, 5, 5060, DnsString.Parse("sip.example.com"))));
    }

    [Fact]
    public void GetResult_TXT()
    {
        // A long value is split into strings of up to 255 characters (e.g. a DKIM key): joined without a separator
        Assert.Equal("v=DKIM1; k=rsa; p=MIIBIjAN",
            DNSLookup.GetResult(new TxtRecord(Info(ResourceRecordType.TXT), ["v=DKIM1; k=rsa; p=MIIB", "IjAN"],
                ["v=DKIM1; k=rsa; p=MIIB", "IjAN"])));
    }

    // RFC 8482: a DNS server may answer ANY with a single HINFO record - it must be shown, not dropped
    [Fact]
    public void GetResult_HINFO_IsNotDropped()
    {
        Assert.Equal("\"RFC8482\" \"\"", DNSLookup.GetResult(new HInfoRecord(Info(ResourceRecordType.HINFO), "RFC8482", "")));
    }

    // A type DnsClient doesn't parse (e.g. HTTPS = 65) is shown with its data
    [Fact]
    public void GetResult_UnknownType_IsNotDropped()
    {
        Assert.Equal("AAEAAAEAAwJoMw==",
            DNSLookup.GetResult(new UnknownRecord(Info((ResourceRecordType)65), [0, 1, 0, 0, 1, 0, 3, 2, 104, 51])));
    }

    [Theory]
    // Profile type wins (also for IP addresses)
    [InlineData("server-01", true, QueryType.MX, true, QueryType.TXT, QueryType.MX)]
    [InlineData("10.0.0.1", true, QueryType.A, false, QueryType.A, QueryType.A)]
    // IP addresses: PTR, also with a group type
    [InlineData("10.0.0.1", false, QueryType.A, true, QueryType.AAAA, QueryType.PTR)]
    [InlineData("10.0.0.1; ::1", false, QueryType.A, false, QueryType.A, QueryType.PTR)]
    // Hostnames: group type, otherwise A
    [InlineData("server-01", false, QueryType.A, true, QueryType.AAAA, QueryType.AAAA)]
    [InlineData("server-01; 10.0.0.1", false, QueryType.A, true, QueryType.MX, QueryType.MX)]
    [InlineData("server-01", false, QueryType.MX, false, QueryType.AAAA, QueryType.A)]
    // A group type PTR (not offered, e.g. edited file) is not used for hostnames
    [InlineData("server-01", false, QueryType.A, true, QueryType.PTR, QueryType.A)]
    public void GetProfileQueryType(string hosts, bool profileOverride, QueryType profileQueryType, bool groupOverride,
        QueryType groupQueryType, QueryType expected)
    {
        Assert.Equal(expected, DNSLookup.GetProfileQueryType(hosts, profileOverride, profileQueryType, groupOverride,
            groupQueryType));
    }

    [Theory]
    [InlineData("A", "192.0.2.1", "192.0.2.1")]
    [InlineData("AAAA", "2001:db8::1", "2001:db8::1")]
    [InlineData("CNAME", "example.com.", "example.com")]
    [InlineData("NS", "ns1.example.com.", "ns1.example.com")]
    [InlineData("PTR", "server-01.example.com.", "server-01.example.com")]
    [InlineData("MX", "10 mail.example.com.", "mail.example.com")]
    [InlineData("SRV", "0 5 5060 sip.example.com.", "sip.example.com")]
    // Single-label name: keeps the dot, otherwise the DNS suffix would be appended
    [InlineData("CNAME", "gateway.", "gateway.")]
    // Null MX / SRV target "." (RFC 7505 / 2782): no host
    [InlineData("MX", "0 .", null)]
    [InlineData("SRV", "0 0 0 .", null)]
    [InlineData("TXT", "v=spf1 -all", null)]
    [InlineData("SOA", "ns1.example.com. hostmaster.example.com. 1 2 3 4 5", null)]
    [InlineData("A", "", null)]
    public void GetRecordTarget(string recordType, string result, string expected)
    {
        Assert.Equal(expected, DNSLookup.GetRecordTarget(recordType, result));
    }

    [Fact]
    public void GetResult_SSHFP()
    {
        var record = new SshfpRecord(new ResourceRecordInfo("example.com.", ResourceRecordType.SSHFP, QueryClass.IN, 300, 0),
            SshfpAlgorithm.Ed25519, SshfpFingerprintType.SHA256, "ABCD");

        Assert.Equal("4 2 ABCD", DNSLookup.GetResult(record));
    }

    [Fact]
    public void GetResult_DS()
    {
        var record = new DsRecord(new ResourceRecordInfo("example.com.", ResourceRecordType.DS, QueryClass.IN, 300, 0),
            2371, 13, 2, [0xAB, 0xCD]);

        Assert.StartsWith("2371 ", DNSLookup.GetResult(record));
        Assert.EndsWith(" 2 ABCD", DNSLookup.GetResult(record));
    }

    [Fact]
    public void QueryTypes_ContainSecurityAndServiceTypes()
    {
        Assert.Contains(QueryType.DS, DNSLookup.QueryTypes);
        Assert.Contains(QueryType.NAPTR, DNSLookup.QueryTypes);
        Assert.Contains(QueryType.SSHFP, DNSLookup.QueryTypes);
        Assert.Contains(QueryType.TLSA, DNSLookup.QueryTypes);
    }
}
