using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;

namespace NETworkManager.Models.Network;

/// <summary>
///     Checks a host with one ICMP echo request (ping) per call.
/// </summary>
public sealed class ICMPHostMonitorProbe : IHostMonitorProbe
{
    private readonly IPAddress _ipAddress;
    private readonly TimeSpan _timeout;
    private readonly byte[] _buffer;
    private readonly PingOptions _options;

    /// <summary>
    ///     Creates a new ICMP probe.
    /// </summary>
    /// <param name="ipAddress">IP address of the host.</param>
    /// <param name="timeout">Time in milliseconds to wait for a reply.</param>
    /// <param name="bufferSize">Size of the data sent with the echo request in bytes.</param>
    /// <param name="ttl">Time to live of the echo request.</param>
    /// <param name="dontFragment">Don't fragment the echo request.</param>
    public ICMPHostMonitorProbe(IPAddress ipAddress, int timeout, int bufferSize, int ttl, bool dontFragment)
    {
        _ipAddress = ipAddress;
        _timeout = TimeSpan.FromMilliseconds(timeout);
        _buffer = new byte[bufferSize];
        _options = new PingOptions { Ttl = ttl, DontFragment = dontFragment };
    }

    /// <inheritdoc />
    public string Name => "ICMP";

    /// <inheritdoc />
    public async Task<PingInfo> ProbeAsync(CancellationToken cancellationToken)
    {
        using var ping = new System.Net.NetworkInformation.Ping();

        var timestamp = DateTime.Now;

        var pingReply = await ping.SendPingAsync(_ipAddress, _timeout, _buffer, _options, cancellationToken)
            .ConfigureAwait(false);

        var pingInfo = pingReply.Status == IPStatus.Success
            ? PingInfo.FromSuccessfulReply(timestamp, pingReply)
            : new PingInfo(timestamp, _ipAddress, pingReply.Status);

        pingInfo.Method = HostMonitorMethod.ICMP;

        return pingInfo;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        // Nothing to release
    }
}
