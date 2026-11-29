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
    /// <remarks>
    ///     With further check methods (e.g. TCP, HTTP), the method and its port / URL become part of the key.
    /// </remarks>
    /// <param name="hosts">Hosts to add.</param>
    /// <param name="monitoredIPAddresses">IP addresses already monitored in the group.</param>
    /// <returns>Hosts to add and hosts that are already monitored, in the order of <paramref name="hosts" />.</returns>
    public static (List<(IPAddress ipAddress, string hostname)> hostsToAdd,
        List<(IPAddress ipAddress, string hostname)> alreadyMonitored) SplitAlreadyMonitored(
            IEnumerable<(IPAddress ipAddress, string hostname)> hosts, IEnumerable<IPAddress> monitoredIPAddresses)
    {
        var monitored = monitoredIPAddresses.ToHashSet();

        var hostsToAdd = new List<(IPAddress ipAddress, string hostname)>();
        var alreadyMonitored = new List<(IPAddress ipAddress, string hostname)>();

        foreach (var host in hosts)
            (monitored.Contains(host.ipAddress) ? alreadyMonitored : hostsToAdd).Add(host);

        return (hostsToAdd, alreadyMonitored);
    }
}
