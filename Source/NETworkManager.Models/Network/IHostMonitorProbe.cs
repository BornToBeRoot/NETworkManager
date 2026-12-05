using System;
using System.Threading;
using System.Threading.Tasks;

namespace NETworkManager.Models.Network;

/// <summary>
///     One check of a host monitored by <see cref="HostMonitor" /> (e.g. an ICMP echo request). The monitor calls it
///     once per interval, so a probe only has to check the host once.
/// </summary>
/// <remarks>
///     ICMP (<see cref="ICMPHostMonitorProbe" />), TCP connect (<see cref="TCPHostMonitorProbe" />) and HTTP(S)
///     (<see cref="HTTPHostMonitorProbe" />). They return the same result type, its status is the <see cref="System.Net.NetworkInformation.IPStatus" />
///     that matches the outcome (e.g. <c>Success</c>, <c>TimedOut</c>). The monitor disposes the probe when it stops (e.g. the HTTP client of <see cref="HTTPHostMonitorProbe" />).
/// </remarks>
public interface IHostMonitorProbe : IDisposable
{
    /// <summary>
    ///     Short name of the method, shown as tag next to the host (e.g. <c>ICMP</c>).
    /// </summary>
    string Name { get; }

    /// <summary>
    ///     Checks the host once.
    /// </summary>
    /// <param name="cancellationToken">Token to stop the check (the monitor was paused or closed).</param>
    /// <returns>Result of the check (timestamp, status and round-trip time).</returns>
    /// <exception cref="System.OperationCanceledException">The check was canceled.</exception>
    /// <remarks>
    ///     Other exceptions (e.g. <see cref="System.Net.NetworkInformation.PingException" /> while the network adapter is
    ///     gone) are counted as failed check by the monitor, which keeps checking.
    /// </remarks>
    Task<PingInfo> ProbeAsync(CancellationToken cancellationToken);
}
