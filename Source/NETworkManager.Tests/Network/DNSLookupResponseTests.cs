using System.Net;
using DnsClient;
using DnsClient.Protocol;
using NETworkManager.Controls;
using NETworkManager.Models.Network;
using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Network;

public class DNSLookupResponseTests
{
    private static readonly IPEndPoint Server = new(IPAddress.Parse("1.1.1.1"), 53);

    private static DNSLookupResponseInfo Response(DNSLookupStatus status, string responseCode = "NOERROR",
        long? time = 10)
    {
        return new DNSLookupResponseInfo
        {
            Query = "example.com", QueryType = "A", Status = status, ResponseCode = responseCode, ResponseTime = time
        };
    }

    [Theory]
    [InlineData(DNSLookupStatus.Answered, "NOERROR", StatusLevel.Success)]
    [InlineData(DNSLookupStatus.NoRecords, "NOERROR", StatusLevel.Warning)]
    [InlineData(DNSLookupStatus.ResponseError, "NXDOMAIN", StatusLevel.Warning)]
    [InlineData(DNSLookupStatus.ResponseError, "SERVFAIL", StatusLevel.Error)]
    [InlineData(DNSLookupStatus.ResponseError, "REFUSED", StatusLevel.Error)]
    [InlineData(DNSLookupStatus.Timeout, null, StatusLevel.Error)]
    [InlineData(DNSLookupStatus.Error, null, StatusLevel.Error)]
    public void StatusLevel_OfTheStatus(DNSLookupStatus status, string responseCode, StatusLevel expected)
    {
        Assert.Equal(expected, Response(status, responseCode).StatusLevel);
    }

    [Fact]
    public void GetRows_RecordsInTheOrderOfTheAnswer()
    {
        var response = Response(DNSLookupStatus.Answered);
        DnsResourceRecord[] answers =
        [
            new CNameRecord(new ResourceRecordInfo("www.example.com.", ResourceRecordType.CNAME, QueryClass.IN, 300, 0),
                DnsString.Parse("example.com.")),
            new ARecord(new ResourceRecordInfo("example.com.", ResourceRecordType.A, QueryClass.IN, 60, 0),
                IPAddress.Parse("192.0.2.1"))
        ];

        var rows = DNSLookup.GetRows(response, answers, Server, "one.one.one.one.", 1, 2);

        Assert.Equal(2, rows.Count);
        Assert.All(rows, row =>
        {
            Assert.True(row.IsRecord);
            Assert.Same(response, row.Response);
            Assert.Equal("example.com", row.Query);
            Assert.Equal(1, row.ServerIndex);
            Assert.Equal(2, row.QueryIndex);
            Assert.Equal("one.one.one.one # 1.1.1.1:53", row.NameServerAsString);
        });
        Assert.Equal(["CNAME", "A"], rows.ConvertAll(row => row.RecordType));
        Assert.Equal([0, 1], rows.ConvertAll(row => row.RecordIndex));
    }

    [Fact]
    public void GetRows_OneRowWithoutRecords()
    {
        // E.g. NXDOMAIN or a timeout: the query is still shown (in the group of its DNS server)
        var response = Response(DNSLookupStatus.Timeout, null, null);

        var row = Assert.Single(DNSLookup.GetRows(response, [], Server, "", 0, 3));

        Assert.False(row.IsRecord);
        Assert.Same(response, row.Response);
        Assert.Equal("example.com", row.Query);
        Assert.Equal(3, row.QueryIndex);
        Assert.Equal("1.1.1.1:53", row.NameServerAsString);
    }

    [Fact]
    public void ServerSummary_CountsResponsesAndTimes()
    {
        var summary = new DNSLookupServerSummary();

        summary.Add(Response(DNSLookupStatus.Answered, time: 10));
        summary.Add(Response(DNSLookupStatus.ResponseError, "NXDOMAIN", 30));
        summary.Add(Response(DNSLookupStatus.NoRecords, time: 20));
        // Not answered: counted as query, no time
        summary.Add(Response(DNSLookupStatus.Timeout, null, null));
        summary.Add(Response(DNSLookupStatus.Error, null, null));

        Assert.Equal(5, summary.Queries);
        Assert.Equal(3, summary.Responses);
        Assert.Equal(20, summary.AverageResponseTime);
        Assert.Equal(30, summary.MaximumResponseTime);
    }

    [Fact]
    public void ServerSummary_WithoutResponses()
    {
        var summary = new DNSLookupServerSummary();

        summary.Add(Response(DNSLookupStatus.Timeout, null, null));

        Assert.Equal(1, summary.Queries);
        Assert.Equal(0, summary.Responses);
        Assert.Null(summary.AverageResponseTime);
        Assert.Null(summary.MaximumResponseTime);
    }
}
