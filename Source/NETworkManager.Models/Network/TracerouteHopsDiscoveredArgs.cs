using System;
using System.Collections.Generic;

namespace NETworkManager.Models.Network;

/// <summary>
///     Event arguments of <see cref="TracerouteMonitor.HopsDiscovered" />: the hops of the route, before the first
///     ping of the continuous mode.
/// </summary>
/// <param name="hops">Hops (address of the discovery ping, hostname and IP geolocation).</param>
/// <param name="discoveryResult">How the route ends.</param>
public class TracerouteHopsDiscoveredArgs(IReadOnlyList<TracerouteHopInfo> hops,
    TracerouteDiscoveryResult discoveryResult) : EventArgs
{
    /// <summary>
    ///     Gets the hops of the route, the first is hop 1.
    /// </summary>
    public IReadOnlyList<TracerouteHopInfo> Hops { get; } = hops;

    /// <summary>
    ///     Gets how the route ends (destination reached, unreachable or the last hop that answered).
    /// </summary>
    public TracerouteDiscoveryResult DiscoveryResult { get; } = discoveryResult;
}
