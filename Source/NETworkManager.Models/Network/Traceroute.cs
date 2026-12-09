using System;
using System.Collections.Generic;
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
    ///     Traces the route to the IP address in the background. Raises <see cref="HopReceived" /> for every hop (a router
    ///     on the way as soon as it answered, see <see cref="TracerouteHop.IsRouterOnTheWay" />, the others in hop
    ///     order), <see cref="AddressResolved" /> when its hostname / IP geolocation are known and
    ///     <see cref="TraceComplete" /> exactly once at the end (destination reached or unreachable, maximum hops reached,
    ///     canceled or failed).
    /// </summary>
    /// <param name="ipAddress">IP address of the destination.</param>
    /// <param name="cancellationToken">Token to cancel the trace (also the running pings and lookups).</param>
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
    ///     Probes the hops in parallel (see <see cref="TracerouteHopScheduler" />) until the destination is reached or
    ///     unreachable, the maximum hops are reached or the trace is canceled. A router on the way is shown as soon as it
    ///     answered, the other hops (that may end the route) as soon as they and the hops before them are done; the
    ///     hostname and IP geolocation follow with <see cref="AddressResolved" />.
    /// </summary>
    /// <param name="ipAddress">IP address of the destination.</param>
    /// <param name="cancellationToken">Token to cancel the trace.</param>
    /// <returns>Arguments of the end of the trace.</returns>
    private async Task<TracerouteCompleteArgs> TraceHopsAsync(IPAddress ipAddress, CancellationToken cancellationToken)
    {
        var lookup = new TracerouteHopLookup(_options.ResolveHostname, _options.CheckIPApiIPGeolocation);
        var lookups = new List<Task>();

        // Hops shown before the hops before them were done (only used in the callbacks of the scheduler, never
        // concurrently)
        var shownHops = new HashSet<int>();

        TracerouteCompleteArgs endArgs = null;

        // Last hop handled in hop order (shown, the route goes on): on a cancel, the routers after it that were shown
        // before the hops before them were done are removed (no gaps in the list)
        var lastHandledHop = 0;

        try
        {
            await TracerouteHopScheduler.ProbeInOrderAsync(_options.MaximumHops,
                (hop, token) => ProbeHopAsync(ipAddress, hop, token),
                (hop, result) =>
                {
                    endArgs = HandleHop(ipAddress, hop, result, shownHops.Contains(hop), lookup, lookups,
                        cancellationToken);

                    // Shown (not canceled, not failed)
                    if (endArgs is not { IsCanceled: true } and not { Exception: not null })
                        lastHandledHop = hop;

                    return endArgs != null;
                }, cancellationToken, onProbed: (hop, result) =>
                {
                    // Canceled after the pings of the hop: no hop after the cancel
                    if (cancellationToken.IsCancellationRequested || result.Error != null ||
                        !TracerouteHop.IsRouterOnTheWay(result.Probes, ipAddress))
                        return;

                    ShowHop(hop, result.Probes, lookup, lookups, cancellationToken);
                    shownHops.Add(hop);
                }).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Canceled by the user: see below (with the last hop)
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Unexpected error: the routers shown after the last handled hop are removed (no gaps)
            endArgs = new TracerouteCompleteArgs(exception: ex, lastHop: lastHandledHop);
        }
        finally
        {
            // Hostname and IP geolocation of the shown hops (end with the cancel): no event after TraceComplete
            try
            {
                await Task.WhenAll(lookups).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Canceled or failed lookups are ignored (see LookupHopAsync)
            }
        }

        // The route ended before the cancel (e.g. while the last lookups were running): its result
        if (endArgs is { IsCanceled: false })
            return endArgs;

        if (cancellationToken.IsCancellationRequested)
            return new TracerouteCompleteArgs(isCanceled: true, lastHop: lastHandledHop);

        return endArgs ?? new TracerouteCompleteArgs(maximumHopsReached: _options.MaximumHops);
    }

    /// <summary>
    ///     Sends the three pings of a hop at the same time.
    /// </summary>
    /// <returns>
    ///     The pings (a failed one like a lost one), or the error if all failed (e.g. no network). Throws only when
    ///     canceled.
    /// </returns>
    private async Task<(TracerouteProbe[] Probes, Exception Error)> ProbeHopAsync(IPAddress ipAddress, int hop,
        CancellationToken cancellationToken)
    {
        Task<TracerouteProbe>[] tasks = [
            ProbeAsync(ipAddress, hop, cancellationToken), ProbeAsync(ipAddress, hop, cancellationToken),
            ProbeAsync(ipAddress, hop, cancellationToken)
        ];

        try
        {
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // A failed ping (e.g. a transmit error, any exception) is shown like a lost one. If all pings of the hop
            // failed (e.g. no network), the trace ends with the error.
            if (!tasks.Any(task => task.IsCompletedSuccessfully))
                return (null, ex);
        }

        cancellationToken.ThrowIfCancellationRequested();

        return (tasks.Select(task =>
            task.IsCompletedSuccessfully ? task.Result : new TracerouteProbe(IPStatus.Unknown, null, 0)).ToArray(), null);
    }

    /// <summary>
    ///     Handles a hop in hop order: shows it (unless it is already shown) and checks if the route ends with it.
    /// </summary>
    /// <returns>Arguments of the end of the trace if it ends with this hop, otherwise <see langword="null" />.</returns>
    private TracerouteCompleteArgs HandleHop(IPAddress ipAddress, int hop,
        (TracerouteProbe[] Probes, Exception Error) result, bool isShown, TracerouteHopLookup lookup,
        List<Task> lookups, CancellationToken cancellationToken)
    {
        // Canceled after the pings of the hop: no hop after the cancel
        if (cancellationToken.IsCancellationRequested)
            return new TracerouteCompleteArgs(isCanceled: true);

        if (result.Error != null)
            return new TracerouteCompleteArgs(exception: result.Error, lastHop: hop - 1);

        var probes = result.Probes;

        if (!isShown)
            ShowHop(hop, probes, lookup, lookups, cancellationToken);

        // E.g. "destination host unreachable" from a router, or the target rejects the ping (e.g. a firewall): the trace
        // ends there like tracert, with the reason. Checked first, the target can answer with its own address.
        if (TracerouteHop.GetUnreachableStatus(probes) is { } unreachableStatus)
            return new TracerouteCompleteArgs(unreachableStatus: unreachableStatus, lastHop: hop);

        if (TracerouteHop.IsDestinationReached(TracerouteHop.GetAddress(probes), ipAddress) ||
            TracerouteHop.HasEchoReply(probes))
            return new TracerouteCompleteArgs(lastHop: hop);

        return null;
    }

    /// <summary>
    ///     Shows a hop and starts the lookup of its address.
    /// </summary>
    private void ShowHop(int hop, TracerouteProbe[] probes, TracerouteHopLookup lookup, List<Task> lookups,
        CancellationToken cancellationToken)
    {
        var ipAddressHop = TracerouteHop.GetAddress(probes);

        OnHopReceived(new TracerouteHopReceivedArgs(new TracerouteHopInfo(hop,
            probes[0].Status, probes[0].Time,
            probes[1].Status, probes[1].Time,
            probes[2].Status, probes[2].Time,
            ipAddressHop, string.Empty, TracerouteHop.GetIPGeolocationResult(null))));

        // After HopReceived: the hop is shown before its hostname / IP geolocation
        if (ipAddressHop != null && (_options.ResolveHostname || _options.CheckIPApiIPGeolocation))
            lookups.Add(LookupHopAsync(hop, ipAddressHop, lookup, cancellationToken));
    }

    /// <summary>
    ///     Looks up the hostname and IP geolocation of a hop and raises <see cref="AddressResolved" />.
    /// </summary>
    private async Task LookupHopAsync(int hop, IPAddress ipAddress, TracerouteHopLookup lookup,
        CancellationToken cancellationToken)
    {
        try
        {
            var (hostname, ipGeolocationResult, _) =
                await lookup.LookupAsync(ipAddress, cancellationToken).ConfigureAwait(false);

            if (!cancellationToken.IsCancellationRequested)
                OnAddressResolved(new TracerouteAddressResolvedArgs(hop, ipAddress, hostname, ipGeolocationResult));
        }
        catch (Exception)
        {
            // Canceled, or the lookup failed: the hop is shown without hostname / IP geolocation
        }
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

    /// <summary>
    ///     Occurs when the hostname and IP geolocation of a shown hop are known (before <see cref="TraceComplete" />).
    /// </summary>
    public event EventHandler<TracerouteAddressResolvedArgs> AddressResolved;

    private void OnAddressResolved(TracerouteAddressResolvedArgs e)
    {
        AddressResolved?.Invoke(this, e);
    }

    public event EventHandler<TracerouteCompleteArgs> TraceComplete;

    private void OnTraceComplete(TracerouteCompleteArgs e)
    {
        TraceComplete?.Invoke(this, e);
    }

    #endregion
}