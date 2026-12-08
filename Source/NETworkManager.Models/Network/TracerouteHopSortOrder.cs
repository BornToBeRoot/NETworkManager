namespace NETworkManager.Models.Network;

/// <summary>
///     Sort order of the hop list of the Traceroute. The statistics (continuous mode) are sorted descending, the worst
///     hop first.
/// </summary>
public enum TracerouteHopSortOrder
{
    /// <summary>
    ///     Order of the route (default).
    /// </summary>
    Hop,

    /// <summary>
    ///     Packet loss, the highest first.
    /// </summary>
    PacketLoss,

    /// <summary>
    ///     Average round-trip time, the highest first.
    /// </summary>
    Average,

    /// <summary>
    ///     Highest round-trip time (worst), the highest first.
    /// </summary>
    Worst,

    /// <summary>
    ///     Jitter, the highest first.
    /// </summary>
    Jitter
}
