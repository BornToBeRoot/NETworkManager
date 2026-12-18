using System;

namespace NETworkManager.Models.Network;

/// <summary>
///     Unexpected error of a <see cref="DNSLookup" /> that ends the lookup of a DNS server or of all DNS servers (errors of
///     a query are part of its <see cref="DNSLookupResponseInfo" />).
/// </summary>
public class DNSLookupErrorArgs : EventArgs
{
    public DNSLookupErrorArgs(string query, string ipEndPoint, string errorMessage)
    {
        Query = query;
        IPEndPoint = ipEndPoint;
        ErrorMessage = errorMessage;
    }

    /// <summary>
    ///     Queries (hosts) of the error, separated by "; ".
    /// </summary>
    public string Query { get; }

    /// <summary>
    ///     DNS server (IP address and port) of the error, empty if the error affects all DNS servers.
    /// </summary>
    public string IPEndPoint { get; }

    /// <summary>
    ///     Message of the error.
    /// </summary>
    public string ErrorMessage { get; }
}
