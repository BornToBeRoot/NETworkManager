using System;

namespace NETworkManager.Models.Network;

/// <summary>
///     Search of the DNS Lookup results.
/// </summary>
public static class DNSLookupResultFilter
{
    /// <summary>
    ///     Checks if a record matches the search (case-insensitive part of the domain name, type, result, query or DNS
    ///     server).
    /// </summary>
    /// <param name="record">Record.</param>
    /// <param name="search">Search text, all records match an empty search.</param>
    /// <returns>True if the record matches.</returns>
    public static bool Matches(DNSLookupRecordInfo record, string search)
    {
        if (string.IsNullOrEmpty(search))
            return true;

        bool Contains(string value) => value?.Contains(search, StringComparison.OrdinalIgnoreCase) == true;

        return Contains(record.DomainName) ||
               Contains(record.RecordType) ||
               Contains(record.Result) ||
               Contains(record.Query) ||
               Contains(record.NameServerAsString);
    }
}
