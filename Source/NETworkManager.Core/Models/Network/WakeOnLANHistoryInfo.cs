using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Broadcast address a MAC address of the history of Wake on LAN was last used with (restored when the MAC address is
///     selected from the history), see <see cref="HostHistoryOptions" />.
/// </summary>
public class WakeOnLANHistoryInfo : IHostHistoryEntry
{
    /// <summary>
    ///     Creates an empty entry (serializer).
    /// </summary>
    public WakeOnLANHistoryInfo()
    {
    }

    /// <summary>
    ///     Creates an entry.
    /// </summary>
    /// <param name="macAddress">MAC address as in the history.</param>
    /// <param name="broadcast">Broadcast address (e.g. "192.168.1.255").</param>
    public WakeOnLANHistoryInfo(string macAddress, string broadcast)
    {
        Host = macAddress;
        Broadcast = broadcast;
    }

    /// <summary>
    ///     MAC address as in the history.
    /// </summary>
    public string Host { get; set; }

    /// <summary>
    ///     Broadcast address (e.g. "192.168.1.255").
    /// </summary>
    public string Broadcast { get; set; }
}
