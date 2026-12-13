using System.Collections.Generic;
using System.Linq;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class DNSLookupResultComparerTests
{
    private static DNSLookupResponseInfo Response(DNSLookupStatus status, string responseCode = "NOERROR",
        string query = "example.com")
    {
        return new DNSLookupResponseInfo { Query = query, QueryType = "A", Status = status, ResponseCode = responseCode };
    }

    private static List<DNSLookupRecordInfo> Rows(DNSLookupResponseInfo response, params (string Result, int Ttl)[] records)
    {
        if (records.Length == 0)
            return [new DNSLookupRecordInfo(null, 0, null, null, null, "1.1.1.1", "", 53)
                { Query = response.Query, Response = response }];

        return records.Select((x, i) => new DNSLookupRecordInfo(response.Query + ".", x.Ttl, "IN", "A", x.Result,
            "1.1.1.1", "", 53) { Query = response.Query, Response = response, RecordIndex = i }).ToList();
    }

    private static DNSLookupComparison Compare(List<DNSLookupRecordInfo> previous, List<DNSLookupRecordInfo> current)
    {
        return DNSLookupResultComparer.Compare(DNSLookupResultComparer.CreateBaseline(previous), current);
    }

    [Fact]
    public void SameRecords_TtlIgnored()
    {
        var comparison = Compare(Rows(Response(DNSLookupStatus.Answered), ("192.0.2.1", 300)),
            Rows(Response(DNSLookupStatus.Answered), ("192.0.2.1", 120)));

        Assert.Empty(comparison.New);
        Assert.Empty(comparison.Gone);
        Assert.Empty(comparison.Changed);
    }

    [Fact]
    public void ChangedRecord_IsNewAndGone()
    {
        var response = Response(DNSLookupStatus.Answered);
        var current = Rows(response, ("192.0.2.2", 300), ("192.0.2.3", 300));

        var comparison = Compare(Rows(Response(DNSLookupStatus.Answered), ("192.0.2.1", 300), ("192.0.2.3", 300)),
            current);

        Assert.Equal("192.0.2.2", Assert.Single(comparison.New).Result);

        var gone = Assert.Single(comparison.Gone);
        Assert.Equal("192.0.2.1", gone.Result);
        Assert.Equal(DNSLookupRecordChange.Gone, gone.Change);
        // Shown in the query of this lookup, after its records
        Assert.Same(response, gone.Response);
        Assert.True(gone.RecordIndex > current.Max(x => x.RecordIndex));
    }

    [Fact]
    public void RecordAppears_AfterNXDOMAIN()
    {
        // E.g. waiting for a new record to be propagated
        var comparison = Compare(Rows(Response(DNSLookupStatus.ResponseError, "NXDOMAIN")),
            Rows(Response(DNSLookupStatus.Answered), ("192.0.2.1", 300)));

        Assert.Single(comparison.New);
        Assert.Empty(comparison.Gone);
        Assert.Empty(comparison.Changed);
    }

    [Fact]
    public void RecordsGone_NowNXDOMAIN()
    {
        var current = Rows(Response(DNSLookupStatus.ResponseError, "NXDOMAIN"));

        var comparison = Compare(Rows(Response(DNSLookupStatus.Answered), ("192.0.2.1", 300)), current);

        Assert.Single(comparison.Gone);
        Assert.Same(current[0], Assert.Single(comparison.Changed));
    }

    [Fact]
    public void Timeout_RecordsAreNotGone()
    {
        var current = Rows(Response(DNSLookupStatus.Timeout, null));

        var comparison = Compare(Rows(Response(DNSLookupStatus.Answered), ("192.0.2.1", 300)), current);

        Assert.Empty(comparison.Gone);
        Assert.Same(current[0], Assert.Single(comparison.Changed));
    }

    [Fact]
    public void AnswersAgainAfterTimeout_NoChange()
    {
        var comparison = Compare(Rows(Response(DNSLookupStatus.Timeout, null)),
            Rows(Response(DNSLookupStatus.Answered), ("192.0.2.1", 300)));

        Assert.Empty(comparison.New);
        Assert.Empty(comparison.Changed);
    }

    [Fact]
    public void SameStatusWithoutRecords_NoChange()
    {
        var comparison = Compare(Rows(Response(DNSLookupStatus.Timeout, null)), Rows(Response(DNSLookupStatus.Timeout, null)));

        Assert.Empty(comparison.Changed);
    }

    [Fact]
    public void OtherQuery_NotCompared()
    {
        var comparison = Compare(Rows(Response(DNSLookupStatus.Answered, query: "example.org"), ("192.0.2.1", 300)),
            Rows(Response(DNSLookupStatus.Answered), ("192.0.2.2", 300)));

        Assert.Empty(comparison.New);
        Assert.Empty(comparison.Gone);
    }

    [Fact]
    public void GoneRows_NotInTheBaseline()
    {
        // The gone record of the last comparison is not gone again
        var gone = Rows(Response(DNSLookupStatus.Answered), ("192.0.2.1", 300));
        gone[0].Change = DNSLookupRecordChange.Gone;
        var previous = Rows(Response(DNSLookupStatus.Answered), ("192.0.2.2", 300)).Concat(gone).ToList();

        var comparison = Compare(previous, Rows(Response(DNSLookupStatus.Answered), ("192.0.2.2", 300)));

        Assert.Empty(comparison.Gone);
    }

    [Fact]
    public void CaseOfNamesIgnored()
    {
        // Some resolvers randomize the case of names (DNS 0x20)
        var previous = Rows(Response(DNSLookupStatus.Answered), ("www.EXAMPLE.com.", 300));
        var current = Rows(Response(DNSLookupStatus.Answered), ("www.example.com.", 300));

        Assert.Empty(Compare(previous, current).New);
    }

    [Fact]
    public void RecordChangedDuringTimeout_IsFound()
    {
        // Lookup 1: record, lookup 2: timeout, lookup 3: another record
        var baseline = DNSLookupResultComparer.CreateBaseline(Rows(Response(DNSLookupStatus.Answered), ("192.0.2.1", 300)));

        var timeout = Rows(Response(DNSLookupStatus.Timeout, null));
        Assert.Single(DNSLookupResultComparer.Compare(baseline, timeout).Changed);
        baseline = DNSLookupResultComparer.CreateBaseline(timeout, baseline);

        var comparison = DNSLookupResultComparer.Compare(baseline,
            Rows(Response(DNSLookupStatus.Answered), ("192.0.2.2", 300)));

        Assert.Equal("192.0.2.2", Assert.Single(comparison.New).Result);
        Assert.Equal("192.0.2.1", Assert.Single(comparison.Gone).Result);
    }

    [Fact]
    public void TimeoutAgain_IsNoChange()
    {
        var baseline = DNSLookupResultComparer.CreateBaseline(Rows(Response(DNSLookupStatus.Answered), ("192.0.2.1", 300)));
        baseline = DNSLookupResultComparer.CreateBaseline(Rows(Response(DNSLookupStatus.Timeout, null)), baseline);

        var comparison = DNSLookupResultComparer.Compare(baseline, Rows(Response(DNSLookupStatus.Timeout, null)));

        Assert.Empty(comparison.New);
        Assert.Empty(comparison.Gone);
        Assert.Empty(comparison.Changed);
    }

    [Fact]
    public void MissingQuery_KeepsItsRows()
    {
        // E.g. the DNS server couldn't be resolved in lookup 2
        var baseline = DNSLookupResultComparer.CreateBaseline(Rows(Response(DNSLookupStatus.Answered), ("192.0.2.1", 300)));
        baseline = DNSLookupResultComparer.CreateBaseline([], baseline);

        var comparison = DNSLookupResultComparer.Compare(baseline,
            Rows(Response(DNSLookupStatus.Answered), ("192.0.2.2", 300)));

        Assert.Single(comparison.New);
        Assert.Single(comparison.Gone);
    }

    [Fact]
    public void GoneRecord_HasTheDNSServerOfThisLookup()
    {
        // Same group as the rows of this lookup, also if the hostname of the DNS server differs (e.g. its PTR timed out)
        var previous = Rows(Response(DNSLookupStatus.Answered), ("192.0.2.1", 300))
            .Select(x => new DNSLookupRecordInfo(x.DomainName, x.TTL, x.RecordClass, x.RecordType, x.Result,
                x.NameServerIPAddress, "one.one.one.one", x.NameServerPort) { Query = x.Query, Response = x.Response })
            .ToList();
        var current = Rows(Response(DNSLookupStatus.Answered), ("192.0.2.2", 300));

        var gone = Assert.Single(Compare(previous, current).Gone);

        Assert.Equal(current[0].NameServerAsString, gone.NameServerAsString);
    }

    [Fact]
    public void DataIsCaseSensitive_NameIsNot()
    {
        // E.g. a TXT token or a key in Base64
        List<DNSLookupRecordInfo> Txt(string text) =>
        [
            .. Rows(Response(DNSLookupStatus.Answered), (text, 300)).Select(x => new DNSLookupRecordInfo(x.DomainName,
                    x.TTL, x.RecordClass, "TXT", x.Result, x.NameServerIPAddress, x.NameServerHostName, x.NameServerPort)
                { Query = x.Query, Response = x.Response })
        ];

        var comparison = Compare(Txt("token=abcDEF"), Txt("token=ABCdef"));

        Assert.Single(comparison.New);
        Assert.Single(comparison.Gone);

        var previous = Rows(Response(DNSLookupStatus.Answered), ("192.0.2.1", 300));
        var current = Rows(Response(DNSLookupStatus.Answered), ("192.0.2.1", 300))
            .Select(x => new DNSLookupRecordInfo(x.DomainName.ToUpperInvariant(), x.TTL, x.RecordClass, x.RecordType,
                x.Result, x.NameServerIPAddress, x.NameServerHostName, x.NameServerPort)
            { Query = x.Query, Response = x.Response })
            .ToList();

        Assert.Empty(Compare(previous, current).New);
    }

    [Fact]
    public void SameHostTwice_IsComparedPerPosition()
    {
        // E.g. "example.com; example.com": each change once per host
        List<DNSLookupRecordInfo> Lookup(string result) =>
        [
            .. Enumerable.Range(0, 2).SelectMany(index => Rows(Response(DNSLookupStatus.Answered), (result, 300))
                .Select(x => new DNSLookupRecordInfo(x.DomainName, x.TTL, x.RecordClass, x.RecordType, x.Result,
                    x.NameServerIPAddress, x.NameServerHostName, x.NameServerPort)
                { Query = x.Query, Response = x.Response, QueryIndex = index }))
        ];

        var comparison = Compare(Lookup("192.0.2.1"), Lookup("192.0.2.2"));

        Assert.Equal(2, comparison.New.Count);
        Assert.Equal([0, 1], comparison.Gone.Select(x => x.QueryIndex).Order());
    }

    [Fact]
    public void DNSServerEnteredAsHostname_IsComparedByIt()
    {
        // E.g. "dns.google" resolves to 8.8.8.8 and then to 8.8.4.4
        List<DNSLookupRecordInfo> Lookup(string ipAddress, string result) =>
        [
            .. Rows(Response(DNSLookupStatus.Answered), (result, 300)).Select(x => new DNSLookupRecordInfo(x.DomainName,
                    x.TTL, x.RecordClass, x.RecordType, x.Result, ipAddress, x.NameServerHostName, x.NameServerPort)
                { Query = x.Query, Response = x.Response, NameServerInput = "dns.google:53" })
        ];

        var comparison = Compare(Lookup("8.8.8.8", "192.0.2.1"), Lookup("8.8.4.4", "192.0.2.2"));

        Assert.Single(comparison.New);
        Assert.Equal("dns.google:53", Assert.Single(comparison.Gone).NameServerInput);
    }
}
