using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;

namespace NETworkManager.Models.Network;

/// <summary>
///     Decisions of the continuous mode of the traceroute (<see cref="TracerouteMonitor" />).
/// </summary>
public static class TracerouteMonitorHelper
{
    /// <summary>
    ///     Gets whether an address must be looked up (hostname, IP geolocation): new, or its IP geolocation is missing
    ///     and the time to check it again has come (a run lasts until it's stopped). Marks it as being looked up
    ///     (<see cref="DateTime.MaxValue" />) until the lookup sets the time of the next check. Nothing is looked up if
    ///     hostname and IP geolocation are both off (like the trace: no event that changes nothing).
    /// </summary>
    /// <param name="lookups">Addresses already seen, with the time (UTC) after which they can be looked up again.</param>
    /// <param name="address">Address that answered.</param>
    /// <param name="resolveHostname">Resolve the hostname.</param>
    /// <param name="checkIPGeolocation">Check the IP geolocation.</param>
    /// <param name="now">Current time (UTC).</param>
    /// <returns><see langword="true" /> if the lookup must be started (only once at the same time).</returns>
    public static bool TryStartLookup(ConcurrentDictionary<IPAddress, DateTime> lookups, IPAddress address,
        bool resolveHostname, bool checkIPGeolocation, DateTime now)
    {
        if (!resolveHostname && !checkIPGeolocation)
            return false;

        if (lookups.TryAdd(address, DateTime.MaxValue))
            return true;

        return lookups.TryGetValue(address, out var retryAt) && retryAt <= now &&
               lookups.TryUpdate(address, DateTime.MaxValue, retryAt);
    }

    /// <summary>
    ///     Gets the address that answered a ping: a router (TTL expired), the destination (echo reply) or an "unreachable"
    ///     reply.
    /// </summary>
    /// <param name="probe">Result of the ping.</param>
    /// <returns>Address, <see langword="null" /> without a reply.</returns>
    public static IPAddress GetAddress(TracerouteProbe probe)
    {
        return probe.Address != null && (Ping.HasReply(probe.Status) || TracerouteHop.IsUnreachable(probe.Status))
            ? probe.Address
            : null;
    }

    /// <summary>
    ///     Gets the hops to monitor from the discovery (one ping per TTL, sent at the same time): up to the first hop
    ///     that is the destination (echo reply, also from another address of a multihomed host) or answered
    ///     "unreachable" (the path ends there, like tracert). If neither answered (e.g. the destination drops pings): up
    ///     to the last hop that answered, the silent hops behind it are not monitored.
    /// </summary>
    /// <param name="probes">Result of the ping of each TTL, the first is TTL 1.</param>
    /// <param name="destination">Address of the destination.</param>
    /// <returns>Hops to monitor and how the path ends.</returns>
    public static TracerouteDiscoveryResult GetDiscoveryResult(IReadOnlyList<TracerouteProbe> probes,
        IPAddress destination)
    {
        var lastReply = 0;

        for (var i = 0; i < probes.Count; i++)
        {
            var probe = probes[i];

            if (IsRouteEnd(probe, destination))
                return TracerouteHop.IsUnreachable(probe.Status)
                    ? new TracerouteDiscoveryResult(i + 1, false, probe.Status)
                    : new TracerouteDiscoveryResult(i + 1, true, null);

            if (Ping.HasReply(probe.Status))
                lastReply = i + 1;
        }

        return new TracerouteDiscoveryResult(lastReply, false, null);
    }

    /// <summary>
    ///     Gets the time added to the first wait of a hop: the hops start evenly spread over the wait time, so they are
    ///     not pinged all at once (routers limit their ICMP replies). They drift apart with their round-trip times.
    /// </summary>
    /// <param name="hop">Hop (TTL), the first is 1.</param>
    /// <param name="hopCount">Number of monitored hops.</param>
    /// <param name="waitTime">Time in milliseconds between two pings of a hop.</param>
    /// <returns>Time in milliseconds (0 for the first hop).</returns>
    public static int GetStartOffset(int hop, int hopCount, int waitTime)
    {
        return hopCount <= 1 ? 0 : (int)((long)(hop - 1) * waitTime / hopCount);
    }

    /// <summary>
    ///     Gets whether the route ends with this ping of the discovery: unreachable (checked first, the destination can
    ///     reject the ping with its own address, see <see cref="Traceroute" />) or the destination replied. The hops after
    ///     it are not needed.
    /// </summary>
    /// <param name="probe">Ping of a hop.</param>
    /// <param name="destination">Address of the destination.</param>
    /// <returns><see langword="true" /> if no hop follows.</returns>
    public static bool IsRouteEnd(TracerouteProbe probe, IPAddress destination)
    {
        return TracerouteHop.IsUnreachable(probe.Status) || IsDestinationReply(probe, destination);
    }

    /// <summary>
    ///     Gets whether the destination answered the ping: an echo reply (also from another address of a multihomed
    ///     host) or a reply from the address of the destination. Every ping with a higher TTL reaches it too.
    /// </summary>
    /// <param name="probe">Ping of a hop.</param>
    /// <param name="destination">Address of the destination.</param>
    /// <returns><see langword="true" /> if the destination answered.</returns>
    public static bool IsDestinationReply(TracerouteProbe probe, IPAddress destination)
    {
        return probe.Status == IPStatus.Success ||
               (Ping.HasReply(probe.Status) && TracerouteHop.IsDestinationReached(probe.Address, destination));
    }

    /// <summary>
    ///     Gets the state of a hop. Loss on a hop that a following hop doesn't have (no lost pings) is not a problem of
    ///     the path: routers limit their ICMP replies (control plane) but forward the traffic. Loss that continues to
    ///     the following hops (also less of it, e.g. 40 % here and 20 % on all following hops) is a problem from the hop
    ///     where it starts.
    /// </summary>
    /// <param name="hops">Statistics of all hops, the first is hop 1.</param>
    /// <param name="index">Index of the hop.</param>
    /// <returns>State of the hop.</returns>
    public static TracerouteHopState GetHopState(IReadOnlyList<TracerouteHopStatistics> hops, int index)
    {
        var hop = hops[index];

        if (hop.Sent == 0)
            return TracerouteHopState.None;

        if (hop.Lost == 0)
            return TracerouteHopState.Ok;

        var isForwarded = false;

        for (var i = index + 1; i < hops.Count; i++)
        {
            if (hops[i].Sent == 0 || hops[i].PacketLoss >= hop.PacketLoss)
                continue;

            isForwarded = true;
            break;
        }

        // Forwarded without loss (a following hop has none): the loss of this hop is only its rate limiting
        var isForwardedWithoutLoss = false;

        for (var i = index + 1; i < hops.Count; i++)
        {
            if (hops[i].Sent == 0 || hops[i].Lost != 0)
                continue;

            isForwardedWithoutLoss = true;
            break;
        }

        if (hop.Received == 0)
        {
            // Answered with an error (e.g. destination unreachable): not silent
            if (hop.LastStatus is { } lastStatus && TracerouteHop.IsUnreachable(lastStatus))
                return TracerouteHopState.Unreachable;

            return isForwarded ? TracerouteHopState.NoReply : TracerouteHopState.Down;
        }

        return isForwardedWithoutLoss ? TracerouteHopState.RateLimited : TracerouteHopState.Loss;
    }
}
