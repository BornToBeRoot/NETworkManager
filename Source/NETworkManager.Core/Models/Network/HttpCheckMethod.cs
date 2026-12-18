namespace NETworkManager.Models.Network;

/// <summary>
///     Request method of the HTTP check of the Ping Monitor.
/// </summary>
public enum HttpCheckMethod
{
    /// <summary>
    ///     GET request (like a browser). The body is only read for a content check of the body.
    /// </summary>
    GET,

    /// <summary>
    ///     HEAD request: headers only, less traffic. Some servers reject it (e.g. 405) although the page works.
    /// </summary>
    HEAD
}
