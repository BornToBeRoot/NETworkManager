namespace NETworkManager.Models.Network;

/// <summary>
///     Type of an error of a <see cref="DNSLookup" />, translated by the view.
/// </summary>
public enum DNSLookupErrorType
{
    /// <summary>
    ///     The DNS server did not respond (after all retries).
    /// </summary>
    Timeout,

    /// <summary>
    ///     The DNS server answered with an error (e.g. NXDOMAIN, SERVFAIL, REFUSED).
    /// </summary>
    ResponseError,

    /// <summary>
    ///     The DNS server answered without an error, but without records.
    /// </summary>
    NoRecords,

    /// <summary>
    ///     Unexpected error (e.g. a DNS server the lookup client doesn't accept).
    /// </summary>
    Error
}
