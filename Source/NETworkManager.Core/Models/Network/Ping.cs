using System.Net.NetworkInformation;

namespace NETworkManager.Models.Network;

/// <summary>
///     Helpers for pings. The continuous ping of the Ping Monitor is <see cref="HostMonitor" />.
/// </summary>
public static class Ping
{
    /// <summary>
    ///     Converts the ping time to a string representation (e.g. <c>&lt;1 ms</c>, <c>4 ms</c>), <c>-/-</c> without a
    ///     reply.
    /// </summary>
    /// <param name="status">The IP status of the ping reply.</param>
    /// <param name="time">The round-trip time in milliseconds.</param>
    /// <returns>The formatted time string.</returns>
    public static string TimeToString(IPStatus status, long time)
    {
        if (!HasReply(status))
            return "-/-";

        return time == 0 ? "<1 ms" : $"{time} ms";
    }

    /// <summary>
    ///     Checks if the ping got a reply with a time: from the destination (echo reply) or a router (TTL expired, e.g.
    ///     a hop of the traceroute).
    /// </summary>
    /// <param name="status">The IP status of the ping reply.</param>
    /// <returns><see langword="true" /> if the ping got a reply.</returns>
    public static bool HasReply(IPStatus status)
    {
        return status is IPStatus.Success or IPStatus.TtlExpired;
    }
}
