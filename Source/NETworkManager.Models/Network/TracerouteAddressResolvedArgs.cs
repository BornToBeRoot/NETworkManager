using System;
using System.Net;
using NETworkManager.Models.IPApi;

namespace NETworkManager.Models.Network;

/// <summary>
///     Event arguments of <see cref="Traceroute.AddressResolved" /> (the address of a shown hop) and
///     <see cref="TracerouteMonitor.AddressResolved" /> (an address that answered for the first time while the hops are
///     monitored, e.g. a changed path, load balancing or a hop that didn't answer the discovery): its hostname and IP
///     geolocation.
/// </summary>
/// <param name="hop">Hop (TTL) where the address was seen first.</param>
/// <param name="ipAddress">Address.</param>
/// <param name="hostname">Hostname (empty without PTR record, <see langword="null" /> if unchanged: a retry of the IP geolocation).</param>
/// <param name="ipGeolocationResult">IP geolocation result (never <see langword="null" />).</param>
public class TracerouteAddressResolvedArgs(int hop, IPAddress ipAddress, string hostname,
    IPGeolocationResult ipGeolocationResult) : EventArgs
{
    /// <summary>
    ///     Gets the hop (TTL) where the address was seen first.
    /// </summary>
    public int Hop { get; } = hop;

    /// <summary>
    ///     Gets the address.
    /// </summary>
    public IPAddress IPAddress { get; } = ipAddress;

    /// <summary>
    ///     Gets the hostname (empty without PTR record).
    /// </summary>
    public string Hostname { get; } = hostname;

    /// <summary>
    ///     Gets the IP geolocation result.
    /// </summary>
    public IPGeolocationResult IPGeolocationResult { get; } = ipGeolocationResult;
}
