namespace NETworkManager.Models.Network;

/// <summary>
///     How a host is checked by the Ping Monitor.
/// </summary>
public enum HostMonitorMethod
{
    /// <summary>
    ///     ICMP echo request (ping).
    /// </summary>
    ICMP,

    /// <summary>
    ///     TCP connect to a port (TCP ping), e.g. for hosts that block ICMP.
    /// </summary>
    TCP,

    /// <summary>
    ///     HTTP(S) request to a URL, e.g. to check a web service.
    /// </summary>
    HTTP
}
