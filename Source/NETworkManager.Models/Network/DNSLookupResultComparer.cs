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
    ///     Gets the key of the query of a row: DNS server, type and query.
    /// </summary>
    public static string GetQueryKey(DNSLookupRecordInfo row)
    {
        return $"{row.NameServerIPAddress}:{row.NameServerPort}|{row.Response?.QueryType}|{row.Query}";
    }

    /// <summary>
    ///     Gets the key of a record (without the TTL).
    /// </summary>
    public static string GetRecordKey(DNSLookupRecordInfo row)
    {
        return $"{row.DomainName}|{row.RecordClass}|{row.RecordType}|{row.Result}";
    }

    /// <summary>
    ///     Creates the baseline of the next comparison from the rows of a lookup (without the rows of gone records).
    /// </summary>
    /// <param name="rows">Rows of the lookup.</param>
    /// <returns>Rows per query (see <see cref="GetQueryKey" />).</returns>
    public static Dictionary<string, List<DNSLookupRecordInfo>> CreateBaseline(IEnumerable<DNSLookupRecordInfo> rows)
    {
        return rows.Where(x => x.Change != DNSLookupRecordChange.Gone)
            .GroupBy(GetQueryKey, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.ToList(), StringComparer.OrdinalIgnoreCase);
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
            var previousResponse = previousRows[0].Response;

            if (response == null || previousResponse == null)
                continue;

            // Records, if the DNS server responded both times
            if (response.HasResponse && previousResponse.HasResponse)
            {
                var previousKeys = previousRows.Where(x => x.IsRecord).Select(GetRecordKey)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                var currentKeys = current.Where(x => x.IsRecord).Select(GetRecordKey)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                comparison.New.AddRange(current.Where(x => x.IsRecord && !previousKeys.Contains(GetRecordKey(x))));

                // A copy of the gone record in the query of this lookup (after its records in the default order)
                comparison.Gone.AddRange(previousRows
                    .Where(x => x.IsRecord && !currentKeys.Contains(GetRecordKey(x)))
                    .Select(x => new DNSLookupRecordInfo(x.DomainName, x.TTL, x.RecordClass, x.RecordType, x.Result,
                        x.NameServerIPAddress, x.NameServerHostName, x.NameServerPort)
                    {
                        Query = x.Query,
                        Response = response,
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
