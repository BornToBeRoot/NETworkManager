using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Mode a host of the history of the Traceroute was last traced with (restored when the host is selected from the
///     history), see <see cref="HostHistoryOptions" />.
/// </summary>
public class TracerouteHostHistoryInfo : IHostHistoryEntry
{
    /// <summary>
    ///     Creates an empty entry (serializer).
    /// </summary>
    public TracerouteHostHistoryInfo()
    {
    }

    /// <summary>
    ///     Creates an entry.
    /// </summary>
    /// <param name="host">Host as in the history.</param>
    /// <param name="mode">Mode of the trace.</param>
    public TracerouteHostHistoryInfo(string host, TracerouteMode mode)
    {
        Host = host;
        Mode = mode;
    }

    /// <inheritdoc />
    public string Host { get; set; }

    /// <summary>
    ///     Mode of the trace.
    /// </summary>
    public TracerouteMode Mode { get; set; }
}
