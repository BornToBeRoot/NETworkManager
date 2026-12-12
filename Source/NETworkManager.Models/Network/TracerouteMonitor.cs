using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using log4net;

namespace NETworkManager.Models.Network;

/// <summary>
///     Continuous mode of the traceroute: discovers the route with one ping per TTL sent in parallel (see
///     <see cref="TracerouteHopScheduler" />), then pings every hop (TTL) on its own until it is canceled - one ping, then
///     <see cref="WaitTime" />, so a hop that doesn't answer (timeout) doesn't slow the others. The hops start spread over
///     the wait time, so they are not pinged all at once. Hostname and IP geolocation are looked up once per address.
/// </summary>
/// <remarks>
///     The events are raised on thread pool threads (<see cref="SampleReceived" /> concurrently for different hops).
/// </remarks>
public sealed class TracerouteMonitor
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(TracerouteMonitor));

    #region Variables

    private readonly TracerouteOptions _options;

    // Data sent with the ping, created once (see TracerouteOptions.BufferSize)
    private readonly byte[] _buffer;

    private readonly TracerouteHopLookup _lookup;

    // Addresses whose hostname / IP geolocation was looked up (or is being looked up) in this run, with the time it is
    // looked up again (UTC): the IP geolocation is missing (error, rate limit), otherwise DateTime.MaxValue
    private readonly ConcurrentDictionary<IPAddress, DateTime> _knownAddresses = new();

    // Addresses whose hostname was resolved (a retry only checks the missing IP geolocation)
    private readonly ConcurrentDictionary<IPAddress, byte> _hostnameKnown = new();

    // Lookups of new addresses: awaited before MonitorComplete, so no event follows it
    private readonly ConcurrentDictionary<Task, byte> _lookups = new();

    // Hops monitored, see ShortenRoute
    private int _hopCount;
    private readonly object _hopCountLock = new();

    // Cancels the pings of a hop (index hop - 1) when the route is shortened, linked to the token of the run
    private CancellationTokenSource[] _hopCancellationTokenSources = [];

    #endregion

    #region Constructor

    /// <summary>
    ///     Creates a new monitor. One instance per run.
    /// </summary>
    /// <param name="options">Options of the traceroute (timeout, buffer, maximum hops, lookups).</param>
    public TracerouteMonitor(TracerouteOptions options)
    {
        _options = options;
        _buffer = new byte[options.BufferSize];
        _lookup = new TracerouteHopLookup(options.ResolveHostname, options.CheckIPApiIPGeolocation);
    }

    #endregion

    #region Properties

    /// <summary>
    ///     Time in milliseconds to wait after a ping of a hop before its next ping. Default is 1000 ms.
    /// </summary>
    public int WaitTime { get; init; } = 1000;

    #endregion

    #region Methods

    /// <summary>
    ///     Starts the monitor in the background. It runs until the token is canceled; <see cref="MonitorComplete" /> is
    ///     raised exactly once at the end (canceled, failed or no hop answered the discovery).
    /// </summary>
    /// <param name="ipAddress">IP address of the destination.</param>
    /// <param name="cancellationToken">Token to stop the monitor.</param>
    public void Start(IPAddress ipAddress, CancellationToken cancellationToken)
    {
        // Not started with the token: a monitor canceled before it started still raises MonitorComplete
        _ = Task.Run(() => RunAsync(ipAddress, cancellationToken), CancellationToken.None);
    }

    /// <summary>
    ///     Runs the monitor until the token is canceled. Never throws; <see cref="MonitorComplete" /> is raised on every
    ///     exit.
    /// </summary>
    /// <param name="ipAddress">IP address of the destination.</param>
    /// <param name="cancellationToken">Token to stop the monitor.</param>
    /// <returns>Task that completes when the monitor has stopped.</returns>
    public async Task RunAsync(IPAddress ipAddress, CancellationToken cancellationToken)
    {
        TracerouteCompleteArgs completeArgs;

        try
        {
            completeArgs = await MonitorAsync(ipAddress, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            completeArgs = new TracerouteCompleteArgs(isCanceled: true);
        }
        catch (Exception ex)
        {
            completeArgs = new TracerouteCompleteArgs(exception: ex);
        }

        // Lookups of new addresses end with the cancel (or fail): no event after MonitorComplete
        try
        {
            await Task.WhenAll(_lookups.Keys).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Canceled or failed lookups are ignored (see LookupAddressAsync)
        }

        // Outside the try: an exception of a subscriber doesn't raise the event a second time
        OnMonitorComplete(completeArgs);
    }

    /// <summary>
    ///     Discovers the route, then pings the hops until the token is canceled.
    /// </summary>
    /// <param name="ipAddress">IP address of the destination.</param>
    /// <param name="cancellationToken">Token to stop the monitor.</param>
    /// <returns>Arguments of the end (only without hops; canceled throws).</returns>
    private async Task<TracerouteCompleteArgs> MonitorAsync(IPAddress ipAddress, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return new TracerouteCompleteArgs(isCanceled: true);

        var timestamp = DateTime.Now;

        // One ping per TTL, in parallel without a burst (see TracerouteHopScheduler): the route is known after about one
        // timeout (a trace hop by hop can take minutes if hops don't answer). Ends with the destination.
        var results = new List<(TracerouteProbe Probe, Exception Error)>();

        await TracerouteHopScheduler.ProbeInOrderAsync(_options.MaximumHops,
            (ttl, token) => DiscoverAsync(ipAddress, ttl, token),
            (_, result) =>
            {
                results.Add(result);

                return TracerouteMonitorHelper.IsRouteEnd(result.Probe, ipAddress);
            }, cancellationToken).ConfigureAwait(false);

        // A failed ping is shown like a lost one. If all pings failed (e.g. no network), the monitor ends with the error
        // (like the trace).
        if (results.Count > 0 && results.All(x => x.Error != null))
            throw results[0].Error;

        // Stopped while the pings of the discovery were sent: stopped, not "no hop answered"
        if (cancellationToken.IsCancellationRequested)
            return new TracerouteCompleteArgs(isCanceled: true);

        var probes = results.Select(x => x.Probe).ToArray();

        var discoveryResult = TracerouteMonitorHelper.GetDiscoveryResult(probes, ipAddress);

        // No hop answered (e.g. all pings are filtered): nothing to monitor (shown with its own message)
        if (discoveryResult.HopCount == 0)
            return new TracerouteCompleteArgs(maximumHopsReached: _options.MaximumHops);

        var hopProbes = probes.Take(discoveryResult.HopCount).ToArray();

        // Shown right away: hostname and IP geolocation follow with AddressResolved (ip-api.com one after the other,
        // see TracerouteHopLookup)
        var hops = hopProbes.Select((probe, index) =>
            // The discovery sends one ping per hop: the other two are not sent. The statistics are filled by the
            // receiver of the samples (on its thread, e.g. the UI).
            new TracerouteHopInfo(index + 1, probe.Status, probe.Time, IPStatus.Unknown, 0, IPStatus.Unknown, 0,
                    TracerouteMonitorHelper.GetAddress(probe), string.Empty, TracerouteHop.GetIPGeolocationResult(null))
                { Statistics = new TracerouteHopStatistics() }).ToArray();

        OnHopsDiscovered(new TracerouteHopsDiscoveredArgs(hops, discoveryResult));

        // The ping of the discovery is the first one of each hop (a failed ping with its error, like the later ones)
        for (var i = 0; i < hopProbes.Length; i++)
            OnSampleReceived(new TracerouteSampleReceivedArgs(i + 1, hopProbes[i], timestamp, results[i].Error));

        // Hostname and IP geolocation of each address once, in the order of the hops
        foreach (var hop in hops.Where(x => x.IPAddress != null))
        {
            if (TryStartLookup(hop.IPAddress, out var isRetry))
                TrackLookup(LookupAddressAsync(hop.Hop, hop.IPAddress, isRetry, cancellationToken));
        }

        _hopCount = hopProbes.Length;
        _hopCancellationTokenSources = hopProbes
            .Select(_ => CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)).ToArray();

        try
        {
            // Until canceled (the loops throw OperationCanceledException). Started spread over the wait time: the hops
            // are not pinged all at once.
            await Task.WhenAll(Enumerable.Range(1, hopProbes.Length)
                    .Select(hop => MonitorHopAsync(ipAddress, hop,
                        TracerouteMonitorHelper.GetStartOffset(hop, hopProbes.Length, WaitTime),
                        _hopCancellationTokenSources[hop - 1].Token, cancellationToken)))
                .ConfigureAwait(false);
        }
        finally
        {
            foreach (var hopCancellationTokenSource in _hopCancellationTokenSources)
                hopCancellationTokenSource.Dispose();
        }

        return new TracerouteCompleteArgs(isCanceled: true);
    }

    /// <summary>
    ///     Pings one hop until the token is canceled: wait, ping, report.
    /// </summary>
    /// <param name="ipAddress">IP address of the destination.</param>
    /// <param name="hop">Hop (TTL).</param>
    /// <param name="startOffset">Time in milliseconds added to the first wait (see <see cref="TracerouteMonitorHelper.GetStartOffset" />).</param>
    /// <param name="hopCancellationToken">Token of the hop: canceled with the monitor or when the route is shortened.</param>
    /// <param name="cancellationToken">Token to stop the monitor.</param>
    private async Task MonitorHopAsync(IPAddress ipAddress, int hop, int startOffset,
        CancellationToken hopCancellationToken, CancellationToken cancellationToken)
    {
        var wait = WaitTime + startOffset;

        try
        {
            while (true)
            {
                await Task.Delay(wait, hopCancellationToken).ConfigureAwait(false);

                wait = WaitTime;

                var timestamp = DateTime.Now;

                TracerouteProbe probe;
                Exception error = null;

                try
                {
                    probe = await SendAsync(ipAddress, hop, hopCancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (!hopCancellationToken.IsCancellationRequested)
                {
                    // E.g. a PingException while the network adapter / VPN is gone: counted as lost, keep pinging
                    probe = new TracerouteProbe(IPStatus.Unknown, null, 0);
                    error = ex;
                }

                // Removed from the route while the ping was sent: no sample of a removed hop
                hopCancellationToken.ThrowIfCancellationRequested();

                // An error of a subscriber doesn't stop the loop of the hop silently (it would only be seen after the
                // stop)
                try
                {
                    OnSampleReceived(new TracerouteSampleReceivedArgs(hop, probe, timestamp, error));

                    var address = TracerouteMonitorHelper.GetAddress(probe);

                    if (address != null && TryStartLookup(address, out var isRetry))
                        TrackLookup(LookupAddressAsync(hop, address, isRetry, cancellationToken));

                    // The destination answered a hop before the last one (e.g. its ping of the discovery was lost, or
                    // the route got shorter): the hops after it are the destination too
                    if (TracerouteMonitorHelper.IsDestinationReply(probe, ipAddress))
                        ShortenRoute(hop);
                }
                catch (Exception ex) when (!hopCancellationToken.IsCancellationRequested)
                {
                    Log.Error($"Error while handling a ping of hop {hop}", ex);
                }
            }
        }
        catch (OperationCanceledException) when (hopCancellationToken.IsCancellationRequested &&
                                                 !cancellationToken.IsCancellationRequested)
        {
            // Removed from the route (see ShortenRoute): the other hops go on
        }
    }

    /// <summary>
    ///     Ends the route at a hop that replied from the destination: the hops after it are no longer pinged and
    ///     <see cref="RouteShortened" /> is raised (only if the route was longer).
    /// </summary>
    /// <param name="hop">Hop (TTL) that replied from the destination.</param>
    private void ShortenRoute(int hop)
    {
        int previousHopCount;

        lock (_hopCountLock)
        {
            previousHopCount = _hopCount;

            if (hop >= previousHopCount)
                return;

            _hopCount = hop;
        }

        // Hops hop + 1 to the previous last hop (not this one: called by its loop). Before the event and each on its
        // own: an error of a callback of the cancel doesn't leave the other hops pinging.
        for (var i = hop; i < previousHopCount; i++)
        {
            try
            {
                _hopCancellationTokenSources[i].Cancel();
            }
            catch (Exception ex)
            {
                Log.Error($"Error while removing hop {i + 1} from the route", ex);
            }
        }

        OnRouteShortened(new TracerouteRouteShortenedArgs(hop));
    }

    /// <summary>
    ///     Gets whether the address must be looked up, see <see cref="TracerouteMonitorHelper.TryStartLookup" />.
    /// </summary>
    /// <param name="address">Address that answered.</param>
    /// <param name="isRetry">
    ///     Only the IP geolocation is checked again (the hostname is already known; after a failed first lookup it is
    ///     resolved again).
    /// </param>
    private bool TryStartLookup(IPAddress address, out bool isRetry)
    {
        isRetry = _hostnameKnown.ContainsKey(address);

        return TracerouteMonitorHelper.TryStartLookup(_knownAddresses, address, _options.ResolveHostname,
            _options.CheckIPApiIPGeolocation, DateTime.UtcNow);
    }

    /// <summary>
    ///     Looks up the hostname and IP geolocation of an address and raises <see cref="AddressResolved" />.
    /// </summary>
    private async Task LookupAddressAsync(int hop, IPAddress ipAddress, bool isRetry,
        CancellationToken cancellationToken)
    {
        try
        {
            var (hostname, ipGeolocationResult, retryAfter) =
                await _lookup.LookupAsync(ipAddress, cancellationToken, isRetry).ConfigureAwait(false);

            // IP geolocation missing (error, rate limit): looked up again by a later reply of the address
            if (retryAfter is { } delay)
                _knownAddresses[ipAddress] = DateTime.UtcNow + delay;

            // A failed first lookup (see below) resolves the hostname again on the retry
            if (hostname != null)
                _hostnameKnown.TryAdd(ipAddress, 0);

            // A retry without a new IP geolocation or message changes nothing: no event (the list and map would be
            // updated every minute)
            if (isRetry && ipGeolocationResult.Info == null && !ipGeolocationResult.HasError &&
                !ipGeolocationResult.RateLimitIsReached)
                return;

            if (!cancellationToken.IsCancellationRequested)
                OnAddressResolved(new TracerouteAddressResolvedArgs(hop, ipAddress, hostname, ipGeolocationResult));
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            // Canceled
        }
        catch (Exception)
        {
            // The lookup failed: shown without hostname / IP geolocation, looked up again later (like after an error of
            // ip-api.com)
            _knownAddresses[ipAddress] = DateTime.UtcNow + TracerouteHop.IPGeolocationErrorRetryDelay;
        }
    }

    /// <summary>
    ///     Keeps a running lookup until it ends, so <see cref="RunAsync" /> can wait for it.
    /// </summary>
    private void TrackLookup(Task task)
    {
        _lookups.TryAdd(task, 0);

        task.ContinueWith(t => _lookups.TryRemove(t, out _), TaskScheduler.Default);
    }

    /// <summary>
    ///     Ping of a hop of the discovery. Throws only when canceled.
    /// </summary>
    /// <returns>The ping, a failed one as lost with its error.</returns>
    private async Task<(TracerouteProbe Probe, Exception Error)> DiscoverAsync(IPAddress ipAddress, int ttl,
        CancellationToken cancellationToken)
    {
        try
        {
            return (await SendAsync(ipAddress, ttl, cancellationToken).ConfigureAwait(false), null);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            return (new TracerouteProbe(IPStatus.Unknown, null, 0), ex.GetBaseException());
        }
    }

    private Task<TracerouteProbe> SendAsync(IPAddress ipAddress, int ttl, CancellationToken cancellationToken)
    {
        return TracerouteProbe.SendAsync(ipAddress, ttl, _options.Timeout, _buffer, _options.DontFragment,
            cancellationToken);
    }

    #endregion

    #region Events

    /// <summary>
    ///     Occurs once after the discovery, before the first <see cref="SampleReceived" />.
    /// </summary>
    public event EventHandler<TracerouteHopsDiscoveredArgs> HopsDiscovered;

    private void OnHopsDiscovered(TracerouteHopsDiscoveredArgs e)
    {
        HopsDiscovered?.Invoke(this, e);
    }

    /// <summary>
    ///     Occurs after every ping of a hop (also the ping of the discovery).
    /// </summary>
    public event EventHandler<TracerouteSampleReceivedArgs> SampleReceived;

    private void OnSampleReceived(TracerouteSampleReceivedArgs e)
    {
        SampleReceived?.Invoke(this, e);
    }

    /// <summary>
    ///     Occurs when a hop before the last one replied from the destination: the hops after it are no longer pinged
    ///     (no sample of them follows, except one that was already being raised).
    /// </summary>
    public event EventHandler<TracerouteRouteShortenedArgs> RouteShortened;

    private void OnRouteShortened(TracerouteRouteShortenedArgs e)
    {
        RouteShortened?.Invoke(this, e);
    }

    /// <summary>
    ///     Occurs when the hostname and IP geolocation of an address that answered for the first time are known.
    /// </summary>
    public event EventHandler<TracerouteAddressResolvedArgs> AddressResolved;

    private void OnAddressResolved(TracerouteAddressResolvedArgs e)
    {
        AddressResolved?.Invoke(this, e);
    }

    /// <summary>
    ///     Occurs exactly once when the monitor has stopped. Always the last event.
    /// </summary>
    public event EventHandler<TracerouteCompleteArgs> MonitorComplete;

    private void OnMonitorComplete(TracerouteCompleteArgs e)
    {
        MonitorComplete?.Invoke(this, e);
    }

    #endregion
}
