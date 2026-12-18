using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Ports a host of the history of the Port Scanner was last scanned with (restored when the host is selected from
///     the history), see <see cref="HostHistoryOptions" />.
/// </summary>
public class PortScannerHostHistoryInfo : IHostHistoryEntry
{
    /// <summary>
    ///     Creates an empty entry (serializer).
    /// </summary>
    public PortScannerHostHistoryInfo()
    {
    }

    /// <summary>
    ///     Creates an entry.
    /// </summary>
    /// <param name="host">Host as in the history.</param>
    /// <param name="ports">Ports input as entered (ports, port ranges and port profiles, e.g. "Webserver; 8080").</param>
    public PortScannerHostHistoryInfo(string host, string ports)
    {
        Host = host;
        Ports = ports;
    }

    /// <inheritdoc />
    public string Host { get; set; }

    /// <summary>
    ///     Ports input as entered (ports, port ranges and port profiles, e.g. "Webserver; 8080").
    /// </summary>
    public string Ports { get; set; }
}
