using System;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using NETworkManager.Models.IPApi;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class TracerouteHopTests
{
    private static readonly IPAddress Router1 = IPAddress.Parse("10.0.0.1");
    private static readonly IPAddress Router2 = IPAddress.Parse("10.0.0.2");
    private static readonly IPAddress Destination = IPAddress.Parse("1.1.1.1");

    private static TracerouteProbe TimedOut() => new(IPStatus.TimedOut, null, 4000);

    [Fact]
    public void GetAddressWithoutReplyIsNull()
    {
        Assert.Null(TracerouteHop.GetAddress([TimedOut(), TimedOut(), TimedOut()]));
    }

    [Fact]
    public void GetAddressIsTheFirstRouterThatAnswered()
    {
        // Load balancing: the probes of one hop may be answered by different routers
        var address = TracerouteHop.GetAddress([
            TimedOut(),
            new TracerouteProbe(IPStatus.TtlExpired, Router1, 5),
            new TracerouteProbe(IPStatus.TtlExpired, Router2, 6)
        ]);

        Assert.Equal(Router1, address);
    }

    [Fact]
    public void GetAddressOfTheDestination()
    {
        Assert.Equal(Destination,
            TracerouteHop.GetAddress([TimedOut(), new TracerouteProbe(IPStatus.Success, Destination, 12), TimedOut()]));
    }

    [Fact]
    public void IsRouterOnTheWay()
    {
        Assert.True(TracerouteHop.IsRouterOnTheWay([
            TimedOut(), new TracerouteProbe(IPStatus.TtlExpired, Router1, 5), TimedOut()
        ], Destination));

        // No reply, the destination or "unreachable": may end the route, waits for the hops before it
        Assert.False(TracerouteHop.IsRouterOnTheWay([TimedOut(), TimedOut(), TimedOut()], Destination));
        Assert.False(TracerouteHop.IsRouterOnTheWay([
            new TracerouteProbe(IPStatus.Success, Destination, 5), TimedOut(), TimedOut()
        ], Destination));
        Assert.False(TracerouteHop.IsRouterOnTheWay([
            new TracerouteProbe(IPStatus.TtlExpired, Destination, 5), TimedOut(), TimedOut()
        ], Destination));
        Assert.False(TracerouteHop.IsRouterOnTheWay([
            new TracerouteProbe(IPStatus.DestinationHostUnreachable, Router1, 5), TimedOut(), TimedOut()
        ], Destination));
    }

    [Fact]
    public void IsDestinationReached()
    {
        Assert.True(TracerouteHop.IsDestinationReached(IPAddress.Parse("1.1.1.1"), Destination));
        Assert.False(TracerouteHop.IsDestinationReached(Router1, Destination));
        Assert.False(TracerouteHop.IsDestinationReached(null, Destination));
    }

    [Fact]
    public void IsDestinationReachedWithAnotherIPv6Notation()
    {
        Assert.True(TracerouteHop.IsDestinationReached(IPAddress.Parse("2001:db8::1"),
            IPAddress.Parse("2001:0db8:0000:0000:0000:0000:0000:0001")));
    }

    [Fact]
    public void GetAddressOfARouterThatReportsTheDestinationUnreachable()
    {
        Assert.Equal(Router1,
            TracerouteHop.GetAddress([TimedOut(), new TracerouteProbe(IPStatus.DestinationHostUnreachable, Router1, 3)]));
    }

    [Theory]
    [InlineData(IPStatus.DestinationHostUnreachable)]
    [InlineData(IPStatus.DestinationNetworkUnreachable)]
    [InlineData(IPStatus.DestinationProtocolUnreachable)]
    [InlineData(IPStatus.DestinationPortUnreachable)]
    [InlineData(IPStatus.DestinationUnreachable)]
    [InlineData(IPStatus.PacketTooBig)]
    [InlineData(IPStatus.ParameterProblem)]
    [InlineData(IPStatus.DestinationScopeMismatch)]
    public void GetUnreachableStatusEndsTheTrace(IPStatus status)
    {
        Assert.Equal(status,
            TracerouteHop.GetUnreachableStatus([TimedOut(), new TracerouteProbe(status, Router1, 3), TimedOut()]));
    }

    [Fact]
    public void GetUnreachableStatusOfRoutersAndTimeoutsIsNull()
    {
        Assert.Null(TracerouteHop.GetUnreachableStatus([TimedOut(), TimedOut(), TimedOut()]));
        Assert.Null(TracerouteHop.GetUnreachableStatus([
            new TracerouteProbe(IPStatus.TtlExpired, Router1, 5), TimedOut(),
            new TracerouteProbe(IPStatus.Success, Destination, 9)
        ]));
    }

    [Fact]
    public void GetUnreachableStatusIsNullIfAnotherProbePassedTheRouter()
    {
        Assert.Null(TracerouteHop.GetUnreachableStatus([
            new TracerouteProbe(IPStatus.TtlExpired, Router1, 5),
            new TracerouteProbe(IPStatus.DestinationHostUnreachable, Router2, 3),
            new TracerouteProbe(IPStatus.TtlExpired, Router1, 6)
        ]));
    }

    [Fact]
    public void GetIPGeolocationResultWithoutCheckHasNoInfo()
    {
        Assert.Null(TracerouteHop.GetIPGeolocationResult(null).Info);
    }

    [Fact]
    public void GetIPGeolocationResultOfAnErrorHasNoInfo()
    {
        var result = TracerouteHop.GetIPGeolocationResult(new IPGeolocationResult(new System.Exception("error")));

        Assert.True(result.HasError);
        Assert.Null(result.Info);
    }

    [Fact]
    public void GetIPGeolocationResultOfTheRateLimitHasNoInfo()
    {
        Assert.Null(TracerouteHop.GetIPGeolocationResult(new IPGeolocationResult(true, 30)).Info);
    }

    [Fact]
    public void GetIPGeolocationResultOfAFailedQueryHasNoInfo()
    {
        Assert.Null(TracerouteHop.GetIPGeolocationResult(
            new IPGeolocationResult(new IPGeolocationInfo { Status = "fail", Message = "reserved range" })).Info);
    }

    [Fact]
    public void GetIPGeolocationResultKeepsTheInfo()
    {
        var info = new IPGeolocationInfo { Status = "success", Country = "Germany", Hosting = true };

        Assert.Same(info, TracerouteHop.GetIPGeolocationResult(new IPGeolocationResult(info)).Info);
    }

    [Theory]
    [InlineData("AS15169 Google LLC", "AS15169")]
    [InlineData("AS13335", "AS13335")]
    [InlineData(" as3320 Deutsche Telekom AG", "as3320")]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("Google LLC", null)]
    [InlineData("AS Google", null)]
    public void GetASN(string ipGeolocationAs, string expected)
    {
        Assert.Equal(expected, TracerouteHop.GetASN(ipGeolocationAs));
    }

    [Fact]
    public void GetAddressPrefersAReplyOverUnreachable()
    {
        var destination = IPAddress.Parse("1.1.1.1");
        TracerouteProbe[] probes =
        [
            new(IPStatus.DestinationHostUnreachable, Router1, 3),
            new(IPStatus.Success, destination, 12),
            new(IPStatus.TimedOut, null, 0)
        ];

        Assert.Equal(destination, TracerouteHop.GetAddress(probes));
        Assert.True(TracerouteHop.IsDestinationReached(TracerouteHop.GetAddress(probes), destination));
        Assert.Null(TracerouteHop.GetUnreachableStatus(probes));
    }

    [Fact]
    public void IsDestinationReachedIgnoresTheScopeOfALinkLocalAddress()
    {
        Assert.True(TracerouteHop.IsDestinationReached(IPAddress.Parse("fe80::1"), IPAddress.Parse("fe80::1%12")));
    }

    [Fact]
    public void IsDestinationReachedOfAnIPv4MappedAddress()
    {
        Assert.True(TracerouteHop.IsDestinationReached(IPAddress.Parse("1.1.1.1"), IPAddress.Parse("::ffff:1.1.1.1")));
        Assert.False(TracerouteHop.IsDestinationReached(IPAddress.Parse("::1"), IPAddress.Parse("0.0.0.1")));
        Assert.False(TracerouteHop.IsDestinationReached(Router1, null));
    }

    [Fact]
    public void GetAddressPrefersTheDestinationOverARouter()
    {
        var destination = IPAddress.Parse("1.1.1.1");
        TracerouteProbe[] probes =
        [
            new(IPStatus.TtlExpired, Router1, 5),
            new(IPStatus.Success, destination, 6),
            new(IPStatus.TtlExpired, Router1, 5)
        ];

        Assert.Equal(destination, TracerouteHop.GetAddress(probes));
    }

    [Fact]
    public void HasEchoReply()
    {
        Assert.True(TracerouteHop.HasEchoReply([
            new TracerouteProbe(IPStatus.TimedOut, null, 0),
            new TracerouteProbe(IPStatus.Success, IPAddress.Parse("203.0.113.5"), 4)
        ]));
        Assert.False(TracerouteHop.HasEchoReply([new TracerouteProbe(IPStatus.TtlExpired, Router1, 4)]));
    }

    [Theory]
    [InlineData("1.1.1.1", true)]
    [InlineData("2606:4700:4700::1111", true)]
    [InlineData("::ffff:1.1.1.1", true)]
    [InlineData("10.0.0.1", false)]
    [InlineData("172.16.0.1", false)]
    [InlineData("192.168.1.1", false)]
    [InlineData("::ffff:192.168.1.1", false)]
    [InlineData("127.0.0.1", false)]
    [InlineData("169.254.1.1", false)]
    [InlineData("100.64.0.1", false)]
    [InlineData("224.0.0.1", false)]
    [InlineData("0.0.0.0", false)]
    [InlineData("::1", false)]
    [InlineData("::", false)]
    [InlineData("fe80::1%12", false)]
    [InlineData("fd00::1", false)]
    [InlineData("ff02::1", false)]
    [InlineData("192.0.2.1", false)]
    [InlineData("198.18.0.1", false)]
    [InlineData("198.51.100.1", false)]
    [InlineData("203.0.113.1", false)]
    [InlineData("2001:db8::1", false)]
    [InlineData("64:ff9b::a00:1", false)]
    [InlineData("64:ff9b::101:101", true)]
    public void IsPublicAddress(string ipAddress, bool expected)
    {
        Assert.Equal(expected, TracerouteHop.IsPublicAddress(IPAddress.Parse(ipAddress)));
    }

    [Fact]
    public void IPGeolocationIsCheckedAgainAfterAnError()
    {
        Assert.Equal(TracerouteHop.IPGeolocationErrorRetryDelay,
            TracerouteHop.GetIPGeolocationRetryDelay(new IPGeolocationResult(new HttpRequestException("timeout"))));
    }

    [Theory]
    [InlineData(42, 42)]
    // Rounded to 0 shortly before the end: not at once again
    [InlineData(0, 1)]
    public void IPGeolocationIsCheckedAgainAfterTheRateLimit(int remainingTime, int expectedSeconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds),
            TracerouteHop.GetIPGeolocationRetryDelay(new IPGeolocationResult(true, remainingTime)));
    }

    [Fact]
    public void IPGeolocationFoundOrNotCheckedIsFinal()
    {
        Assert.Null(TracerouteHop.GetIPGeolocationRetryDelay(null));
        Assert.Null(TracerouteHop.GetIPGeolocationRetryDelay(new IPGeolocationResult(new IPGeolocationInfo())));
    }
}
