using NETworkManager.Controls;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Response of a DNS server to a query (one host at one DNS server): status, response code and time.
/// </summary>
public class DNSLookupResponseInfo
{
    /// <summary>
    ///     Query (host), e.g. "example.com".
    /// </summary>
    public string Query { get; init; }

    /// <summary>
    ///     Type of the query, e.g. "A".
    /// </summary>
    public string QueryType { get; init; }

    /// <summary>
    ///     Status of the query.
    /// </summary>
    public DNSLookupStatus Status { get; init; }

    /// <summary>
    ///     Response code of the DNS server (e.g. "NOERROR", "NXDOMAIN", see <see cref="DNSLookup.GetResponseCodeName" />),
    ///     null if the DNS server did not respond.
    /// </summary>
    public string ResponseCode { get; init; }

    /// <summary>
    ///     Time until the response in milliseconds (including retries), null if the DNS server did not respond.
    /// </summary>
    public long? ResponseTime { get; init; }

    /// <summary>
    ///     Number of records in the answer.
    /// </summary>
    public int RecordCount { get; init; }

    /// <summary>
    ///     Message of an unexpected error (<see cref="DNSLookupStatus.Error" />).
    /// </summary>
    public string ErrorMessage { get; init; }

    /// <summary>
    ///     The DNS server responded (with records, without records or with an error code).
    /// </summary>
    public bool HasResponse => Status is DNSLookupStatus.Answered or DNSLookupStatus.NoRecords or
        DNSLookupStatus.ResponseError;

    /// <summary>
    ///     Level of the status: records = success, a valid answer without records (no records, NXDOMAIN) = warning, other
    ///     errors and no response = error.
    /// </summary>
    public StatusLevel StatusLevel => Status switch
    {
        DNSLookupStatus.Answered => StatusLevel.Success,
        DNSLookupStatus.NoRecords => StatusLevel.Warning,
        DNSLookupStatus.ResponseError when ResponseCode == "NXDOMAIN" => StatusLevel.Warning,
        _ => StatusLevel.Error
    };
}
