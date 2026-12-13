using System;
using System.Collections.Generic;
using System.Linq;

namespace NETworkManager.Models.Network;

/// <summary>
///     Compares a DNS lookup with the previous lookup of the same input, per query (host) and DNS server: records that
///     are new or gone (the TTL is ignored, it counts down in the cache of a resolver) and queries whose status changed
///     and that have no records now (e.g. NXDOMAIN or a timeout instead of records).
/// </summary>
public static class DNSLookupResultComparer
{
    /// <summary>
    ///     Gets the key of the query of a row: DNS server (as entered, see
    ///     <see cref="DNSLookupRecordInfo.NameServerInput" />, otherwise its IP address and port), type, position of the host in the input (the same host can be
    ///     in it twice, e.g. "server; server.example.com" with the DNS suffix) and query.
    /// </summary>
    public static string GetQueryKey(DNSLookupRecordInfo row)
    {
        var server = row.NameServerInput ?? $"{row.NameServerIPAddress}:{row.NameServerPort}";

        return $"{server}|{row.Response?.QueryType}|{row.QueryIndex}|{row.Query}";
    }

    /// <summary>
    ///     Gets the key of a record (without the TTL), compared ordinal: names case-insensitive (some resolvers randomize
    ///     the case, DNS 0x20), also in the data of a record that points to a name or an address (e.g. CNAME, MX), other data
    ///     case-sensitive (e.g. a TXT token or a key in Base64).
    /// </summary>
    public static string GetRecordKey(DNSLookupRecordInfo row)
    {
        var result = row.RecordType is "A" or "AAAA" or "CNAME" or "DNAME" or "NS" or "PTR" or "MX" or "SRV" or "SOA"
            ? row.Result?.ToLowerInvariant()
            : row.Result;

        return $"{row.DomainName?.ToLowerInvariant()}|{row.RecordClass}|{row.RecordType}|{result}";
    }

    /// <summary>
    ///     Creates the baseline of the next comparison from the rows of a lookup (without the rows of gone records). A
    ///     query without a response (e.g. a timeout) keeps the records of the last response of the previous baseline
    ///     (after its own row, which has the status), a query that is missing (e.g. a DNS server that couldn't be
    ///     resolved) keeps its rows - so a record that changed meanwhile is still found by the next comparison.
    /// </summary>
    /// <param name="rows">Rows of the lookup.</param>
    /// <param name="previousBaseline">Baseline of the previous lookup of the same input, null if there is none.</param>
    /// <returns>Rows per query (see <see cref="GetQueryKey" />).</returns>
    public static Dictionary<string, List<DNSLookupRecordInfo>> CreateBaseline(IEnumerable<DNSLookupRecordInfo> rows,
        IReadOnlyDictionary<string, List<DNSLookupRecordInfo>> previousBaseline = null)
    {
        var baseline = rows.Where(x => x.Change != DNSLookupRecordChange.Gone)
            .GroupBy(GetQueryKey, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.ToList(), StringComparer.OrdinalIgnoreCase);

        if (previousBaseline == null)
            return baseline;

        foreach (var (key, previousRows) in previousBaseline)
        {
            if (!baseline.TryGetValue(key, out var queryRows))
            {
                baseline[key] = previousRows;
                continue;
            }

            if (queryRows[0].Response is { HasResponse: false })
                queryRows.AddRange(GetRespondedRows(previousRows));
        }

        return baseline;
    }

    /// <summary>
    ///     Gets the rows of a query of the baseline the DNS server responded with (see <see cref="CreateBaseline" />).
    /// </summary>
    private static List<DNSLookupRecordInfo> GetRespondedRows(List<DNSLookupRecordInfo> rows)
    {
        return [.. rows.Where(x => x.Response is { HasResponse: true })];
    }

    /// <summary>
    ///     Compares the rows of a lookup with the baseline of the previous lookup. Only queries in both are compared;
    ///     records are only compared if the DNS server responded both times (a timeout doesn't make records gone).
    /// </summary>
    /// <param name="baseline">Baseline of the previous lookup (see <see cref="CreateBaseline" />).</param>
    /// <param name="rows">Rows of the lookup (without the rows of gone records).</param>
    /// <returns>Changes.</returns>
    public static DNSLookupComparison Compare(IReadOnlyDictionary<string, List<DNSLookupRecordInfo>> baseline,
        IEnumerable<DNSLookupRecordInfo> rows)
    {
        var comparison = new DNSLookupComparison();

        foreach (var query in rows.GroupBy(GetQueryKey, StringComparer.OrdinalIgnoreCase))
        {
            if (!baseline.TryGetValue(query.Key, out var previousRows))
                continue;

            var current = query.ToList();
            var response = current[0].Response;

            // Status of the previous lookup (first row), records of the last response (see CreateBaseline)
            var previousResponse = previousRows[0].Response;
            var respondedRows = GetRespondedRows(previousRows);

            if (response == null || previousResponse == null)
                continue;

            // Records, if the DNS server responded this time and before
            if (response.HasResponse && respondedRows.Count > 0)
            {
                var previousKeys = respondedRows.Where(x => x.IsRecord).Select(GetRecordKey)
                    .ToHashSet(StringComparer.Ordinal);
                var currentKeys = current.Where(x => x.IsRecord).Select(GetRecordKey)
                    .ToHashSet(StringComparer.Ordinal);

                comparison.New.AddRange(current.Where(x => x.IsRecord && !previousKeys.Contains(GetRecordKey(x))));

                // A copy of the gone record in the query of this lookup (after its records in the default order)
                // The DNS server of this lookup (its hostname may differ, e.g. its PTR query timed out): the same group
                comparison.Gone.AddRange(respondedRows
                    .Where(x => x.IsRecord && !currentKeys.Contains(GetRecordKey(x)))
                    .Select(x => new DNSLookupRecordInfo(x.DomainName, x.TTL, x.RecordClass, x.RecordType, x.Result,
                        current[0].NameServerIPAddress, current[0].NameServerHostName, current[0].NameServerPort)
                    {
                        Query = x.Query,
                        Response = response,
                        NameServerInput = current[0].NameServerInput,
                        ServerIndex = current[0].ServerIndex,
                        QueryIndex = current[0].QueryIndex,
                        RecordIndex = GoneRecordIndex + x.RecordIndex,
                        Change = DNSLookupRecordChange.Gone
                    }));
            }

            // A query without records now, with another status than before (e.g. NXDOMAIN, timeout)
            if (!current[0].IsRecord && (response.Status != previousResponse.Status ||
                                         response.ResponseCode != previousResponse.ResponseCode))
                comparison.Changed.Add(current[0]);
        }

        return comparison;
    }

    /// <summary>
    ///     Position of the first gone record in a query (after the records of the answer).
    /// </summary>
    private const int GoneRecordIndex = 100000;
}

/// <summary>
///     Changes of a DNS lookup since the previous lookup (see <see cref="DNSLookupResultComparer" />).
/// </summary>
public sealed class DNSLookupComparison
{
    /// <summary>
    ///     Rows of the records that are new.
    /// </summary>
    public List<DNSLookupRecordInfo> New { get; } = [];

    /// <summary>
    ///     Copies of the records that are gone (to add to the result, <see cref="DNSLookupRecordChange.Gone" />).
    /// </summary>
    public List<DNSLookupRecordInfo> Gone { get; } = [];

    /// <summary>
    ///     Rows of the queries without records whose status changed.
    /// </summary>
    public List<DNSLookupRecordInfo> Changed { get; } = [];
}
