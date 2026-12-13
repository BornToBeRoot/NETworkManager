namespace NETworkManager.Models.Network;

/// <summary>
///     Status of a query of a <see cref="DNSLookup" /> (one host at one DNS server).
/// </summary>
public enum DNSLookupStatus
{
    /// <summary>
    ///     The DNS server answered with records.
    /// </summary>
    Answered,

    /// <summary>
    ///     The DNS server answered without an error, but without records.
    /// </summary>
    NoRecords,

    /// <summary>
    ///     The DNS server answered with an error (e.g. NXDOMAIN, SERVFAIL, REFUSED).
    /// </summary>
    ResponseError,

    /// <summary>
    ///     The DNS server did not respond (after all retries).
    /// </summary>
    Timeout,

    /// <summary>
    ///     Unexpected error (e.g. a network error).
    /// </summary>
    Error
}
