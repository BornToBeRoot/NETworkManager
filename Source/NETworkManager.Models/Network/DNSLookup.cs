using DnsClient;
using DnsClient.Protocol;
using NETworkManager.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace NETworkManager.Models.Network;

public sealed class DNSLookup
{
    #region Constructor

    public DNSLookup(DNSLookupSettings settings, IEnumerable<ServerConnectionInfo> dnsServers = null)
    {
        _settings = settings;

        _servers = GetDnsServer(dnsServers);

        // Get the dns suffix from windows or use custom dns suffix from settings if enabled
        if (_settings.AddDNSSuffix)
        {
            _suffix = _settings.UseCustomDNSSuffix
                ? _settings.CustomDNSSuffix
                : DNSClientHelper.DetectDNSSuffix();

            _addSuffix = !string.IsNullOrEmpty(_suffix);
        }
    }

    #endregion

    #region Variables

    /// <summary>
    ///     Query types that can be used.
    /// </summary>
    public static HashSet<QueryType> QueryTypes =>
    [
        QueryType.A,
        QueryType.AAAA,
        QueryType.ANY,
        QueryType.CAA,
        QueryType.CNAME,
        QueryType.DNSKEY,
        QueryType.DS,
        QueryType.MX,
        QueryType.NAPTR,
        QueryType.NS,
        QueryType.PTR,
        QueryType.SOA,
        QueryType.SRV,
        QueryType.SSHFP,
        QueryType.TLSA,
        QueryType.TXT
    ];

    /// <summary>
    ///     DNS lookup settings to use for the DNS lookup.
    /// </summary>
    private readonly DNSLookupSettings _settings;

    /// <summary>
    ///     List of Windows DNS servers or custom DNS servers from the settings to use for the DNS lookup.
    /// </summary>
    private readonly IEnumerable<IPEndPoint> _servers;

    /// <summary>
    ///     Gets a value indicating whether there is a DNS server to query (Windows may have none configured).
    /// </summary>
    public bool HasServers => _servers.Any();

    /// <summary>
    ///     Indicates whether the DNS suffix should be appended to the hostname.
    /// </summary>
    private readonly bool _addSuffix;

    /// <summary>
    ///     DNS suffix to append to hostname.
    /// </summary>
    private readonly string _suffix;

    #endregion

    #region Events

    /// <summary>
    ///     Raised for every query (host) of every DNS server with its response (records, no records, error code, timeout).
    /// </summary>
    public event EventHandler<DNSLookupResponseReceivedArgs> ResponseReceived;

    private void OnResponseReceived(DNSLookupResponseReceivedArgs e)
    {
        ResponseReceived?.Invoke(this, e);
    }

    public event EventHandler<DNSLookupErrorArgs> LookupError;

    private void OnLookupError(DNSLookupErrorArgs e)
    {
        LookupError?.Invoke(this, e);
    }

    public event EventHandler LookupComplete;

    private void OnLookupComplete()
    {
        LookupComplete?.Invoke(this, EventArgs.Empty);
    }

    #endregion

    #region Methods

    /// <summary>
    ///     Gets the name of a response code as used by DNS tools (RFC 1035 / 2136, e.g. "NXDOMAIN", "SERVFAIL"),
    ///     otherwise its number.
    /// </summary>
    /// <param name="responseCode">Response code of the DNS server.</param>
    /// <returns>Name of the response code.</returns>
    public static string GetResponseCodeName(DnsHeaderResponseCode responseCode)
    {
        return responseCode switch
        {
            DnsHeaderResponseCode.NoError => "NOERROR",
            DnsHeaderResponseCode.FormatError => "FORMERR",
            DnsHeaderResponseCode.ServerFailure => "SERVFAIL",
            DnsHeaderResponseCode.NotExistentDomain => "NXDOMAIN",
            DnsHeaderResponseCode.NotImplemented => "NOTIMP",
            DnsHeaderResponseCode.Refused => "REFUSED",
            DnsHeaderResponseCode.ExistingDomain => "YXDOMAIN",
            DnsHeaderResponseCode.ExistingResourceRecordSet => "YXRRSET",
            DnsHeaderResponseCode.MissingResourceRecordSet => "NXRRSET",
            DnsHeaderResponseCode.NotAuthorized => "NOTAUTH",
            DnsHeaderResponseCode.NotZone => "NOTZONE",
            _ => $"RCODE {(int)responseCode}"
        };
    }

    /// <summary>
    ///     Gets the hosts of an input, separated by ";" (e.g. "server-01; 10.0.0.1"). Empty entries (e.g. a trailing
    ///     ";") are skipped - they would be queried as the root zone ".".
    /// </summary>
    /// <param name="input">Hosts, separated by ";".</param>
    /// <returns>Hosts.</returns>
    public static List<string> GetHosts(string input)
    {
        return [.. (input ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
    }

    /// <summary>
    ///     Gets the query type for hosts without an explicit type (e.g. opened from another tool, a profile without its
    ///     own type): PTR for IP addresses, otherwise the given type. PTR can only be looked up for IP addresses, so
    ///     hostnames get A instead of PTR (e.g. the last used type was PTR).
    /// </summary>
    /// <param name="hosts">Hosts, separated by ";".</param>
    /// <param name="queryType">Type for hostnames (e.g. the selected type).</param>
    /// <returns>Query type.</returns>
    public static QueryType GetAutomaticQueryType(string hosts, QueryType queryType)
    {
        if (IPAddressHelper.AreIPAddresses(hosts))
            return QueryType.PTR;

        return queryType == QueryType.PTR ? QueryType.A : queryType;
    }

    /// <summary>
    ///     Gets the query type of a profile: the type of the profile (if overridden), otherwise PTR for IP addresses,
    ///     otherwise the type of the group (if overridden, only for hostnames - PTR is not used for hostnames), otherwise A.
    /// </summary>
    /// <param name="hosts">Hosts of the profile, separated by ";".</param>
    /// <param name="profileOverride">The profile has its own type.</param>
    /// <param name="profileQueryType">Type of the profile.</param>
    /// <param name="groupOverride">The group of the profile has a type.</param>
    /// <param name="groupQueryType">Type of the group.</param>
    /// <returns>Query type.</returns>
    public static QueryType GetProfileQueryType(string hosts, bool profileOverride, QueryType profileQueryType,
        bool groupOverride, QueryType groupQueryType)
    {
        if (profileOverride)
            return profileQueryType;

        return GetAutomaticQueryType(hosts, groupOverride ? groupQueryType : QueryType.A);
    }

    /// <summary>
    ///     Get the DNS servers from Windows or get custom DNS servers from <see cref="DNSLookupSettings" />.
    /// </summary>
    /// <returns>List of DNS servers as <see cref="IPEndPoint" />.</returns>
    private IEnumerable<IPEndPoint> GetDnsServer(IEnumerable<ServerConnectionInfo> dnsServers = null)
    {
        // Use Windows dns servers
        List<IPEndPoint> servers =
        [
            .. dnsServers == null
                ? NameServer.ResolveNameServers(true, false).Select(dnsServer =>
                    new IPEndPoint(IPAddress.Parse(dnsServer.Address), dnsServer.Port))
                : dnsServers.Select(dnsServer => new IPEndPoint(IPAddress.Parse(dnsServer.Server), dnsServer.Port))

        ];

        return servers;
    }

    /// <summary>
    ///     Append DNS suffix to hostname if not set. IP literals are left unchanged (the Host input
    ///     accepts hostnames and IP addresses alike, for any query type).
    /// </summary>
    /// <param name="hosts">List of hosts</param>
    /// <returns>List of host with DNS suffix</returns>
    private IEnumerable<string> GetHostsWithSuffix(IEnumerable<string> hosts)
    {
        return [.. hosts.Select(host => DNSClientHelper.IsBareHostname(host) ? $"{host}.{_suffix}" : host)];
    }

    /// <summary>
    ///     Maximum number of queries sent to a DNS server at the same time (e.g. many hosts pasted into the input).
    /// </summary>
    private const int MaxConcurrentQueriesPerServer = 16;

    /// <summary>
    ///     Resolve hostname, fqdn or ip address. Runs in the background, <see cref="LookupComplete" /> is raised when
    ///     every DNS server answered, timed out or the lookup was canceled.
    /// </summary>
    /// <param name="hosts">List of hostnames, FQDNs or ip addresses.</param>
    /// <param name="cancellationToken">Cancels the lookup (queries that are running are stopped).</param>
    public void ResolveAsync(IEnumerable<string> hosts, CancellationToken cancellationToken = default)
    {
        var hostList = hosts.ToList();

        Task.Run(async () =>
        {
            try
            {
                await ResolveAsync(hostList, cancellationToken);
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested)
            {
                // Canceled by the user (also if the lookup client wraps the cancellation in its own exception)
            }
            catch (Exception ex)
            {
                // Unexpected error: shown, the lookup ends
                OnLookupError(new DNSLookupErrorArgs(string.Join("; ", hostList), string.Empty, ex.Message));
            }
            finally
            {
                OnLookupComplete();
            }
        }, CancellationToken.None);
    }

    /// <summary>
    ///     Resolves the hosts with every DNS server (see <see cref="ResolveAsync(IEnumerable{string}, CancellationToken)" />).
    /// </summary>
    private async Task ResolveAsync(List<string> hosts, CancellationToken cancellationToken)
    {
        // Append dns suffix to hostname, if the option is set, otherwise copy the list
        var queries = _addSuffix && _settings.QueryType != QueryType.PTR ? GetHostsWithSuffix(hosts).ToList() : hosts;

        // For each dns server (with its position in the input: results are shown in the order of the input, not in
        // the order the queries finish)
        await Parallel.ForEachAsync(_servers.Select((server, index) => (server, index)), cancellationToken,
            async (serverItem, token) =>
        {
            var (dnsServer, serverIndex) = serverItem;

            // Init each dns server once - an error only ends the lookup of this DNS server
            LookupClient lookupClient;

            try
            {
                lookupClient = new LookupClient(new LookupClientOptions(dnsServer)
                {
                    UseTcpOnly = _settings.UseTCPOnly,
                    // Every lookup asks the DNS server (e.g. to see a changed record, measure the response time)
                    UseCache = false,
                    Recursion = _settings.Recursion,
                    Timeout = _settings.Timeout,
                    Retries = _settings.Retries
                });
            }
            catch (Exception ex)
            {
                OnLookupError(new DNSLookupErrorArgs(string.Join("; ", queries), $"{dnsServer}", ex.Message));

                return;
            }

            // Get the dns server hostname for some additional information (optional, without retries: a DNS server
            // that doesn't answer PTR queries, e.g. an authoritative one, delays the results by one timeout at most)
            var dnsServerHostName = string.Empty;

            try
            {
                var reverseLookupClient = new LookupClient(new LookupClientOptions(dnsServer)
                {
                    UseTcpOnly = _settings.UseTCPOnly,
                    UseCache = false,
                    Recursion = _settings.Recursion,
                    Timeout = _settings.Timeout,
                    Retries = 0
                });

                var result = await reverseLookupClient.QueryReverseAsync(dnsServer.Address, token);

                if (!result.HasError)
                {
                    var record = result.Answers.PtrRecords().FirstOrDefault();

                    if (record != null)
                        dnsServerHostName = record.PtrDomainName;
                }
            }
            catch (Exception) when (!token.IsCancellationRequested)
            {
                // ignored
            }

            // For each host
            await Parallel.ForEachAsync(queries.Select((query, index) => (query, index)),
                new ParallelOptions { MaxDegreeOfParallelism = MaxConcurrentQueriesPerServer, CancellationToken = token },
                async (queryItem, queryToken) =>
                {
                    var (query, queryIndex) = queryItem;

                    var queryType = $"{_settings.QueryType}";
                    DNSLookupResponseInfo response;
                    IReadOnlyCollection<DnsResourceRecord> answers = [];

                    // Time until the response, including retries (the lookup client doesn't expose them)
                    var stopwatch = Stopwatch.StartNew();

                    try
                    {
                        // Resolve A, AAAA, CNAME, PTR, etc.
                        var dnsResponse = _settings.QueryType == QueryType.PTR
                            ? await lookupClient.QueryReverseAsync(IPAddress.Parse(query), queryToken)
                            : await lookupClient.QueryAsync(query, _settings.QueryType, _settings.QueryClass,
                                queryToken);

                        stopwatch.Stop();

                        // Records only without an error code (e.g. not of a SERVFAIL)
                        var status = dnsResponse.HasError
                            ? DNSLookupStatus.ResponseError
                            : dnsResponse.Answers.Count == 0
                                ? DNSLookupStatus.NoRecords
                                : DNSLookupStatus.Answered;

                        if (status == DNSLookupStatus.Answered)
                            answers = dnsResponse.Answers;

                        response = new DNSLookupResponseInfo
                        {
                            Query = query,
                            QueryType = queryType,
                            Status = status,
                            ResponseCode = GetResponseCodeName(dnsResponse.Header.ResponseCode),
                            ResponseTime = stopwatch.ElapsedMilliseconds,
                            RecordCount = answers.Count
                        };
                    }
                    catch (DnsResponseException ex) when (!queryToken.IsCancellationRequested &&
                                                          ex.Code == DnsResponseCode.ConnectionTimeout)
                    {
                        response = new DNSLookupResponseInfo
                            { Query = query, QueryType = queryType, Status = DNSLookupStatus.Timeout };
                    }
                    catch (Exception ex) when (!queryToken.IsCancellationRequested)
                    {
                        response = new DNSLookupResponseInfo
                        {
                            Query = query, QueryType = queryType, Status = DNSLookupStatus.Error,
                            ErrorMessage = ex.Message
                        };
                    }

                    OnResponseReceived(new DNSLookupResponseReceivedArgs(response,
                        GetRows(response, answers, dnsServer, dnsServerHostName, serverIndex, queryIndex)));
                });
        });
    }

    /// <summary>
    ///     Gets the rows of a response: the records in the order of the answer (e.g. a CNAME before the address it points
    ///     to), or one row without a record (<see cref="DNSLookupRecordInfo.IsRecord" />) if there is none, so every query
    ///     is shown with its status.
    /// </summary>
    /// <param name="response">Response of the DNS server.</param>
    /// <param name="answers">Records of the answer.</param>
    /// <param name="nameServer">DNS server (IP address and port).</param>
    /// <param name="nameServerHostname">Hostname of the DNS server, empty if unknown.</param>
    /// <param name="serverIndex">Position of the DNS server in the input.</param>
    /// <param name="queryIndex">Position of the query in the host input.</param>
    /// <returns>Rows of the response.</returns>
    public static List<DNSLookupRecordInfo> GetRows(DNSLookupResponseInfo response,
        IEnumerable<DnsResourceRecord> answers, IPEndPoint nameServer, string nameServerHostname, int serverIndex,
        int queryIndex)
    {
        var recordIndex = 0;

        var rows = answers.Select(record => new DNSLookupRecordInfo(
            record.DomainName, record.TimeToLive, $"{record.RecordClass}", $"{record.RecordType}",
            GetResult(record), $"{nameServer.Address}", nameServerHostname, nameServer.Port)
        {
            Query = response.Query,
            Response = response,
            ServerIndex = serverIndex,
            QueryIndex = queryIndex,
            RecordIndex = recordIndex++
        }).ToList();

        if (rows.Count == 0)
            rows.Add(new DNSLookupRecordInfo(null, 0, null, null, null, $"{nameServer.Address}", nameServerHostname,
                nameServer.Port)
            {
                Query = response.Query,
                Response = response,
                ServerIndex = serverIndex,
                QueryIndex = queryIndex
            });

        return rows;
    }

    /// <summary>
    ///     Gets the result of a DNS resource record as shown in the DNS lookup (e.g. the IP address of an A record, the
    ///     preference and exchange of an MX record). Other record types (e.g. HINFO, RRSIG, or a type DnsClient doesn't
    ///     know like HTTPS) are shown with the data of the record as DnsClient formats it, so no record is dropped.
    /// </summary>
    /// <param name="record">DNS resource record.</param>
    /// <returns>Result of the record.</returns>
    public static string GetResult(DnsResourceRecord record)
    {
        return record switch
        {
            ARecord r => $"{r.Address}",
            AaaaRecord r => $"{r.Address}",
            CaaRecord r => $"{r.Flags} {r.Tag} {r.Value}",
            CNameRecord r => $"{r.CanonicalName}",
            DnsKeyRecord r =>
                $"{r.Flags} {r.Protocol} {r.Algorithm} {Convert.ToBase64String(r.PublicKey.ToArray())}",
            MxRecord r => $"{r.Preference} {r.Exchange}",
            NsRecord r => $"{r.NSDName}",
            PtrRecord r => $"{r.PtrDomainName}",
            // Like a zone file, with the serial (e.g. to wait until a changed zone is propagated)
            SoaRecord r => $"{r.MName} {r.RName} {r.Serial} {r.Refresh} {r.Retry} {r.Expire} {r.Minimum}",
            SrvRecord r => $"{r.Priority} {r.Weight} {r.Port} {r.Target}",
            // A long value is split into strings of up to 255 characters (e.g. a DKIM key), which belong together
            TxtRecord r => string.Concat(r.Text),
            _ => GetRecordData(record)
        };
    }

    /// <summary>
    ///     Gets the host a record points to, to open it in another tool: the IP address of an A / AAAA record, the name
    ///     of a CNAME / NS / PTR record, the exchange of an MX record or the target of an SRV record (without the
    ///     trailing dot, a single-label name keeps it).
    /// </summary>
    /// <param name="recordType">Type of the record (e.g. "MX").</param>
    /// <param name="result">Result of the record (see <see cref="GetResult" />).</param>
    /// <returns>Host, null if the record doesn't point to a host (e.g. TXT, the root ".").</returns>
    public static string GetRecordTarget(string recordType, string result)
    {
        if (string.IsNullOrWhiteSpace(result))
            return null;

        var parts = result.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        var target = recordType switch
        {
            "A" or "AAAA" or "CNAME" or "NS" or "PTR" when parts.Length == 1 => parts[0],
            "MX" when parts.Length == 2 => parts[1],
            "SRV" when parts.Length == 4 => parts[3],
            _ => null
        };

        // The root "." (null MX / SRV target) is no host. A single-label name keeps its dot, so the DNS suffix isn't
        // appended when it is resolved again (see DNSClientHelper.TrimTrailingDot)
        return string.IsNullOrEmpty(DNSClientHelper.SanitizeHostname(target))
            ? null
            : DNSClientHelper.TrimTrailingDot(target);
    }

    /// <summary>
    ///     Gets the data of a DNS resource record from its text form ("&lt;name&gt; &lt;ttl&gt; &lt;class&gt; &lt;type&gt;
    ///     &lt;data&gt;", e.g. "example.com. 300 IN HINFO \"RFC8482\" \"\"").
    /// </summary>
    private static string GetRecordData(DnsResourceRecord record)
    {
        var parts = record.ToString().Split(' ', 5, StringSplitOptions.RemoveEmptyEntries);

        return parts.Length == 5 ? parts[4] : string.Empty;
    }

    #endregion
}