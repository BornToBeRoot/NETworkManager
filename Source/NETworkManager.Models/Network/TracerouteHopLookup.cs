using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Models.IPApi;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Hostname (PTR record) and IP geolocation of the hops of one trace or monitor run. After an error of ip-api.com
///     (e.g. not reachable) or its rate limit no hop is looked up for a while (in all runs): each request would wait for the timeout or
///     fail again (see <see cref="TracerouteHop.GetIPGeolocationRetryDelay" />). The requests
///     to ip-api.com are sent one after the other (also of different runs): many at the same time (the hops of the
///     continuous mode) fail with "could not connect".
/// </summary>
/// <param name="resolveHostname">Resolve the hostname of a hop.</param>
/// <param name="checkIPGeolocation">Check the IP geolocation of a public hop via ip-api.com.</param>
public sealed class TracerouteHopLookup(bool resolveHostname, bool checkIPGeolocation)
{
    // One request to ip-api.com at a time, see the class
    private static readonly SemaphoreSlim IPGeolocationLock = new(1, 1);

    // No IP geolocation until then (ticks of DateTime.UtcNow): after an error or the rate limit, for all runs (like the
    // lock, the requests of other tabs would fail too)
    private static long _ipGeolocationPausedUntil;

    /// <summary>
    ///     Looks up the hostname and IP geolocation of a hop.
    /// </summary>
    /// <param name="ipAddress">Address of the hop, <see langword="null" /> without reply.</param>
    /// <param name="cancellationToken">Token to cancel the lookups.</param>
    /// <returns>
    ///     Hostname (empty without PTR record or on error), IP geolocation result (see
    ///     <see cref="TracerouteHop.GetIPGeolocationResult" />, never <see langword="null" />) and the time after which
    ///     the IP geolocation can be checked again if it is missing (failed, rate limit, paused), otherwise
    ///     <see langword="null" />.
    /// </returns>
    public async Task<(string Hostname, IPGeolocationResult IPGeolocationResult, TimeSpan? IPGeolocationRetryAfter)>
        LookupAsync(IPAddress ipAddress, CancellationToken cancellationToken)
    {
        var hostname = string.Empty;

        if (resolveHostname && ipAddress != null)
        {
            try
            {
                hostname = await DNSClient.GetInstance().ResolvePtrOrEmptyAsync(ipAddress, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // E.g. the DNS client failed: the hop is shown without hostname, the trace goes on
            }
        }

        if (!checkIPGeolocation || !TracerouteHop.IsPublicAddress(ipAddress))
            return (hostname, TracerouteHop.GetIPGeolocationResult(null), null);

        if (GetPauseRemaining() is { } pause)
            return (hostname, TracerouteHop.GetIPGeolocationResult(null), pause);

        await IPGeolocationLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        // Failed or rate limited while this lookup waited: no request that waits for the timeout / fails again
        if (GetPauseRemaining() is { } pauseAfterWait)
        {
            IPGeolocationLock.Release();

            return (hostname, TracerouteHop.GetIPGeolocationResult(null), pauseAfterWait);
        }

        Task<IPGeolocationResult> request;

        try
        {
            request = IPGeolocationService.GetInstance().GetIPGeolocationAsync($"{ipAddress}");
        }
        catch
        {
            IPGeolocationLock.Release();
            throw;
        }

        // Released when the request has ended, not when the lookup is canceled: the request can't be canceled
        // and runs on (until its timeout), the next one must not be sent at the same time
        _ = request.ContinueWith(_ => IPGeolocationLock.Release(), CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

        var ipGeolocationResult = await request.WaitAsync(cancellationToken).ConfigureAwait(false);

        var retryAfter = TracerouteHop.GetIPGeolocationRetryDelay(ipGeolocationResult);

        if (retryAfter is { } delay)
            Interlocked.Exchange(ref _ipGeolocationPausedUntil, (DateTime.UtcNow + delay).Ticks);

        return (hostname, TracerouteHop.GetIPGeolocationResult(ipGeolocationResult), retryAfter);
    }

    /// <summary>
    ///     Gets the time until IP geolocation is checked again after an error or the rate limit, otherwise
    ///     <see langword="null" />.
    /// </summary>
    private TimeSpan? GetPauseRemaining()
    {
        var remaining = new DateTime(Interlocked.Read(ref _ipGeolocationPausedUntil), DateTimeKind.Utc) -
                        DateTime.UtcNow;

        return remaining > TimeSpan.Zero ? remaining : null;
    }
}
