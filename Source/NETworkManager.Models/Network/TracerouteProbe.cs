using System;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;

namespace NETworkManager.Models.Network;

/// <summary>
///     Result of one ICMP echo request of a <see cref="Traceroute" /> or <see cref="TracerouteMonitor" /> hop.
/// </summary>
/// <param name="Status">Status of the reply.</param>
/// <param name="Address">Address that sent the reply (router or destination), or <see langword="null" /> without reply.</param>
/// <param name="Time">Time (ms) until the reply arrived.</param>
public readonly record struct TracerouteProbe(IPStatus Status, IPAddress Address, long Time)
{
    /// <summary>
    ///     Sends one ICMP echo request with the TTL of the hop.
    /// </summary>
    /// <param name="ipAddress">IP address of the destination.</param>
    /// <param name="ttl">TTL (hop) of the echo request.</param>
    /// <param name="timeout">Timeout in milliseconds.</param>
    /// <param name="buffer">Data sent with the echo request.</param>
    /// <param name="dontFragment">Do not fragment the packet.</param>
    /// <param name="cancellationToken">Token to cancel the echo request.</param>
    /// <returns>Status, address and time of the reply.</returns>
    public static async Task<TracerouteProbe> SendAsync(IPAddress ipAddress, int ttl, int timeout, byte[] buffer,
        bool dontFragment, CancellationToken cancellationToken)
    {
        using var ping = new System.Net.NetworkInformation.Ping();

        // The time is measured: the round-trip time of the reply is 0 for "TTL expired"
        var stopwatch = Stopwatch.StartNew();

        var pingReply = await ping.SendPingAsync(ipAddress, TimeSpan.FromMilliseconds(timeout), buffer,
            new PingOptions { Ttl = ttl, DontFragment = dontFragment }, cancellationToken).ConfigureAwait(false);

        stopwatch.Stop();

        return new TracerouteProbe(pingReply.Status, pingReply.Address, stopwatch.ElapsedMilliseconds);
    }
}
