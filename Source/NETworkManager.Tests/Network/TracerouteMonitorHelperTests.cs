using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class TracerouteMonitorHelperTests
{
    private static readonly IPAddress Router1 = IPAddress.Parse("10.0.0.1");
    private static readonly IPAddress Router2 = IPAddress.Parse("10.0.0.2");
    private static readonly IPAddress Destination = IPAddress.Parse("1.1.1.1");

    private static TracerouteProbe TimedOut() => new(IPStatus.TimedOut, null, 4000);
    private static TracerouteProbe Router(IPAddress address) => new(IPStatus.TtlExpired, address, 5);
    private static TracerouteProbe Reply(IPAddress address) => new(IPStatus.Success, address, 10);

    [Fact]
    public void DiscoveryEndsAtTheDestination()
    {
        // The pings with a higher TTL than the destination are answered by the destination too
        var result = TracerouteMonitorHelper.GetDiscoveryResult(
            [Router(Router1), TimedOut(), Router(Router2), Reply(Destination), Reply(Destination)], Destination);

        Assert.Equal(new TracerouteDiscoveryResult(4, true, null), result);
    }

    [Fact]
    public void DiscoveryEndsAtAnEchoReplyFromAnotherAddress()
    {
        // E.g. a multihomed host or a load balancer
        var result = TracerouteMonitorHelper.GetDiscoveryResult([Router(Router1), Reply(Router2)], Destination);

        Assert.Equal(new TracerouteDiscoveryResult(2, true, null), result);
    }

    [Fact]
    public void DiscoveryEndsAtAnUnreachableReply()
    {
        var result = TracerouteMonitorHelper.GetDiscoveryResult(
            [Router(Router1), new TracerouteProbe(IPStatus.DestinationHostUnreachable, Router2, 7), TimedOut()],
            Destination);

        Assert.Equal(new TracerouteDiscoveryResult(2, false, IPStatus.DestinationHostUnreachable), result);
    }

    [Fact]
    public void DiscoveryWithoutDestinationEndsAtTheLastHopThatAnswered()
    {
        // The destination drops pings: the silent hops behind the last router are not monitored
        var result = TracerouteMonitorHelper.GetDiscoveryResult(
            [Router(Router1), TimedOut(), Router(Router2), TimedOut(), TimedOut()], Destination);

        Assert.Equal(new TracerouteDiscoveryResult(3, false, null), result);
    }

    [Fact]
    public void DiscoveryWithoutReplyHasNoHops()
    {
        var result = TracerouteMonitorHelper.GetDiscoveryResult([TimedOut(), TimedOut()], Destination);

        Assert.Equal(0, result.HopCount);
    }

    [Fact]
    public void GetAddressOnlyForAReply()
    {
        Assert.Equal(Router1, TracerouteMonitorHelper.GetAddress(Router(Router1)));
        Assert.Equal(Router1,
            TracerouteMonitorHelper.GetAddress(new TracerouteProbe(IPStatus.DestinationNetworkUnreachable, Router1, 3)));
        Assert.Null(TracerouteMonitorHelper.GetAddress(TimedOut()));
        // E.g. a failed ping with an address
        Assert.Null(TracerouteMonitorHelper.GetAddress(new TracerouteProbe(IPStatus.Unknown, Router1, 0)));
    }

    [Fact]
    public void ErrorRepliesAreUnreachableNotDown()
    {
        // E.g. a firewall that rejects the pings: the last hop answers every ping, but only with an error
        var unreachable = new TracerouteHopStatistics();
        unreachable.Add(new TracerouteProbe(IPStatus.DestinationProhibited, Destination, 3));
        unreachable.Add(new TracerouteProbe(IPStatus.DestinationHostUnreachable, Destination, 3));

        Assert.Equal([TracerouteHopState.Ok, TracerouteHopState.Unreachable], GetStates([Hop(true), unreachable]));
    }

    /// <summary>
    ///     Statistics of a hop with the given replies (true) and lost pings (false).
    /// </summary>
    private static TracerouteHopStatistics Hop(params bool[] replies)
    {
        var statistics = new TracerouteHopStatistics();

        foreach (var reply in replies)
            statistics.Add(reply ? Router(Router1) : TimedOut());

        return statistics;
    }

    private static TracerouteHopState[] GetStates(IReadOnlyList<TracerouteHopStatistics> hops) =>
        Enumerable.Range(0, hops.Count).Select(i => TracerouteMonitorHelper.GetHopState(hops, i)).ToArray();

    [Fact]
    public void HopStateWithoutLoss()
    {
        Assert.Equal([TracerouteHopState.None, TracerouteHopState.Ok], GetStates([Hop(), Hop(true, true)]));
    }

    [Fact]
    public void LossOnlyOnOneRouterIsRateLimiting()
    {
        // Hop 2 loses 50 %, hop 3 and the destination nothing: the router limits its ICMP replies
        var states = GetStates([Hop(true, true), Hop(true, false), Hop(true, true), Hop(true, true)]);

        Assert.Equal(
            [TracerouteHopState.Ok, TracerouteHopState.RateLimited, TracerouteHopState.Ok, TracerouteHopState.Ok],
            states);
    }

    [Fact]
    public void LossThatContinuesToTheDestinationIsLoss()
    {
        var states = GetStates([Hop(true, true), Hop(true, false), Hop(true, false)]);

        Assert.Equal([TracerouteHopState.Ok, TracerouteHopState.Loss, TracerouteHopState.Loss], states);
    }

    [Fact]
    public void LossThatContinuesWithLessLossIsLoss()
    {
        // Hop 2 loses 50 %, the following hops 25 %: part of its loss is rate limiting, but the traffic is lost too
        var states = GetStates([Hop(true, true, true, true), Hop(true, false, true, false), Hop(true, false, true, true),
            Hop(true, true, false, true)]);

        Assert.Equal(
            [TracerouteHopState.Ok, TracerouteHopState.Loss, TracerouteHopState.Loss, TracerouteHopState.Loss],
            states);
    }

    [Fact]
    public void RouterThatNeverAnswersIsNoReply()
    {
        var states = GetStates([Hop(true), Hop(false, false), Hop(true, true)]);

        Assert.Equal([TracerouteHopState.Ok, TracerouteHopState.NoReply, TracerouteHopState.Ok], states);
    }

    [Fact]
    public void DestinationThatNeverAnswersIsDown()
    {
        var states = GetStates([Hop(true), Hop(false, false)]);

        Assert.Equal([TracerouteHopState.Ok, TracerouteHopState.Down], states);
    }

    [Fact]
    public void HopsWithoutPingsDontHideTheLoss()
    {
        // A hop without pings yet (e.g. just discovered) has no loss, but is no proof that the traffic is forwarded
        var states = GetStates([Hop(true, false), Hop()]);

        Assert.Equal(TracerouteHopState.Loss, states[0]);
    }

    [Theory]
    // Spread over the wait time: 10 hops, 1000 ms
    [InlineData(1, 10, 1000, 0)]
    [InlineData(2, 10, 1000, 100)]
    [InlineData(10, 10, 1000, 900)]
    [InlineData(1, 1, 1000, 0)]
    public void HopsStartSpreadOverTheWaitTime(int hop, int hopCount, int waitTime, int expected)
    {
        Assert.Equal(expected, TracerouteMonitorHelper.GetStartOffset(hop, hopCount, waitTime));
    }

    [Theory]
    [InlineData(IPStatus.TtlExpired, "10.0.0.1", false)]
    [InlineData(IPStatus.TimedOut, null, false)]
    [InlineData(IPStatus.Success, "1.1.1.1", true)]
    // The destination answers with "time exceeded" (e.g. a router as destination)
    [InlineData(IPStatus.TtlExpired, "1.1.1.1", true)]
    [InlineData(IPStatus.DestinationHostUnreachable, "10.0.0.1", true)]
    public void RouteEndsAtTheDestinationOrUnreachable(IPStatus status, string address, bool expected)
    {
        var probe = new TracerouteProbe(status, address == null ? null : IPAddress.Parse(address), 10);

        Assert.Equal(expected, TracerouteMonitorHelper.IsRouteEnd(probe, IPAddress.Parse("1.1.1.1")));
    }

    [Theory]
    [InlineData(IPStatus.Success, "1.1.1.1", true)]
    [InlineData(IPStatus.Success, "10.0.0.9", true)] // Echo reply from another address (multihomed host)
    [InlineData(IPStatus.TtlExpired, "1.1.1.1", true)] // The destination is also a router on the way
    [InlineData(IPStatus.TtlExpired, "10.0.0.1", false)]
    [InlineData(IPStatus.TimedOut, null, false)]
    [InlineData(IPStatus.DestinationHostUnreachable, "1.1.1.1", false)] // Ends the discovery, but no reply
    public void IsDestinationReply(IPStatus status, string address, bool expected)
    {
        var probe = new TracerouteProbe(status, address == null ? null : IPAddress.Parse(address), 5);

        Assert.Equal(expected, TracerouteMonitorHelper.IsDestinationReply(probe, Destination));
    }

    [Fact]
    public void RouterWithoutReplyBeforeLessLossIsNoReply()
    {
        // Hop 1 never answers, the destination loses 25 %: hop 1 forwards (no reply of its own), the loss is on the path
        var states = GetStates([Hop(false, false, false, false), Hop(true, false, true, true)]);

        Assert.Equal([TracerouteHopState.NoReply, TracerouteHopState.Loss], states);
    }

    [Fact]
    public void RateLimitingIsDecidedByAFollowingHopWithoutLoss()
    {
        // Hop 2 has no loss, the loss of the destination starts after it: hop 1 only limits its replies
        var states = GetStates([Hop(true, false), Hop(true, true), Hop(true, false)]);

        Assert.Equal([TracerouteHopState.RateLimited, TracerouteHopState.Ok, TracerouteHopState.Loss], states);
    }

    [Fact]
    public void SingleHop()
    {
        Assert.Equal([TracerouteHopState.Ok], GetStates([Hop(true, true)]));
        Assert.Equal([TracerouteHopState.Loss], GetStates([Hop(true, false)]));
        Assert.Equal([TracerouteHopState.Down], GetStates([Hop(false, false)]));
    }

    [Fact]
    public void TryStartLookupOnlyForANewAddress()
    {
        var lookups = new ConcurrentDictionary<IPAddress, DateTime>();
        var now = DateTime.UtcNow;

        Assert.True(TracerouteMonitorHelper.TryStartLookup(lookups, Router1, true, false, now));

        // Running (or done without retry): not again
        Assert.False(TracerouteMonitorHelper.TryStartLookup(lookups, Router1, true, false, now));

        // Only one of the lookups is enough
        Assert.True(TracerouteMonitorHelper.TryStartLookup(lookups, Router2, false, true, now));
    }

    [Fact]
    public void TryStartLookupWithoutLookupsIsFalse()
    {
        var lookups = new ConcurrentDictionary<IPAddress, DateTime>();

        Assert.False(TracerouteMonitorHelper.TryStartLookup(lookups, Router1, false, false, DateTime.UtcNow));
        Assert.Empty(lookups);
    }

    [Fact]
    public void TryStartLookupAgainAfterTheRetryTime()
    {
        var lookups = new ConcurrentDictionary<IPAddress, DateTime>();
        var now = DateTime.UtcNow;

        // The IP geolocation failed: checked again in a minute
        lookups[Router1] = now.AddMinutes(1);

        Assert.False(TracerouteMonitorHelper.TryStartLookup(lookups, Router1, true, true, now));
        Assert.True(TracerouteMonitorHelper.TryStartLookup(lookups, Router1, true, true, now.AddMinutes(1)));

        // Only one retry at the same time
        Assert.False(TracerouteMonitorHelper.TryStartLookup(lookups, Router1, true, true, now.AddMinutes(2)));
        Assert.Equal(DateTime.MaxValue, lookups[Router1]);
    }
}
