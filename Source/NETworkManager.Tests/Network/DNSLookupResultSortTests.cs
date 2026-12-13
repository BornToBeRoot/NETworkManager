using System.Collections.Generic;
using System.Linq;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class DNSLookupResultSortTests
{
    private static DNSLookupRecordInfo Record(int server, int query, int record, string result, int ttl = 300) =>
        new($"q{query}.example.com.", ttl, "IN", "A", result, $"10.0.0.{server}", null, 53)
        {
            Query = $"q{query}.example.com",
            ServerIndex = server,
            QueryIndex = query,
            RecordIndex = record
        };

    // Added in the order the parallel queries finish
    private static readonly List<DNSLookupRecordInfo> Records =
    [
        Record(1, 0, 1, "192.0.2.2", 60),
        Record(0, 1, 0, "192.0.2.9"),
        Record(1, 0, 0, "192.0.2.3", 600),
        Record(0, 0, 1, "192.0.2.1", 60),
        Record(0, 0, 0, "192.0.2.5", 600)
    ];

    private static string Order(IEnumerable<DNSLookupRecordInfo> records) =>
        string.Join(" ", records.Select(x => $"{x.ServerIndex}{x.QueryIndex}{x.RecordIndex}"));

    [Fact]
    public void DefaultOrderIsInputAndAnswerOrder()
    {
        Assert.Equal("000 001 010 100 101", Order(Records.Order(DNSLookupResultSort.Create())));
    }

    [Fact]
    public void ColumnSortsOnlyTheRecordsOfAQuery()
    {
        Assert.Equal("001 000 010 101 100",
            Order(Records.Order(DNSLookupResultSort.Create(nameof(DNSLookupRecordInfo.TTL)))));
    }

    [Fact]
    public void DescendingKeepsServersAndQueriesInInputOrder()
    {
        Assert.Equal("000 001 010 100 101",
            Order(Records.Order(DNSLookupResultSort.Create(nameof(DNSLookupRecordInfo.Result), true))));
    }

    [Fact]
    public void ChangesFirst()
    {
        List<DNSLookupRecordInfo> records =
        [
            Record(0, 0, 0, "192.0.2.1"),
            Record(0, 0, 1, "192.0.2.2"),
            Record(0, 0, 2, "192.0.2.3")
        ];

        records[1].Change = DNSLookupRecordChange.Gone;
        records[2].Change = DNSLookupRecordChange.New;

        Assert.Equal("002 001 000",
            Order(records.Order(DNSLookupResultSort.Create(nameof(DNSLookupRecordInfo.Change)))));
    }

    [Fact]
    public void UnknownColumnCantBeSorted()
    {
        Assert.Null(DNSLookupResultSort.Create("NameServerAsString"));
    }
}
