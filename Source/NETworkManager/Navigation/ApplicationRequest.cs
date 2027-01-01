using System;
using DnsClient;
using NETworkManager.Models;
using NETworkManager.Models.Lookup;
using NETworkManager.Models.Network;
using NETworkManager.Models.RDAP;
using NETworkManager.Profiles;

namespace NETworkManager.Navigation;

/// <summary>
///     Request to open an application (tool), optionally with a target or a profile, e.g. from the run command or from
///     another tool ("Open in ..."). Applications that support more options have a derived request.
/// </summary>
/// <param name="Application">Application to open.</param>
public record ApplicationRequest(ApplicationName Application)
{
    /// <summary>
    ///     Target of the application, e.g. host(s), IP range, query or URL. If null (and no <see cref="Profile" /> is set),
    ///     the application is only opened.
    /// </summary>
    public string Target { get; init; }

    /// <summary>
    ///     Profile to run in the application with its settings. <see cref="Target" /> is ignored if set.
    /// </summary>
    public ProfileInfo Profile { get; init; }

    /// <summary>
    ///     Starts the application with the target or profile (e.g. the scan). If false, the input is only filled in, so
    ///     the options can be adjusted before starting. Remote tools always open the connect dialog (target) or connect
    ///     (profile).
    /// </summary>
    public bool Start { get; init; } = true;
}

/// <summary>
///     Request to open the DNS Lookup.
/// </summary>
public sealed record DNSLookupRequest() : ApplicationRequest(ApplicationName.DNSLookup)
{
    /// <summary>
    ///     DNS server(s) to use (e.g. "1.1.1.1"). If null, the DNS server selected in the application is used.
    /// </summary>
    public string DNSServer { get; init; }

    /// <summary>
    ///     Query type. If null, the query type selected in the application is used.
    /// </summary>
    public QueryType? QueryType { get; init; }
}

/// <summary>
///     Request to open the Terminal: a remote console (target) or a local console (without a target).
/// </summary>
public sealed record TerminalRequest() : ApplicationRequest(ApplicationName.Terminal)
{
    /// <summary>
    ///     Name of the console to use. If null, the default console is used.
    /// </summary>
    public string Console { get; init; }
}

/// <summary>
///     Request to open the Port Scanner.
/// </summary>
public sealed record PortScannerRequest() : ApplicationRequest(ApplicationName.PortScanner)
{
    /// <summary>
    ///     Ports to scan (e.g. "22;80;443" or "1-1024"). If null, the ports of the application are used.
    /// </summary>
    public string Ports { get; init; }
}

/// <summary>
///     Request to open Wake on LAN.
/// </summary>
public sealed record WakeOnLANRequest() : ApplicationRequest(ApplicationName.WakeOnLAN)
{
    /// <summary>
    ///     Broadcast address. If null, the broadcast address of the application is used. Empty if the network of the
    ///     computer isn't known: the MAC address is only filled in.
    /// </summary>
    public string Broadcast { get; init; }
}

/// <summary>
///     Request to open the mDNS Discovery tool.
/// </summary>
public sealed record MDNSDiscoveryRequest() : ApplicationRequest(ApplicationName.MDNSDiscovery)
{
    /// <summary>
    ///     Duration of the browse in seconds (one of <see cref="MDNSBrowser.Durations" />, 0 = until stopped). If null,
    ///     the duration selected in the tool is used.
    /// </summary>
    public int? Duration { get; init; }
}

/// <summary>
///     Request to open RDAP.
/// </summary>
public sealed record RDAPRequest() : ApplicationRequest(ApplicationName.RDAP)
{
    /// <summary>
    ///     Query type. If null, the type is detected from the query (<see cref="RDAPQueryType.Auto" />).
    /// </summary>
    public RDAPQueryType? QueryType { get; init; }
}

/// <summary>
///     Request to open the Subnet Calculator in a new tab. <see cref="ApplicationRequest.Target" /> is the subnet, which
///     is calculated (or subnetted / combined with <see cref="NewSubnetmask" /> / <see cref="Subnet2" />).
/// </summary>
public sealed record SubnetCalculatorRequest() : ApplicationRequest(ApplicationName.SubnetCalculator)
{
    /// <summary>
    ///     New subnet mask or CIDR (e.g. "/26") to split the subnet into (Subnetting).
    /// </summary>
    public string NewSubnetmask { get; init; }

    /// <summary>
    ///     Second subnet to calculate the supernet with (Supernetting).
    /// </summary>
    public string Subnet2 { get; init; }
}

/// <summary>
///     Request to open the Lookup. Without a <see cref="ApplicationRequest.Target" />, only the lookup is shown.
/// </summary>
public sealed record LookupRequest() : ApplicationRequest(ApplicationName.Lookup)
{
    /// <summary>
    ///     Lookup to show (and run with the target).
    /// </summary>
    public LookupType Type { get; init; }
}

/// <summary>
///     Opens the Traceroute with the mode (e.g. "trace 1.1.1.1 continuous"). Without a mode, the mode of the Traceroute
///     (last used) is used. The run command always sets one: without a keyword a single trace ("trace 1.1.1.1").
/// </summary>
public sealed record TracerouteRequest() : ApplicationRequest(ApplicationName.Traceroute)
{
    /// <summary>
    ///     Mode of the traceroute, null for the mode of the Traceroute.
    /// </summary>
    public TracerouteMode? Mode { get; init; }
}

/// <summary>
///     Request to open the Ping Monitor with a TCP check (the run command "ping host 443").
/// </summary>
public sealed record PingMonitorRequest() : ApplicationRequest(ApplicationName.PingMonitor)
{
    /// <summary>
    ///     Port or port profile of a TCP check as entered (e.g. "443", "443/tcp" or "HTTPS"), null for ICMP.
    /// </summary>
    public string Port { get; init; }
}

/// <summary>
///     Request to show a tab of a tool (e.g. the IP Scanner tab that sent a notification). Only the tool is shown if the
///     tab was closed (or is in another window).
/// </summary>
public sealed record ShowTabRequest : ApplicationRequest
{
    /// <summary>
    ///     Creates a request to show a tab.
    /// </summary>
    /// <param name="application">Tool of the tab.</param>
    /// <param name="tabId">Id of the tab (see <c>DragablzTabItem.Id</c>).</param>
    public ShowTabRequest(ApplicationName application, Guid tabId) : base(application)
    {
        TabId = tabId;
    }

    /// <summary>
    ///     Id of the tab to show.
    /// </summary>
    public Guid TabId { get; }
}
