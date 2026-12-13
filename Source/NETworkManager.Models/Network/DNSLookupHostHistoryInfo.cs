using DnsClient;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     DNS server and type a host of the history of the DNS Lookup was last looked up with (restored when the host is
///     selected from the history), see <see cref="HostHistoryOptions" />.
/// </summary>
public class DNSLookupHostHistoryInfo : IHostHistoryEntry
{
    /// <summary>
    ///     Creates an empty entry (serializer).
    /// </summary>
    public DNSLookupHostHistoryInfo()
    {
    }

    /// <summary>
    ///     Creates an entry.
    /// </summary>
    /// <param name="host">Host as in the history.</param>
    /// <param name="dnsServer">DNS server input as entered (e.g. "Cloudflare; 9.9.9.9").</param>
    /// <param name="queryType">Type of the lookup.</param>
    public DNSLookupHostHistoryInfo(string host, string dnsServer, QueryType queryType)
    {
        Host = host;
        DNSServer = dnsServer;
        QueryType = queryType;
    }

    /// <inheritdoc />
    public string Host { get; set; }

    /// <summary>
    ///     DNS server input as entered (names of DNS servers and / or DNS servers, separated by ";").
    /// </summary>
    public string DNSServer { get; set; }

    /// <summary>
    ///     Type of the lookup.
    /// </summary>
    public QueryType QueryType { get; set; }
}
