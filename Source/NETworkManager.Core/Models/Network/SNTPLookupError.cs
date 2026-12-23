namespace NETworkManager.Models.Network;

/// <summary>
///     Reason why an SNTP server has no result.
/// </summary>
public enum SNTPLookupError
{
    /// <summary>
    ///     The hostname of the server could not be resolved.
    /// </summary>
    DNS,

    /// <summary>
    ///     The server did not answer within the timeout.
    /// </summary>
    Timeout,

    /// <summary>
    ///     The host rejected the request (no SNTP server on this port).
    /// </summary>
    PortUnreachable,

    /// <summary>
    ///     The answer has no usable time, see <see cref="SNTPLookup.TryParseAnswer" />.
    /// </summary>
    InvalidAnswer,

    /// <summary>
    ///     Another error (see the error message).
    /// </summary>
    Other
}
