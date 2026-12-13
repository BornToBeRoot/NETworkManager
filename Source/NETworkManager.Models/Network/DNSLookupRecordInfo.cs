namespace NETworkManager.Models.Network;

/// <summary>
///     Class containing information about a DNS lookup record.
/// </summary>
public class DNSLookupRecordInfo
{
    /// <summary>
    ///     Creates a new instance of <see cref="DNSLookupRecordInfo" /> with the specified parameters.
    /// </summary>
    /// <param name="domainName">Domain name of the record.</param>
    /// <param name="ttl">Time to live (TTL) of the record.</param>
    /// <param name="recordClass">Class of the record.</param>
    /// <param name="recordType">Type of the record.</param>
    /// <param name="result">Result of the record. (IP address, hostname, text, etc.)</param>
    /// <param name="nameServerIPAddress">IP address of the name server that provided the result.</param>
    /// <param name="nameServerHostName">Hostname of the name server that provided the result.</param>
    /// <param name="nameServerPort">Port of the name server that provided the result.</param>
    public DNSLookupRecordInfo(string domainName, int ttl, string recordClass, string recordType, string result,
        string nameServerIPAddress, string nameServerHostName, int nameServerPort)
    {
        DomainName = domainName;
        TTL = ttl;
        RecordClass = recordClass;
        RecordType = recordType;
        Result = result;
        NameServerIPAddress = nameServerIPAddress;
        NameServerPort = nameServerPort;
        NameServerHostName = nameServerHostName;
    }

    /// <summary>
    ///     Domain name of the record.
    /// </summary>
    public string DomainName { get; set; }

    /// <summary>
    ///     Time to live (TTL) of the record.
    /// </summary>
    public int TTL { get; set; }

    /// <summary>
    ///     Class of the record.
    /// </summary>
    public string RecordClass { get; set; }

    /// <summary>
    ///     Type of the record.
    /// </summary>
    public string RecordType { get; set; }

    /// <summary>
    ///     Result of the record. (IP address, hostname, text, etc.)
    /// </summary>
    public string Result { get; set; }

    /// <summary>
    ///     IP address of the name server that provided the result.
    /// </summary>
    public string NameServerIPAddress { get; set; }

    /// <summary>
    ///     Port of the name server that provided the result.
    /// </summary>
    public int NameServerPort { get; set; }

    /// <summary>
    ///     Hostname of the name server that provided the result.
    /// </summary>
    public string NameServerHostName { get; set; }

    /// <summary>
    ///     DNS server as entered with its port (e.g. "dns.google:53"), null if it was entered as IP address (or the DNS
    ///     servers of Windows are used). A hostname may resolve to another IP address with every lookup, the lookups are
    ///     compared by it (see <see cref="DNSLookupResultComparer" />).
    /// </summary>
    public string NameServerInput { get; set; }

    /// <summary>
    ///     Query (host) the record was received for, e.g. "www.example.com" for its CNAME and the A record of the target.
    /// </summary>
    public string Query { get; init; }

    /// <summary>
    ///     Position of the DNS server in the input (order of the groups).
    /// </summary>
    public int ServerIndex { get; init; }

    /// <summary>
    ///     Position of the query in the host input (order of the queries of a DNS server).
    /// </summary>
    public int QueryIndex { get; init; }

    /// <summary>
    ///     Group of the query in the result (the same query of another DNS server is another group).
    /// </summary>
    public string QueryGroup => $"{ServerIndex}:{QueryIndex}";

    /// <summary>
    ///     Position of the record in the answer of the DNS server (e.g. a CNAME before the address it points to).
    /// </summary>
    public int RecordIndex { get; init; }

    /// <summary>
    ///     Response of the DNS server the record is part of (status, response code and time of the query).
    /// </summary>
    public DNSLookupResponseInfo Response { get; init; }

    /// <summary>
    ///     Change since the previous lookup of the same input (see <see cref="DNSLookupResultComparer" />).
    /// </summary>
    public DNSLookupRecordChange Change { get; set; }

    /// <summary>
    ///     False for the row of a query without records (e.g. NXDOMAIN, timeout): only the query and its response.
    /// </summary>
    public bool IsRecord => RecordType != null;

    /// <summary>
    ///     Host the record points to (e.g. the address of an A record, the exchange of an MX record) for the "Open in"
    ///     menu, null for other records (e.g. TXT).
    /// </summary>
    public OpenInTarget OpenInTarget => OpenInTarget.FromHost(DNSLookup.GetRecordTarget(RecordType, Result));

    /// <summary>
    ///     Hostname (if available) or/and IP address with port of the name server that provided the result.
    /// </summary>
    public string NameServerAsString => string.IsNullOrEmpty(NameServerHostName)
        ? $"{NameServerIPAddress}:{NameServerPort}"
        : $"{NameServerHostName.TrimEnd('.')} # {NameServerIPAddress}:{NameServerPort}";
}