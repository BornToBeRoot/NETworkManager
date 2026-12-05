using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Resolves the target of the Ping Monitor run command ("ping &lt;hosts | URL&gt; [port | port profile]
///     [icmp | tcp | http | https]") to the protocol, the input and the port of the Ping Monitor.
/// </summary>
/// <remarks>
///     Without a type the protocol follows from the input: http(s) URLs = HTTP(S), a port = TCP, otherwise ICMP. A type
///     sets it: <c>icmp</c> / <c>tcp</c> check the hosts of URLs (e.g. a pasted link), <c>http</c> / <c>https</c> make
///     URLs of hosts (with the port, e.g. "proxmox-01 https 8006" = "https://proxmox-01:8006"). The types are matched
///     before port profiles, so the port profiles "HTTP" / "HTTPS" are a type in the run command.
/// </remarks>
public static class PingMonitorTarget
{
    /// <summary>
    ///     Types (protocols) of the run command.
    /// </summary>
    public static IReadOnlyList<string> Types { get; } = ["icmp", "tcp", "http", "https"];

    /// <summary>
    ///     Resolves the target of the run command.
    /// </summary>
    /// <param name="target">Target as typed (hosts and / or URLs).</param>
    /// <param name="port">Port or port profile, null if none.</param>
    /// <param name="type">Type (see <see cref="Types" />), null if none.</param>
    /// <param name="portProfiles">Port profiles of the Ping Monitor.</param>
    /// <param name="result">Protocol, input (hosts or URLs) and port (TCP), null on an error.</param>
    /// <returns>Error, <see cref="PingMonitorTargetError.None" /> if resolved.</returns>
    public static PingMonitorTargetError TryResolve(string target, string port, string type,
        IEnumerable<PingMonitorPortProfileInfo> portProfiles, out PingMonitorTargetResult result)
    {
        result = null;

        switch (type?.ToLowerInvariant())
        {
            case null:
                if (HttpUrlHelper.ContainsHttpUrl(target))
                {
                    // One protocol per command: hosts and URLs can't be mixed without a type. An http(s) URL that is
                    // not valid (e.g. with credentials) is refused, not checked as its host.
                    if (!HttpUrlHelper.TryParseList(target, out _))
                        return HttpUrlHelper.SplitEntries(target).TrueForAll(HttpUrlHelper.HasHttpScheme)
                            ? PingMonitorTargetError.InvalidUrl
                            : PingMonitorTargetError.MixedHostsAndUrls;

                    if (port != null)
                        return PingMonitorTargetError.PortIsPartOfUrl;

                    result = new PingMonitorTargetResult(HostMonitorMethod.HTTP, target, null);

                    return PingMonitorTargetError.None;
                }

                // Another scheme (e.g. "ssh://server-01"): its host
                result = port == null
                    ? new PingMonitorTargetResult(HostMonitorMethod.ICMP, ToHosts(target), null)
                    : new PingMonitorTargetResult(HostMonitorMethod.TCP, ToHosts(target), port);

                return PingMonitorTargetError.None;

            case "icmp":
                if (port != null)
                    return PingMonitorTargetError.IcmpHasNoPort;

                result = new PingMonitorTargetResult(HostMonitorMethod.ICMP, ToHosts(target), null);

                return PingMonitorTargetError.None;

            case "tcp":
                // Without a port: the port of the URL(s), if they all have the same
                var tcpPort = port;

                if (tcpPort == null && HttpUrlHelper.TryParseList(target, out var urls) &&
                    urls.Select(x => x.Port).Distinct().Count() == 1)
                    tcpPort = urls[0].Port.ToString(CultureInfo.InvariantCulture);

                if (tcpPort == null)
                    return PingMonitorTargetError.MissingPort;

                result = new PingMonitorTargetResult(HostMonitorMethod.TCP, ToHosts(target), tcpPort);

                return PingMonitorTargetError.None;

            case "http" or "https":
                return TryResolveHttp(target, port, type.ToLowerInvariant(), portProfiles, out result);

            default:
                return PingMonitorTargetError.UnknownType;
        }
    }

    /// <summary>
    ///     Converts every URL of the target to its host, every other entry is kept. Split like the URLs of the input
    ///     (<see cref="HttpUrlHelper.SplitEntries" />): only a "key=value" part belongs to the URL before it (e.g.
    ///     ";jsessionid=1"), a host after a URL with a path is an entry of its own (the paste conversion joins it into the
    ///     URL, which would drop the host).
    /// </summary>
    private static string ToHosts(string target)
    {
        return string.Join("; ", HttpUrlHelper.SplitEntries(target)
            .Select(x => InputConverter.TryGetHostFromUrl(x, out var host) ? host : x));
    }

    /// <summary>
    ///     Hosts become URLs with the scheme of the type (and the port, the default port of the scheme is left out), URLs
    ///     get the scheme of the type (path and an explicit port are kept), the URL of another scheme (e.g.
    ///     "ssh://server-01") its host.
    /// </summary>
    private static PingMonitorTargetError TryResolveHttp(string target, string port, string scheme,
        IEnumerable<PingMonitorPortProfileInfo> portProfiles, out PingMonitorTargetResult result)
    {
        result = null;

        var urlPort = 0;

        if (port != null && !PingMonitorPortProfile.TryResolvePort(port, portProfiles, out urlPort))
            return PingMonitorTargetError.InvalidPort;

        var defaultPort = scheme == "https" ? 443 : 80;
        var entries = new List<string>();

        foreach (var entry in HttpUrlHelper.SplitEntries(target))
        {
            if (HttpUrlHelper.TryParse(entry, out var url))
            {
                // The port of a URL is part of it
                if (port != null)
                    return PingMonitorTargetError.PortIsPartOfUrl;

                // The typed scheme ("https://borntoberoot.net/health http" = "http://borntoberoot.net/health")
                entries.Add(url.Scheme == scheme ? entry : scheme + entry[entry.IndexOf("://", StringComparison.Ordinal)..]);

                continue;
            }

            // An http(s) URL that is not valid (e.g. with credentials): refused, not another URL of its host
            if (HttpUrlHelper.HasHttpScheme(entry))
                return PingMonitorTargetError.InvalidUrl;

            // Another scheme: its host
            var host = InputConverter.TryGetHostFromUrl(entry, out var urlHost) ? urlHost : entry;

            // A range, subnet or exclusion can't be a URL; anything else that is no host (e.g. "server:8006") is invalid
            if (HostRangeHelper.IsExclusion(host))
                return PingMonitorTargetError.HostCantBeUrl;

            switch (HostRangeHelper.Parse(host).Kind)
            {
                case HostRangeInputKind.IPAddress or HostRangeInputKind.Hostname:
                    break;
                case HostRangeInputKind.Invalid:
                    return PingMonitorTargetError.InvalidHost;
                default:
                    return PingMonitorTargetError.HostCantBeUrl;
            }

            entries.Add(port == null || urlPort == defaultPort
                ? $"{scheme}://{HttpUrlHelper.FormatHost(host)}"
                : $"{scheme}://{HttpUrlHelper.FormatHost(host)}:{urlPort}");
        }

        if (entries.Count == 0)
            return PingMonitorTargetError.HostCantBeUrl;

        result = new PingMonitorTargetResult(HostMonitorMethod.HTTP, string.Join("; ", entries), null);

        return PingMonitorTargetError.None;
    }
}
