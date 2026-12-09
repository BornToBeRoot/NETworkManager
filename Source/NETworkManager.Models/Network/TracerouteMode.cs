namespace NETworkManager.Models.Network;

/// <summary>
///     Mode of the traceroute.
/// </summary>
public enum TracerouteMode
{
    /// <summary>
    ///     Traces the route once (3 probes per hop, hop by hop, like tracert).
    /// </summary>
    Trace,

    /// <summary>
    ///     Discovers the route and pings all hops continuously until it is stopped (like mtr): packet loss and latency
    ///     per hop.
    /// </summary>
    Continuous
}
