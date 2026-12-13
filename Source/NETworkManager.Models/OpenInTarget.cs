using System.Collections.Generic;
using NETworkManager.Models.Network;

namespace NETworkManager.Models;

/// <summary>
///     Value of an <see cref="OpenInTarget" /> that an entry of the "Open in" menu passes to a tool.
/// </summary>
public enum OpenInValue
{
    /// <summary>
    ///     The host: the hostname, otherwise the IP address (the URL for the Web Console).
    /// </summary>
    Host,

    /// <summary>
    ///     The IP address (e.g. a PTR lookup in the DNS Lookup).
    /// </summary>
    IPAddress,

    /// <summary>
    ///     The hostname.
    /// </summary>
    Hostname,

    /// <summary>
    ///     The AS number (RDAP).
    /// </summary>
    ASN
}

/// <summary>
///     Host of a result (row) that can be opened in another tool ("Open in" context menu). The tool only sets what it
///     knows, the menu decides which value a tool gets (<see cref="GetValue" />) and disables entries without a value.
/// </summary>
public sealed record OpenInTarget
{
    /// <summary>
    ///     Tools of the "Open in" menu in the order shown: network tools, then the remote tools (after a separator).
    /// </summary>
    public static IReadOnlyList<ApplicationName> Applications { get; } =
    [
        ApplicationName.IPScanner, ApplicationName.PortScanner, ApplicationName.PingMonitor,
        ApplicationName.Traceroute, ApplicationName.DNSLookup, ApplicationName.RDAP, ApplicationName.IPGeolocation,
        ApplicationName.SNMP,
        ApplicationName.RemoteDesktop, ApplicationName.PowerShell, ApplicationName.PuTTY, ApplicationName.TigerVNC,
        ApplicationName.WebConsole
    ];

    /// <summary>
    ///     First remote tool (a separator is shown before it).
    /// </summary>
    public const ApplicationName FirstRemoteApplication = ApplicationName.RemoteDesktop;

    /// <summary>
    ///     IP address (as text, e.g. "10.0.0.1").
    /// </summary>
    public string IPAddress { get; init; }

    /// <summary>
    ///     DNS hostname (e.g. "server01.borntoberoot.net"), may end with a dot.
    /// </summary>
    public string Hostname { get; init; }

    /// <summary>
    ///     AS number (e.g. "AS15169"), only shown in the RDAP menu if set.
    /// </summary>
    public string ASN { get; init; }

    /// <summary>
    ///     Port of the result, passed to the Port Scanner.
    /// </summary>
    public int? Port { get; init; }

    /// <summary>
    ///     URL for the Web Console (e.g. "https://server01/"). The Web Console is disabled without it.
    /// </summary>
    public string Url { get; init; }

    /// <summary>
    ///     Checks if a tool is shown in the "Open in" menu of a tool: all tools except the tool itself. The DNS Lookup
    ///     is shown in the DNS Lookup too (e.g. to look up the target of a CNAME record).
    /// </summary>
    /// <param name="application">Tool of the menu entry.</param>
    /// <param name="source">Tool that shows the menu.</param>
    /// <returns>True if the tool is shown.</returns>
    public static bool IsShown(ApplicationName application, ApplicationName source)
    {
        return application != source || application == ApplicationName.DNSLookup;
    }

    /// <summary>
    ///     Gets the values a tool offers in the menu: the DNS Lookup and RDAP a submenu with the IP address and the
    ///     hostname (RDAP also the AS number), all other tools the host.
    /// </summary>
    /// <param name="application">Tool of the menu entry.</param>
    /// <returns>Values of the tool.</returns>
    public static IReadOnlyList<OpenInValue> GetValues(ApplicationName application)
    {
        return application switch
        {
            ApplicationName.DNSLookup => [OpenInValue.IPAddress, OpenInValue.Hostname],
            ApplicationName.RDAP => [OpenInValue.IPAddress, OpenInValue.Hostname, OpenInValue.ASN],
            _ => [OpenInValue.Host]
        };
    }

    /// <summary>
    ///     Gets the target that a tool gets for a value: the IP address, the hostname or the AS number, for the host the
    ///     hostname, otherwise the IP address (the Web Console its URL).
    /// </summary>
    /// <param name="application">Tool to open.</param>
    /// <param name="value">Value of the menu entry.</param>
    /// <returns>Target, null if the result has no such value (the entry is disabled).</returns>
    public string GetValue(ApplicationName application, OpenInValue value)
    {
        var target = value switch
        {
            OpenInValue.IPAddress => IPAddress,
            // RDAP queries the registered domain, a single label (e.g. NetBIOS) has none
            OpenInValue.Hostname when application == ApplicationName.RDAP &&
                                      Hostname?.Trim('.').Contains('.') != true => null,
            OpenInValue.Hostname => Hostname,
            OpenInValue.ASN => ASN,
            _ when application == ApplicationName.WebConsole => Url,
            _ => !string.IsNullOrEmpty(Hostname) ? Hostname : IPAddress
        };

        return string.IsNullOrEmpty(target) ? null : target;
    }

    /// <summary>
    ///     Creates the target of a host name or an IP address (e.g. the target of a DNS record): the Web Console uses
    ///     https.
    /// </summary>
    /// <param name="host">IP address or hostname.</param>
    /// <returns>Target, null without a host.</returns>
    public static OpenInTarget FromHost(string host)
    {
        if (string.IsNullOrWhiteSpace(host))
            return null;

        var isIPAddress = System.Net.IPAddress.TryParse(host, out _);

        return new OpenInTarget
        {
            IPAddress = isIPAddress ? host : null,
            Hostname = isIPAddress ? null : host,
            Url = WebConsoleUrlHelper.CreateUrl(host, 443)
        };
    }
}
