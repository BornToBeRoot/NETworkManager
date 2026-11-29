using System.Collections.Generic;
using System.Linq;
using System.Net;

namespace NETworkManager.Models.Network;

/// <summary>
///     Helpers for the hosts of the Ping Monitor.
/// </summary>
public static class PingMonitorHostHelper
{
    /// <summary>
    ///     Splits the hosts to add into the new hosts and the hosts that are already monitored (same IP address, in the
    ///     group they are added to). Several entries of the input for the same IP address (e.g. different hostnames, see
    ///     <see cref="HostRangeHelper.ResolveAsync" />) are kept.
    /// </summary>
    /// <param name="hosts">Hosts to add.</param>
    /// <param name="monitoredIPAddresses">IP addresses already monitored in the group.</param>
    /// <returns>Hosts to add and hosts that are already monitored, in the order of <paramref name="hosts" />.</returns>
    public static (List<(IPAddress ipAddress, string hostname)> hostsToAdd,
        List<(IPAddress ipAddress, string hostname)> alreadyMonitored) SplitAlreadyMonitored(
            IEnumerable<(IPAddress ipAddress, string hostname)> hosts, IEnumerable<IPAddress> monitoredIPAddresses)
    {
        var (hostsToAdd, alreadyMonitored) =
            SplitAlreadyMonitored(hosts, [0], monitoredIPAddresses.Select(x => (x, 0)));

        return (hostsToAdd.Select(x => x.host).ToList(), alreadyMonitored.Select(x => x.host).ToList());
    }

    /// <summary>
    ///     Splits the hosts and ports to add (every host with every port, e.g. "Webserver" = 80 and 443 are two hosts
    ///     per IP address) into the new ones and the ones that are already monitored with the same method in the group
    ///     (key: IP address and port; port 0 for ICMP). Several entries of the input for the same IP address are kept.
    /// </summary>
    /// <param name="hosts">Hosts to add.</param>
    /// <param name="ports">Ports of the TCP checks, [0] for ICMP.</param>
    /// <param name="monitored">IP addresses and ports already monitored with the method in the group.</param>
    /// <returns>Hosts and ports to add and already monitored, by host (in the order of <paramref name="hosts" />), then
    ///     by port (in the order of <paramref name="ports" />).</returns>
    public static (List<((IPAddress ipAddress, string hostname) host, int port)> hostsToAdd,
        List<((IPAddress ipAddress, string hostname) host, int port)> alreadyMonitored) SplitAlreadyMonitored(
            IEnumerable<(IPAddress ipAddress, string hostname)> hosts, IReadOnlyList<int> ports,
            IEnumerable<(IPAddress ipAddress, int port)> monitored)
    {
        var monitoredSet = monitored.ToHashSet();

        var hostsToAdd = new List<((IPAddress ipAddress, string hostname) host, int port)>();
        var alreadyMonitored = new List<((IPAddress ipAddress, string hostname) host, int port)>();

        foreach (var host in hosts)
        foreach (var port in ports)
            (monitoredSet.Contains((host.ipAddress, port)) ? alreadyMonitored : hostsToAdd).Add((host, port));

        return (hostsToAdd, alreadyMonitored);
    }
}
