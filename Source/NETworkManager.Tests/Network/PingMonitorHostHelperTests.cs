using System;
using System.Linq;
using System.Net;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class PingMonitorHostHelperTests
{
    private static readonly IPAddress A = IPAddress.Parse("10.0.0.1");
    private static readonly IPAddress B = IPAddress.Parse("10.0.0.2");
    private static readonly IPAddress V6 = IPAddress.Parse("2001:db8::1");

    [Fact]
    public void NothingMonitoredAddsAll()
    {
        var (hostsToAdd, alreadyMonitored) = PingMonitorHostHelper.SplitAlreadyMonitored([(A, null), (B, "b")], []);

        Assert.Equal([A, B], hostsToAdd.Select(x => x.ipAddress));
        Assert.Empty(alreadyMonitored);
    }

    [Fact]
    public void MonitoredIPAddressIsSkipped()
    {
        var (hostsToAdd, alreadyMonitored) =
            PingMonitorHostHelper.SplitAlreadyMonitored([(A, "server"), (B, null)], [IPAddress.Parse("10.0.0.1")]);

        Assert.Equal([B], hostsToAdd.Select(x => x.ipAddress));
        Assert.Equal([(A, "server")], alreadyMonitored);
    }

    [Fact]
    public void IPv6IsComparedByValue()
    {
        var (hostsToAdd, alreadyMonitored) =
            PingMonitorHostHelper.SplitAlreadyMonitored([(V6, null)], [IPAddress.Parse("2001:0db8:0:0::1")]);

        Assert.Empty(hostsToAdd);
        Assert.Single(alreadyMonitored);
    }

    [Fact]
    public void PortIsPartOfTheKey()
    {
        // TCP 443 is monitored, TCP 22 for the same IP address is added
        var (hostsToAdd, alreadyMonitored) =
            PingMonitorHostHelper.SplitAlreadyMonitored([(A, "server")], [22, 443], [(IPAddress.Parse("10.0.0.1"), 443)]);

        Assert.Equal([((A, "server"), 22)], hostsToAdd);
        Assert.Equal([((A, "server"), 443)], alreadyMonitored);
    }

    [Fact]
    public void EveryHostWithEveryPortInTheOrderOfTheInput()
    {
        var (hostsToAdd, _) = PingMonitorHostHelper.SplitAlreadyMonitored([(A, null), (B, null)], [80, 443], []);

        Assert.Equal([(A, 80), (A, 443), (B, 80), (B, 443)], hostsToAdd.Select(x => (x.host.ipAddress, x.port)));
    }

    [Fact]
    public void EntriesOfTheInputForTheSameIPAddressAreKept()
    {
        var (hostsToAdd, _) = PingMonitorHostHelper.SplitAlreadyMonitored([(A, "a"), (A, "alias")], [B]);

        Assert.Equal(2, hostsToAdd.Count);
    }

    [Fact]
    public void Urls_MonitoredUrlIsSkippedAndInputDuplicatesAreAddedOnce()
    {
        var (urlsToAdd, alreadyMonitored) = PingMonitorHostHelper.SplitAlreadyMonitored(
            [new Uri("https://example.com/"), new Uri("https://example.com/api"), new Uri("HTTPS://EXAMPLE.com/api")],
            [new Uri("https://example.com")]);

        Assert.Equal([new Uri("https://example.com/api")], urlsToAdd);
        Assert.Equal([new Uri("https://example.com/")], alreadyMonitored);
    }

    [Fact]
    public void Urls_TrailingSlashOfAPathIsAnotherUrl()
    {
        // "/health" and "/health/" can be different resources
        var (urlsToAdd, alreadyMonitored) = PingMonitorHostHelper.SplitAlreadyMonitored(
            [new Uri("https://example.com/health/")], [new Uri("https://example.com/health")]);

        Assert.Equal([new Uri("https://example.com/health/")], urlsToAdd);
        Assert.Empty(alreadyMonitored);
    }

    [Fact]
    public void Urls_SameHostOtherPathOrPortIsAdded()
    {
        var (urlsToAdd, alreadyMonitored) = PingMonitorHostHelper.SplitAlreadyMonitored(
            [new Uri("https://example.com:8006/"), new Uri("http://example.com/")], [new Uri("https://example.com")]);

        Assert.Equal(2, urlsToAdd.Count);
        Assert.Empty(alreadyMonitored);
    }

    [Theory]
    [InlineData("server-01", HostMonitorMethod.ICMP, null, "https://server-01")]
    [InlineData("10.0.0.1; server-01", HostMonitorMethod.ICMP, null, "https://10.0.0.1; https://server-01")]
    [InlineData("2001:db8::1", HostMonitorMethod.ICMP, null, "https://[2001:db8::1]")]
    [InlineData("server-01", HostMonitorMethod.TCP, 80, "http://server-01")]
    [InlineData("server-01", HostMonitorMethod.TCP, 443, "https://server-01")]
    [InlineData("server-01", HostMonitorMethod.TCP, 8006, "https://server-01")]
    [InlineData("server-01", HostMonitorMethod.TCP, 22, "https://server-01")]
    public void ConvertInput_HostsToUrls(string input, HostMonitorMethod from, int? tcpPort, string expected)
    {
        Assert.True(PingMonitorHostHelper.TryConvertInput(input, from, HostMonitorMethod.HTTP, tcpPort, out var converted,
            out _));
        Assert.Equal(expected, converted);
    }

    [Theory]
    [InlineData("10.0.0.0/24")]
    [InlineData("10.0.0.1-10")]
    [InlineData("server-01; !10.0.0.1")]
    [InlineData("10.0.[0-1].1")]
    public void ConvertInput_RangesAreKept(string input)
    {
        Assert.False(PingMonitorHostHelper.TryConvertInput(input, HostMonitorMethod.ICMP, HostMonitorMethod.HTTP, null,
            out _, out _));
    }

    [Fact]
    public void ConvertInput_UrlsToHostsAndPort()
    {
        Assert.True(PingMonitorHostHelper.TryConvertInput("https://example.com:8006/test; https://EXAMPLE.com:8006/x",
            HostMonitorMethod.HTTP, HostMonitorMethod.TCP, null, out var converted, out var port));
        Assert.Equal("example.com", converted);
        Assert.Equal(8006, port);

        Assert.True(PingMonitorHostHelper.TryConvertInput("https://a.example; http://b.example", HostMonitorMethod.HTTP,
            HostMonitorMethod.TCP, null, out converted, out port));
        Assert.Equal("a.example; b.example", converted);
        Assert.Null(port);

        Assert.True(PingMonitorHostHelper.TryConvertInput("https://[2001:db8::1]/", HostMonitorMethod.HTTP,
            HostMonitorMethod.ICMP, null, out converted, out port));
        Assert.Equal("2001:db8::1", converted);
        Assert.Null(port);
    }

    [Fact]
    public void ConvertInput_IcmpTcpAndInvalidUrlsAreKept()
    {
        Assert.False(PingMonitorHostHelper.TryConvertInput("server-01", HostMonitorMethod.ICMP, HostMonitorMethod.TCP, 443,
            out _, out _));
        Assert.False(PingMonitorHostHelper.TryConvertInput("https://a.example; server-01", HostMonitorMethod.HTTP,
            HostMonitorMethod.ICMP, null, out _, out _));
    }
}
