using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using NETworkManager.Utilities;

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

    /// <summary>
    ///     Converts the input of the Ping Monitor when the protocol is switched: hosts become URLs for HTTP(S)
    ///     ("server-01" -> "https://server-01", a TCP port 80 -> "http://", another TCP port is not used), URLs
    ///     become their hosts for ICMP / TCP (TCP: the port of the URLs, if they all have the same). Only if every entry
    ///     converts: ranges, subnets and exclusions can't be URLs, the input is kept (the validation shows the error).
    /// </summary>
    /// <param name="input">Input of the Ping Monitor.</param>
    /// <param name="from">Protocol before the switch.</param>
    /// <param name="to">Protocol after the switch.</param>
    /// <param name="tcpPort">Port of the TCP checks (switch from TCP), null if none.</param>
    /// <param name="converted">Converted input, null if it is kept.</param>
    /// <param name="port">Port for the TCP checks (switch from HTTP(S) to TCP), null if it is kept.</param>
    /// <returns>True if the input was converted.</returns>
    public static bool TryConvertInput(string input, HostMonitorMethod from, HostMonitorMethod to, int? tcpPort,
        out string converted, out int? port)
    {
        converted = null;
        port = null;

        if (string.IsNullOrWhiteSpace(input) || from == to)
            return false;

        if (to == HostMonitorMethod.HTTP)
        {
            var entries = HostRangeHelper.CreateListFromInput(input).ToList();

            if (entries.Count == 0 || entries.Any(x => HostRangeHelper.IsExclusion(x) ||
                                                       HostRangeHelper.Parse(x).Kind is not (HostRangeInputKind.IPAddress
                                                           or HostRangeInputKind.Hostname)))
                return false;

            // TCP 80: http, otherwise https without the port (e.g. 22/tcp of SSH is no web server)
            converted = string.Join("; ",
                entries.Select(x => HttpUrlHelper.FromHost(x, from == HostMonitorMethod.TCP && tcpPort == 80 ? 80 : null)));

            return true;
        }

        if (from != HostMonitorMethod.HTTP || !HttpUrlHelper.TryParseList(input, out var urls))
            return false;

        var hosts = new List<string>();

        foreach (var url in urls)
        {
            if (!InputConverter.TryGetHostFromUrl(url.OriginalString, out var host))
                return false;

            if (!hosts.Contains(host, StringComparer.OrdinalIgnoreCase))
                hosts.Add(host);
        }

        converted = string.Join("; ", hosts);

        if (to == HostMonitorMethod.TCP && urls.Select(x => x.Port).Distinct().Count() == 1)
            port = urls[0].Port;

        return true;
    }

    /// <summary>
    ///     Splits the URLs of HTTP checks to add into the new ones and the ones that are already monitored in the group
    ///     (key: the normalized URL, see <see cref="HttpUrlHelper.GetKey" /> - not the IP address, several web sites can
    ///     share one). A URL that is in the input more than once is added once.
    /// </summary>
    /// <param name="urls">URLs to add.</param>
    /// <param name="monitored">URLs already monitored with HTTP in the group.</param>
    /// <returns>URLs to add and URLs already monitored, in the order of <paramref name="urls" />.</returns>
    public static (List<Uri> urlsToAdd, List<Uri> alreadyMonitored) SplitAlreadyMonitored(IEnumerable<Uri> urls,
        IEnumerable<Uri> monitored)
    {
        var monitoredSet = monitored.Select(HttpUrlHelper.GetKey).ToHashSet();
        var added = new HashSet<string>();

        var urlsToAdd = new List<Uri>();
        var alreadyMonitored = new List<Uri>();

        foreach (var url in urls)
        {
            var key = HttpUrlHelper.GetKey(url);

            if (monitoredSet.Contains(key))
                alreadyMonitored.Add(url);
            else if (added.Add(key))
                urlsToAdd.Add(url);
        }

        return (urlsToAdd, alreadyMonitored);
    }
}
