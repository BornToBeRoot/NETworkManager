using System;
using System.Collections.Generic;

namespace NETworkManager.Models.Network;

/// <summary>
///     Response of a DNS server to a query with its rows (see <see cref="DNSLookup.GetRows" />).
/// </summary>
public class DNSLookupResponseReceivedArgs(DNSLookupResponseInfo response, IReadOnlyList<DNSLookupRecordInfo> rows)
    : EventArgs
{
    /// <summary>
    ///     Response of the DNS server.
    /// </summary>
    public DNSLookupResponseInfo Response { get; } = response;

    /// <summary>
    ///     Records of the answer, or one row without a record if there is none (the query is still shown).
    /// </summary>
    public IReadOnlyList<DNSLookupRecordInfo> Rows { get; } = rows;
}
