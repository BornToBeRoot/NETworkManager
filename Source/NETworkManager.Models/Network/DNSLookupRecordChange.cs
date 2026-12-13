namespace NETworkManager.Models.Network;

/// <summary>
///     Change of a row of the DNS Lookup since the previous lookup of the same input (see
///     <see cref="DNSLookupResultComparer" />).
/// </summary>
public enum DNSLookupRecordChange
{
    /// <summary>
    ///     No change, or there is no previous lookup to compare with.
    /// </summary>
    None,

    /// <summary>
    ///     The record is new (it was not in the answer of the previous lookup).
    /// </summary>
    New,

    /// <summary>
    ///     The record was in the answer of the previous lookup, it is not now (the row is a copy of it).
    /// </summary>
    Gone,

    /// <summary>
    ///     The status of the query changed and it has no records now (e.g. NXDOMAIN or a timeout instead of records).
    /// </summary>
    Changed
}
