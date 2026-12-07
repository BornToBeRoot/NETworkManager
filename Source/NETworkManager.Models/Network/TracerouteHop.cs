using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;

namespace NETworkManager.Models.Network;

/// <summary>
///     Decisions of a <see cref="Traceroute" /> based on the probes of one hop.
/// </summary>
public static class TracerouteHop
{
    /// <summary>
    ///     Gets the address of the hop: the first router (TTL expired, destination unreachable) or the destination (echo
    ///     reply) that answered.
    /// </summary>
    /// <param name="probes">Probes of the hop.</param>
    /// <returns>Address of the hop, or <see langword="null" /> if no probe got a reply.</returns>
    public static IPAddress GetAddress(IReadOnlyList<TracerouteProbe> probes)
    {
        foreach (var probe in probes)
        {
            if (probe.Status is IPStatus.TtlExpired or IPStatus.Success || IsUnreachable(probe.Status))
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
        return hopAddress != null && hopAddress.Equals(destination);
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
            if (probe.Status is IPStatus.TtlExpired or IPStatus.Success)
                return null;

            if (IsUnreachable(probe.Status))
                unreachableStatus ??= probe.Status;
        }

        return unreachableStatus;
    }

    private static bool IsUnreachable(IPStatus status)
    {
        return status is IPStatus.DestinationNetworkUnreachable or IPStatus.DestinationHostUnreachable
            or IPStatus.DestinationProtocolUnreachable or IPStatus.DestinationPortUnreachable
            or IPStatus.DestinationUnreachable;
    }
}
