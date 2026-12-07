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
    ///     <see cref="TraceComplete" /> exactly once at the end (destination reached or unreachable, maximum hops reached,
    ///     canceled or failed).
    /// </summary>
    /// <param name="ipAddress">IP address of the destination.</param>
    /// <param name="cancellationToken">Token to cancel the trace (also the pings and lookups of the running hop).</param>
    public void TraceAsync(IPAddress ipAddress, CancellationToken cancellationToken)
    {
        // Not started with the token: a trace canceled before it started still raises TraceComplete
        Task.Run(async () =>
        {
            // ip-api.com failed (e.g. not reachable): not asked again for the following hops, each request would wait
            // for the timeout
            var isIPGeolocationFailed = false;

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
                    Task<TracerouteProbe>[] tasks = [
                        ProbeAsync(ipAddress, i, cancellationToken), ProbeAsync(ipAddress, i, cancellationToken),
                        ProbeAsync(ipAddress, i, cancellationToken)
                    ];

                    try
                    {
                        await Task.WhenAll(tasks).ConfigureAwait(false);
                    }
                    catch (PingException) when (tasks.Any(task => task.IsCompletedSuccessfully))
                    {
                        // A failed ping (e.g. a transmit error) is shown like a lost one. If all pings of the hop
                        // failed (e.g. no network), the trace ends with the error.
                    }

                    var probes = tasks.Select(task =>
                        task.IsCompletedSuccessfully ? task.Result : new TracerouteProbe(IPStatus.Unknown, null, 0)).ToArray();

                    var ipAddressHop = TracerouteHop.GetAddress(probes);

                    // Resolve hostname (empty without PTR record or on error)
                    var hostname = string.Empty;

                    if (_options.ResolveHostname && ipAddressHop != null)
                        hostname = await DNSClient.GetInstance()
                            .ResolvePtrOrEmptyAsync(ipAddressHop, cancellationToken).ConfigureAwait(false);

                    IPGeolocationResult ipGeolocationResult = null;

                    // Get IP geolocation info
                    if (_options.CheckIPApiIPGeolocation && !isIPGeolocationFailed && ipAddressHop != null &&
                        !IPAddressHelper.IsPrivateIPAddress(ipAddressHop))
                    {
                        ipGeolocationResult = await IPGeolocationService.GetInstance()
                            .GetIPGeolocationAsync($"{ipAddressHop}").WaitAsync(cancellationToken).ConfigureAwait(false);

                        isIPGeolocationFailed = ipGeolocationResult.HasError;
                    }

                    OnHopReceived(new TracerouteHopReceivedArgs(new TracerouteHopInfo(i,
                        probes[0].Status, probes[0].Time,
                        probes[1].Status, probes[1].Time,
                        probes[2].Status, probes[2].Time,
                        ipAddressHop, hostname, TracerouteHop.GetIPGeolocationResult(ipGeolocationResult))));

                    if (TracerouteHop.IsDestinationReached(ipAddressHop, ipAddress))
                    {
                        OnTraceComplete(new TracerouteCompleteArgs());
                        return;
                    }

                    // E.g. "destination host unreachable" from a router: the trace ends there, like tracert
                    if (TracerouteHop.GetUnreachableStatus(probes) is { } unreachableStatus)
                    {
                        OnTraceComplete(new TracerouteCompleteArgs(unreachableStatus: unreachableStatus));
                        return;
                    }
                }

                // Canceled during the last hop, otherwise the destination wasn't reached
                OnTraceComplete(cancellationToken.IsCancellationRequested
                    ? new TracerouteCompleteArgs(isCanceled: true)
                    : new TracerouteCompleteArgs(maximumHopsReached: _options.MaximumHops));
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested)
            {
                // Canceled while the pings or lookups of a hop were running
                OnTraceComplete(new TracerouteCompleteArgs(isCanceled: true));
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
    /// <param name="cancellationToken">Token to cancel the echo request.</param>
    /// <returns>Status, address and time of the reply.</returns>
    private async Task<TracerouteProbe> ProbeAsync(IPAddress ipAddress, int ttl, CancellationToken cancellationToken)
    {
        using var ping = new System.Net.NetworkInformation.Ping();

        // The time is measured: the round-trip time of the reply is 0 for "TTL expired"
        var stopwatch = Stopwatch.StartNew();

        var pingReply = await ping.SendPingAsync(ipAddress, TimeSpan.FromMilliseconds(_options.Timeout), _buffer,
            new PingOptions { Ttl = ttl, DontFragment = _options.DontFragment }, cancellationToken).ConfigureAwait(false);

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