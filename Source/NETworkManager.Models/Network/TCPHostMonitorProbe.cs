using System;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;

namespace NETworkManager.Models.Network;

/// <summary>
///     Checks a host with one TCP connect to a port per call (TCP ping). An open port is up, a closed port (the host
///     answered with a reset) is down with <see cref="IPStatus.DestinationPortUnreachable" />, no answer is
///     <see cref="IPStatus.TimedOut" />.
/// </summary>
public sealed class TCPHostMonitorProbe : IHostMonitorProbe
{
    private readonly IPAddress _ipAddress;
    private readonly int _port;
    private readonly int _timeout;

    /// <summary>
    ///     Creates a new TCP probe.
    /// </summary>
    /// <param name="ipAddress">IP address of the host.</param>
    /// <param name="port">Port to connect to (1 - 65535).</param>
    /// <param name="timeout">Time in milliseconds to wait for the connection.</param>
    public TCPHostMonitorProbe(IPAddress ipAddress, int port, int timeout)
    {
        if (port is < 1 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port), port, "The port must be between 1 and 65535.");

        _ipAddress = ipAddress;
        _port = port;
        _timeout = timeout;
    }

    /// <inheritdoc />
    public string Name => "TCP";

    /// <inheritdoc />
    public async Task<PingInfo> ProbeAsync(CancellationToken cancellationToken)
    {
        var timestamp = DateTime.Now;
        var start = Stopwatch.GetTimestamp();

        // One connection request: the monitor repeats the check every wait time, so no retries here
        var portState = await PortProbe.ProbeAsync(_ipAddress, _port, _timeout, 1, cancellationToken)
            .ConfigureAwait(false);

        var status = portState switch
        {
            PortState.Open => IPStatus.Success,
            PortState.Closed => IPStatus.DestinationPortUnreachable,
            _ => IPStatus.TimedOut
        };

        // Time to connect (only for a successful connect, like the round-trip time of a ping)
        var time = status == IPStatus.Success
            ? (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds
            : 0;

        return new PingInfo(timestamp, _ipAddress, 0, time, status)
        {
            Method = HostMonitorMethod.TCP,
            Port = _port
        };
    }

    /// <inheritdoc />
    public void Dispose()
    {
        // Nothing to release
    }
}
