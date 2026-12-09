using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Net;
using System.Net.NetworkInformation;
using NETworkManager.Models.IPApi;

namespace NETworkManager.Models.Network;

/// <summary>
///     Decisions of a <see cref="Traceroute" /> based on the probes of one hop.
/// </summary>
public static class TracerouteHop
{
    /// <summary>
    ///     Gets the address of the hop: the destination (echo reply), otherwise the first router that answered (TTL
    ///     expired), otherwise the first router that answered "destination unreachable".
    /// </summary>
    /// <param name="probes">Probes of the hop.</param>
    /// <returns>Address of the hop, or <see langword="null" /> if no probe got a reply.</returns>
    public static IPAddress GetAddress(IReadOnlyList<TracerouteProbe> probes)
    {
        // A reply of a router or the destination first: an "unreachable" answer of one probe must not hide that another
        // probe passed (or reached the destination), see GetUnreachableStatus
        // The destination first: if one probe reached it and another got TTL expired from the last router (a changing
        // path), the trace ends here instead of going on past the destination
        foreach (var probe in probes)
        {
            if (probe.Status == IPStatus.Success)
                return probe.Address;
        }

        foreach (var probe in probes)
        {
            if (Ping.HasReply(probe.Status))
                return probe.Address;
        }

        foreach (var probe in probes)
        {
            if (IsUnreachable(probe.Status))
                return probe.Address;
        }

        return null;
    }

    /// <summary>
    ///     Checks if the hop is the destination of the trace.
    /// </summary>
    /// <param name="hopAddress">Address of the hop, see <see cref="GetAddress" />.</param>
    /// <param name="destination">Address of the destination.</param>
    /// <returns><see langword="true" /> if the hop is the destination.</returns>
    public static bool IsDestinationReached(IPAddress hopAddress, IPAddress destination)
    {
        if (hopAddress == null || destination == null)
            return false;

        // An IPv4-mapped IPv6 address (::ffff:1.1.1.1) is answered by the IPv4 address
        if (hopAddress.IsIPv4MappedToIPv6)
            hopAddress = hopAddress.MapToIPv4();

        if (destination.IsIPv4MappedToIPv6)
            destination = destination.MapToIPv4();

        // Without the scope (zone) of an IPv6 link-local address: the reply has none (fe80::1 vs. fe80::1%12)
        return hopAddress.AddressFamily == destination.AddressFamily &&
               hopAddress.GetAddressBytes().AsSpan().SequenceEqual(destination.GetAddressBytes());
    }

    /// <summary>
    ///     Gets the status if a router or the destination answered that the destination can't be reached (e.g.
    ///     "destination host unreachable"). The trace ends there, like tracert.
    /// </summary>
    /// <param name="probes">Probes of the hop.</param>
    /// <returns>
    ///     Status of the first "unreachable" reply, or <see langword="null" /> if there is none or another probe got a
    ///     reply of a router or the destination.
    /// </returns>
    public static IPStatus? GetUnreachableStatus(IReadOnlyList<TracerouteProbe> probes)
    {
        IPStatus? unreachableStatus = null;

        foreach (var probe in probes)
        {
            // Another probe passed a router (e.g. load balancing, a short outage of one path): the trace goes on
            if (Ping.HasReply(probe.Status))
                return null;

            if (IsUnreachable(probe.Status))
                unreachableStatus ??= probe.Status;
        }

        return unreachableStatus;
    }

    /// <summary>
    ///     Checks if a router on the way answered (TTL expired): the hop can be shown before the hops before it are done.
    ///     A hop that may end the trace (destination, unreachable) or without a reply waits for them, so that no hop after
    ///     the end of the route is shown.
    /// </summary>
    /// <param name="probes">Probes of the hop.</param>
    /// <param name="destination">Address of the destination.</param>
    /// <returns><see langword="true" /> if a router on the way answered.</returns>
    public static bool IsRouterOnTheWay(IReadOnlyList<TracerouteProbe> probes, IPAddress destination)
    {
        return GetAddress(probes) is { } address && GetUnreachableStatus(probes) == null && !HasEchoReply(probes) &&
               !IsDestinationReached(address, destination);
    }

    /// <summary>
    ///     Time after an error of ip-api.com (e.g. not reachable) without requests: each one would wait for the timeout.
    /// </summary>
    public static readonly TimeSpan IPGeolocationErrorRetryDelay = TimeSpan.FromMinutes(1);

    /// <summary>
    ///     Gets the time after which a missing IP geolocation can be checked again: after an error
    ///     (<see cref="IPGeolocationErrorRetryDelay" />) or when the rate limit is reached (until it ends).
    /// </summary>
    /// <param name="result">Result of ip-api.com, or <see langword="null" /> if it was not checked.</param>
    /// <returns>Time to wait, or <see langword="null" /> if the result is final (e.g. found, private address).</returns>
    public static TimeSpan? GetIPGeolocationRetryDelay(IPGeolocationResult result)
    {
        if (result == null)
            return null;

        if (result.HasError)
            return IPGeolocationErrorRetryDelay;

        // At least a second: the remaining time is rounded
        if (result.RateLimitIsReached)
            return TimeSpan.FromSeconds(Math.Max(1, result.RateLimitRemainingTime));

        return null;
    }

    /// <summary>
    ///     Gets the IP geolocation result of the hop, with <see cref="IPGeolocationResult.Info" /> set to
    ///     <see langword="null" /> if there is no geolocation (not checked, private address, error, rate limit or a failed
    ///     query of ip-api.com). Otherwise the empty default info shows "No" for hosting, proxy and mobile.
    /// </summary>
    /// <param name="result">Result of ip-api.com, or <see langword="null" /> if it was not checked.</param>
    /// <returns>Result of the hop (never <see langword="null" />).</returns>
    public static IPGeolocationResult GetIPGeolocationResult(IPGeolocationResult result)
    {
        result ??= new IPGeolocationResult();

        if (result.HasError || result.RateLimitIsReached || result.Info == null ||
            string.IsNullOrEmpty(result.Info.Status) ||
            string.Equals(result.Info.Status, "fail", System.StringComparison.OrdinalIgnoreCase))
            result.Info = null;

        return result;
    }

    /// <summary>
    ///     Gets the AS number from the AS of the IP geolocation (e.g. <c>AS15169 Google LLC</c> -&gt; <c>AS15169</c>) to
    ///     query it via RDAP.
    /// </summary>
    /// <param name="ipGeolocationAs">AS of the IP geolocation (number and name).</param>
    /// <returns>AS number, or <see langword="null" /> if the value doesn't start with one.</returns>
    public static string GetASN(string ipGeolocationAs)
    {
        var asn = ipGeolocationAs?.Trim().Split(' ')[0];

        return asn != null && Regex.IsMatch(asn, @"^AS\d+$", RegexOptions.IgnoreCase) ? asn : null;
    }

    /// <summary>
    ///     Checks if a probe of the hop got an echo reply: only the destination answers with it, also from another address
    ///     than the one traced (e.g. a multihomed host or a load balancer). The trace ends there, like tracert.
    /// </summary>
    /// <param name="probes">Probes of the hop.</param>
    /// <returns><see langword="true" /> if a probe got an echo reply.</returns>
    public static bool HasEchoReply(IReadOnlyList<TracerouteProbe> probes)
    {
        foreach (var probe in probes)
        {
            if (probe.Status == IPStatus.Success)
                return true;
        }

        return false;
    }

    /// <summary>
    ///     Checks if the IP geolocation of a hop can be looked up: a public address, not a private (RFC 1918, ULA),
    ///     loopback, link-local, shared (CGNAT, 100.64.0.0/10), documentation, benchmarking, multicast or unspecified one,
    ///     also as IPv4-mapped or NAT64 IPv6 address. Nothing else is sent to ip-api.com.
    /// </summary>
    /// <param name="ipAddress">Address of the hop.</param>
    /// <returns><see langword="true" /> for a public address.</returns>
    public static bool IsPublicAddress(IPAddress ipAddress)
    {
        if (ipAddress == null)
            return false;

        if (ipAddress.IsIPv4MappedToIPv6)
            ipAddress = ipAddress.MapToIPv4();

        if (IPAddress.IsLoopback(ipAddress))
            return false;

        var bytes = ipAddress.GetAddressBytes();

        if (bytes.Length == 4)
            return !(bytes[0] is 0 or 10 or 127 || bytes[0] >= 224 ||
                     (bytes[0] == 100 && bytes[1] is >= 64 and <= 127) ||
                     (bytes[0] == 169 && bytes[1] == 254) ||
                     (bytes[0] == 172 && bytes[1] is >= 16 and <= 31) ||
                     (bytes[0] == 192 && bytes[1] == 168) ||
                     // Special use (192.0.0.0/24), documentation (192.0.2.0/24, 198.51.100.0/24, 203.0.113.0/24)
                     // and benchmarking (198.18.0.0/15)
                     (bytes[0] == 192 && bytes[1] == 0 && bytes[2] is 0 or 2) ||
                     (bytes[0] == 198 && (bytes[1] is 18 or 19 || (bytes[1] == 51 && bytes[2] == 100))) ||
                     (bytes[0] == 203 && bytes[1] == 0 && bytes[2] == 113));

        // NAT64 (64:ff9b::/96): the IPv4 address in the last 4 bytes decides
        if (bytes[0] == 0x00 && bytes[1] == 0x64 && bytes[2] == 0xFF && bytes[3] == 0x9B &&
            bytes[4..12].AsSpan().IndexOfAnyExcept((byte)0) < 0)
            return IsPublicAddress(new IPAddress(bytes[12..]));

        return !(ipAddress.Equals(IPAddress.IPv6None) || ipAddress.IsIPv6LinkLocal || ipAddress.IsIPv6SiteLocal ||
                 ipAddress.IsIPv6Multicast || (bytes[0] & 0xFE) == 0xFC ||
                 // Documentation (2001:db8::/32)
                 (bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] == 0x0D && bytes[3] == 0xB8));
    }

    /// <summary>
    ///     Checks if the status is an error reply of a router or the destination that ends the trace: the destination is
    ///     unreachable, or the packet can't be forwarded (e.g. "packet too big" if the buffer is larger than the MTU,
    ///     fragmenting is not allowed).
    /// </summary>
    /// <param name="status">Status of the reply.</param>
    /// <returns><see langword="true" /> for an "unreachable" reply.</returns>
    public static bool IsUnreachable(IPStatus status)
    {
        return status is IPStatus.DestinationNetworkUnreachable or IPStatus.DestinationHostUnreachable
            or IPStatus.DestinationProtocolUnreachable or IPStatus.DestinationPortUnreachable
            or IPStatus.DestinationUnreachable or IPStatus.PacketTooBig or IPStatus.ParameterProblem
            or IPStatus.DestinationScopeMismatch;
    }
}
