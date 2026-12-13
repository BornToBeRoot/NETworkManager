using System;
using System.Collections.Generic;

namespace NETworkManager.Models.Network;

/// <summary>
///     Order of the results of the DNS Lookup: grouped by DNS server and query in the order of the input (not in the
///     order the queries finish), so the result is the same with every lookup. A column only sorts the records of each
///     query.
/// </summary>
public static class DNSLookupResultSort
{
    /// <summary>
    ///     Creates the comparer of a column: by DNS server and query (input order), then by the value of the column, then
    ///     in the order of the answer.
    /// </summary>
    /// <param name="sortMemberPath">
    ///     Sort member path of the column (e.g. <c>TTL</c>), <see langword="null" /> for the default order (order of the
    ///     answer).
    /// </param>
    /// <param name="descending">Sorts the value of the column descending (servers and queries stay in input order).</param>
    /// <returns>Comparer, <see langword="null" /> if the column can't be sorted.</returns>
    public static Comparer<DNSLookupRecordInfo> Create(string sortMemberPath = null, bool descending = false)
    {
        static int CompareText(string x, string y) => string.Compare(x, y, StringComparison.OrdinalIgnoreCase);

        Comparison<DNSLookupRecordInfo> compareValue = sortMemberPath switch
        {
            null => (_, _) => 0,
            nameof(DNSLookupRecordInfo.DomainName) => (x, y) => CompareText(x.DomainName, y.DomainName),
            nameof(DNSLookupRecordInfo.TTL) => (x, y) => x.TTL.CompareTo(y.TTL),
            nameof(DNSLookupRecordInfo.RecordClass) => (x, y) => CompareText(x.RecordClass, y.RecordClass),
            nameof(DNSLookupRecordInfo.RecordType) => (x, y) => CompareText(x.RecordType, y.RecordType),
            nameof(DNSLookupRecordInfo.Result) => (x, y) => CompareText(x.Result, y.Result),
            // Changes first (new, gone, changed), then the rows without a change
            nameof(DNSLookupRecordInfo.Change) => (x, y) => GetChangeOrder(x.Change).CompareTo(GetChangeOrder(y.Change)),
            _ => null
        };

        if (compareValue == null)
            return null;

        return Comparer<DNSLookupRecordInfo>.Create((x, y) =>
        {
            var result = x.ServerIndex.CompareTo(y.ServerIndex);

            if (result != 0)
                return result;

            result = x.QueryIndex.CompareTo(y.QueryIndex);

            if (result != 0)
                return result;

            result = compareValue(x, y);

            if (result != 0)
                return descending ? -result : result;

            return x.RecordIndex.CompareTo(y.RecordIndex);
        });
    }

    /// <summary>
    ///     Order of a change when sorted ascending: the changes before the rows without a change.
    /// </summary>
    private static int GetChangeOrder(DNSLookupRecordChange change)
    {
        return change == DNSLookupRecordChange.None ? int.MaxValue : (int)change;
    }
}
