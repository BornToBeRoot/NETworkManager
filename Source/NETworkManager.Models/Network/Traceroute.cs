using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Models.IPApi;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

public sealed class Traceroute
{
    #region Variables

    private readonly TracerouteOptions _options;

    // Data sent with the ping, created once (see TracerouteOptions.BufferSize)
    private readonly byte[] _buffer;

    #endregion

    #region Constructor

    public Traceroute(TracerouteOptions options)
    {
        _options = options;
        _buffer = new byte[options.BufferSize];
    }

    #endregion

    #region Methods

    /// <summary>
    ///     Traces the route to the IP address in the background. Raises <see cref="HopReceived" /> for every hop and
    ///     <see cref="TraceComplete" /> exactly once at the end (destination reached, maximum hops reached, canceled or
    ///     failed).
    /// </summary>
    /// <param name="ipAddress">IP address of the destination.</param>
    /// <param name="cancellationToken">Token to cancel the trace (checked before every hop).</param>
    public void TraceAsync(IPAddress ipAddress, CancellationToken cancellationToken)
    {
        // Not started with the token: a trace canceled before it started still raises TraceComplete
        Task.Run(async () =>
        {
            try
            {
                for (var i = 1; i < _options.MaximumHops + 1; i++)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        OnTraceComplete(new TracerouteCompleteArgs(isCanceled: true));
                        return;
                    }

                    // Send 3 pings at the same time
                    var probes = await Task.WhenAll(ProbeAsync(ipAddress, i), ProbeAsync(ipAddress, i),
                        ProbeAsync(ipAddress, i)).ConfigureAwait(false);

                    var ipAddressHop = TracerouteHop.GetAddress(probes);

                    // Resolve Hostname
                    var hostname = string.Empty;

                    if (_options.ResolveHostname && ipAddressHop != null)
                    {
                        var dnsResult = await DNSClient.GetInstance().ResolvePtrAsync(ipAddressHop).ConfigureAwait(false);

                        if (!dnsResult.HasError)
                            hostname = dnsResult.Value;
                    }

                    IPGeolocationResult ipGeolocationResult = null;

                    // Get IP geolocation info
                    if (_options.CheckIPApiIPGeolocation && ipAddressHop != null &&
                        !IPAddressHelper.IsPrivateIPAddress(ipAddressHop))
                        ipGeolocationResult = await IPGeolocationService.GetInstance()
                            .GetIPGeolocationAsync($"{ipAddressHop}").ConfigureAwait(false);

                    OnHopReceived(new TracerouteHopReceivedArgs(new TracerouteHopInfo(i,
                        probes[0].Status, probes[0].Time,
                        probes[1].Status, probes[1].Time,
                        probes[2].Status, probes[2].Time,
                        ipAddressHop, hostname, ipGeolocationResult ?? new IPGeolocationResult())));

                    if (TracerouteHop.IsDestinationReached(ipAddressHop, ipAddress))
                    {
                        OnTraceComplete(new TracerouteCompleteArgs());
                        return;
                    }
                }

                // Canceled during the last hop, otherwise the destination wasn't reached
                OnTraceComplete(cancellationToken.IsCancellationRequested
                    ? new TracerouteCompleteArgs(isCanceled: true)
                    : new TracerouteCompleteArgs(maximumHopsReached: _options.MaximumHops));
            }
            catch (Exception ex)
            {
                OnTraceComplete(new TracerouteCompleteArgs(exception: ex));
            }
        });
    }

    /// <summary>
    ///     Sends one ICMP echo request with the TTL of the hop.
    /// </summary>
    /// <param name="ipAddress">IP address of the destination.</param>
    /// <param name="ttl">TTL (hop) of the echo request.</param>
    /// <returns>Status, address and time of the reply.</returns>
    private async Task<TracerouteProbe> ProbeAsync(IPAddress ipAddress, int ttl)
    {
        using var ping = new System.Net.NetworkInformation.Ping();

        // The time is measured: the round-trip time of the reply is 0 for "TTL expired"
        var stopwatch = Stopwatch.StartNew();

        var pingReply = await ping.SendPingAsync(ipAddress, TimeSpan.FromMilliseconds(_options.Timeout), _buffer,
            new PingOptions { Ttl = ttl, DontFragment = _options.DontFragment }).ConfigureAwait(false);

        stopwatch.Stop();

        return new TracerouteProbe(pingReply.Status, pingReply.Address, stopwatch.ElapsedMilliseconds);
    }

    #endregion

    #region Events

    public event EventHandler<TracerouteHopReceivedArgs> HopReceived;

    private void OnHopReceived(TracerouteHopReceivedArgs e)
    {
        HopReceived?.Invoke(this, e);
    }

    public event EventHandler<TracerouteCompleteArgs> TraceComplete;

    private void OnTraceComplete(TracerouteCompleteArgs e)
    {
        TraceComplete?.Invoke(this, e);
    }

    #endregion
}