using System;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;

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
            TracerouteCompleteArgs completeArgs;

            try
            {
                completeArgs = await TraceHopsAsync(ipAddress, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested)
            {
                // Canceled while the pings or lookups of a hop were running
                completeArgs = new TracerouteCompleteArgs(isCanceled: true);
            }
            catch (Exception ex)
            {
                completeArgs = new TracerouteCompleteArgs(exception: ex);
            }

            // Outside the try: an exception of a subscriber doesn't raise the event a second time
            OnTraceComplete(completeArgs);
        });
    }

    /// <summary>
    ///     Probes the hops until the destination is reached or unreachable, the maximum hops are reached or the trace is
    ///     canceled.
    /// </summary>
    /// <param name="ipAddress">IP address of the destination.</param>
    /// <param name="cancellationToken">Token to cancel the trace.</param>
    /// <returns>Arguments of the end of the trace.</returns>
    private async Task<TracerouteCompleteArgs> TraceHopsAsync(IPAddress ipAddress, CancellationToken cancellationToken)
    {
        var lookup = new TracerouteHopLookup(_options.ResolveHostname, _options.CheckIPApiIPGeolocation);

        for (var i = 1; i < _options.MaximumHops + 1; i++)
        {
            if (cancellationToken.IsCancellationRequested)
                return new TracerouteCompleteArgs(isCanceled: true);

            // Send 3 pings at the same time
            Task<TracerouteProbe>[] tasks = [
                ProbeAsync(ipAddress, i, cancellationToken), ProbeAsync(ipAddress, i, cancellationToken),
                ProbeAsync(ipAddress, i, cancellationToken)
            ];

            try
            {
                await Task.WhenAll(tasks).ConfigureAwait(false);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested &&
                                    tasks.Any(task => task.IsCompletedSuccessfully))
            {
                // A failed ping (e.g. a transmit error, any exception) is shown like a lost one. If all pings of the
                // hop failed (e.g. no network), the trace ends with the error.
            }

            var probes = tasks.Select(task =>
                task.IsCompletedSuccessfully ? task.Result : new TracerouteProbe(IPStatus.Unknown, null, 0)).ToArray();

            var ipAddressHop = TracerouteHop.GetAddress(probes);

            // Hostname (empty without PTR record or on error) and IP geolocation
            var (hostname, ipGeolocationResult, _) =
                await lookup.LookupAsync(ipAddressHop, cancellationToken).ConfigureAwait(false);

            // Canceled after the pings (e.g. no lookup ran, or one ended without throwing): no hop after the cancel
            if (cancellationToken.IsCancellationRequested)
                return new TracerouteCompleteArgs(isCanceled: true);

            OnHopReceived(new TracerouteHopReceivedArgs(new TracerouteHopInfo(i,
                probes[0].Status, probes[0].Time,
                probes[1].Status, probes[1].Time,
                probes[2].Status, probes[2].Time,
                ipAddressHop, hostname, ipGeolocationResult)));

            // E.g. "destination host unreachable" from a router, or the target rejects the ping (e.g. a firewall): the trace
            // ends there like tracert, with the reason. Checked first, the target can answer with its own address.
            if (TracerouteHop.GetUnreachableStatus(probes) is { } unreachableStatus)
                return new TracerouteCompleteArgs(unreachableStatus: unreachableStatus);

            if (TracerouteHop.IsDestinationReached(ipAddressHop, ipAddress) || TracerouteHop.HasEchoReply(probes))
                return new TracerouteCompleteArgs();
        }

        // Canceled during the last hop, otherwise the destination wasn't reached
        return cancellationToken.IsCancellationRequested
            ? new TracerouteCompleteArgs(isCanceled: true)
            : new TracerouteCompleteArgs(maximumHopsReached: _options.MaximumHops);
    }

    /// <summary>
    ///     Sends one ICMP echo request with the TTL of the hop.
    /// </summary>
    /// <param name="ipAddress">IP address of the destination.</param>
    /// <param name="ttl">TTL (hop) of the echo request.</param>
    /// <param name="cancellationToken">Token to cancel the echo request.</param>
    /// <returns>Status, address and time of the reply.</returns>
    private Task<TracerouteProbe> ProbeAsync(IPAddress ipAddress, int ttl, CancellationToken cancellationToken)
    {
        return TracerouteProbe.SendAsync(ipAddress, ttl, _options.Timeout, _buffer, _options.DontFragment,
            cancellationToken);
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