namespace NETworkManager.Models.Network;

/// <summary>
///     Summary of the responses of a DNS server in a lookup: queries answered and response times.
/// </summary>
public class DNSLookupServerSummary
{
    private long _totalResponseTime;

    /// <summary>
    ///     Number of queries (with or without a response).
    /// </summary>
    public int Queries { get; private set; }

    /// <summary>
    ///     Number of queries the DNS server responded to (also without records or with an error code).
    /// </summary>
    public int Responses { get; private set; }

    /// <summary>
    ///     Average response time in milliseconds, null without a response.
    /// </summary>
    public long? AverageResponseTime => Responses == 0 ? null : _totalResponseTime / Responses;

    /// <summary>
    ///     Maximum response time in milliseconds, null without a response.
    /// </summary>
    public long? MaximumResponseTime { get; private set; }

    /// <summary>
    ///     Adds a response of the DNS server.
    /// </summary>
    /// <param name="response">Response.</param>
    public void Add(DNSLookupResponseInfo response)
    {
        Queries++;

        if (!response.HasResponse || response.ResponseTime is not { } time)
            return;

        Responses++;
        _totalResponseTime += time;

        if (MaximumResponseTime == null || time > MaximumResponseTime)
            MaximumResponseTime = time;
    }
}
