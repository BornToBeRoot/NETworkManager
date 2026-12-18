using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Protocol and port a host of the history of the Ping Monitor was last added with (restored when the host is
///     selected from the history), see <see cref="HostHistoryOptions" />.
/// </summary>
public class PingMonitorHostHistoryInfo : IHostHistoryEntry
{
    /// <summary>
    ///     Creates an empty entry (serializer).
    /// </summary>
    public PingMonitorHostHistoryInfo()
    {
    }

    /// <summary>
    ///     Creates an entry.
    /// </summary>
    /// <param name="host">Host as in the history.</param>
    /// <param name="method">Protocol of the checks.</param>
    /// <param name="port">Port input of a TCP check as entered ("443", "443/tcp" or a port profile), null for ICMP.</param>
    public PingMonitorHostHistoryInfo(string host, HostMonitorMethod method, string port)
    {
        Host = host;
        Method = method;
        Port = port;
    }

    /// <inheritdoc />
    public string Host { get; set; }

    /// <summary>
    ///     Protocol of the checks.
    /// </summary>
    public HostMonitorMethod Method { get; set; }

    /// <summary>
    ///     Port input of a TCP check as entered ("443", "443/tcp" or the name of a port profile), null for ICMP.
    /// </summary>
    public string Port { get; set; }
}
