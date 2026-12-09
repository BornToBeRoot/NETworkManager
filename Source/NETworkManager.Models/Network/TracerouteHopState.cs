namespace NETworkManager.Models.Network;

/// <summary>
///     State of a hop in the continuous mode of the traceroute, see <see cref="TracerouteMonitorHelper.GetHopState" />.
/// </summary>
public enum TracerouteHopState
{
    /// <summary>
    ///     No ping sent yet.
    /// </summary>
    None,

    /// <summary>
    ///     No ping lost.
    /// </summary>
    Ok,

    /// <summary>
    ///     Pings are lost and the loss continues to the following hops (or it is the last hop): a problem of the path.
    /// </summary>
    Loss,

    /// <summary>
    ///     Pings are lost, but a following hop lost fewer: the router limits its ICMP replies (control plane), the traffic
    ///     is forwarded. Not a problem of the path.
    /// </summary>
    RateLimited,

    /// <summary>
    ///     The router never answers, but a following hop does: it doesn't send ICMP replies. Not a problem of the path.
    /// </summary>
    NoReply,

    /// <summary>
    ///     No ping was answered by this hop or any following hop (e.g. the destination is down).
    /// </summary>
    Down,

    /// <summary>
    ///     The hop answers, but only with an error (e.g. destination unreachable, a firewall that rejects the pings): the
    ///     path ends here. Counted as lost (no round-trip time).
    /// </summary>
    Unreachable
}
