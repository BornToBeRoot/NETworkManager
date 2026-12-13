using System;

namespace NETworkManager.Models.Network;

/// <summary>
///     Error of a query of a <see cref="DNSLookup" /> (e.g. a DNS server that did not respond or answered NXDOMAIN).
/// </summary>
public class DNSLookupErrorArgs : EventArgs
{
    public DNSLookupErrorArgs(string query, string ipEndPoint, DNSLookupErrorType errorType, string errorMessage = null)
    {
        Query = query;
        IPEndPoint = ipEndPoint;
        ErrorType = errorType;
        ErrorMessage = errorMessage;
    }

    /// <summary>
    ///     Query (host) of the error, several separated by "; " if the error affects all of them.
    /// </summary>
    public string Query { get; }

    /// <summary>
    ///     DNS server (IP address and port) of the error, empty if the error affects all DNS servers.
    /// </summary>
    public string IPEndPoint { get; }

    /// <summary>
    ///     Type of the error.
    /// </summary>
    public DNSLookupErrorType ErrorType { get; }

    /// <summary>
    ///     Response code of the DNS server (e.g. "NXDOMAIN", see <see cref="DNSLookup.GetResponseCodeName" />) for
    ///     <see cref="DNSLookupErrorType.ResponseError" />, the message of an unexpected
    ///     <see cref="DNSLookupErrorType.Error" />.
    /// </summary>
    public string ErrorMessage { get; }
}
