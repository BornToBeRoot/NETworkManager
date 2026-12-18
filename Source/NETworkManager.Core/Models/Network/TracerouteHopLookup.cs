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

    // Result of ip-api.com that started the pause (error or rate limit), see GetPausedResult
    private static IPGeolocationResult _ipGeolocationPauseCause;

    // The reason of the pause was returned once in this run (1), see GetPausedResult
    private int _isPauseReported;

    /// <summary>
    ///     Looks up the hostname and IP geolocation of a hop.
    /// </summary>
    /// <param name="ipAddress">Address of the hop, <see langword="null" /> without reply.</param>
    /// <param name="cancellationToken">Token to cancel the lookups.</param>
    /// <param name="isRetry">
    ///     Only the missing IP geolocation is checked again (continuous mode): the hostname is not resolved again
    ///     (<see langword="null" />).
    /// </param>
    /// <returns>
    ///     Hostname (empty without PTR record or on error, <see langword="null" /> for a retry), IP geolocation result (see
    ///     <see cref="TracerouteHop.GetIPGeolocationResult" />, never <see langword="null" />) and the time after which
    ///     the IP geolocation can be checked again if it is missing (failed, rate limit, paused), otherwise
    ///     <see langword="null" />.
    /// </returns>
    public async Task<(string Hostname, IPGeolocationResult IPGeolocationResult, TimeSpan? IPGeolocationRetryAfter)>
        LookupAsync(IPAddress ipAddress, CancellationToken cancellationToken, bool isRetry = false)
    {
        var hostname = isRetry ? null : string.Empty;

        if (resolveHostname && !isRetry && ipAddress != null)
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
            return (hostname, GetPausedResult(pause), pause);

        await IPGeolocationLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        // Failed or rate limited while this lookup waited: no request that waits for the timeout / fails again
        if (GetPauseRemaining() is { } pauseAfterWait)
        {
            IPGeolocationLock.Release();

            return (hostname, GetPausedResult(pauseAfterWait), pauseAfterWait);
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

        // When the request has ended, not when the lookup is canceled: the request can't be canceled and runs on (until
        // its timeout). The pause is also set if the run was stopped meanwhile (the next run would wait for the timeout
        // again), before the next request may be sent.
        _ = request.ContinueWith(task =>
        {
            if (task.IsCompletedSuccessfully &&
                TracerouteHop.GetIPGeolocationRetryDelay(task.Result) is { } pauseDelay)
            {
                Volatile.Write(ref _ipGeolocationPauseCause, task.Result);
                Interlocked.Exchange(ref _ipGeolocationPausedUntil, (DateTime.UtcNow + pauseDelay).Ticks);
            }

            IPGeolocationLock.Release();
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

        var ipGeolocationResult = await request.WaitAsync(cancellationToken).ConfigureAwait(false);

        // This run shows the reason itself (the result of the request)
        if (TracerouteHop.GetIPGeolocationRetryDelay(ipGeolocationResult) != null)
            Interlocked.Exchange(ref _isPauseReported, 1);

        return (hostname, TracerouteHop.GetIPGeolocationResult(ipGeolocationResult),
            TracerouteHop.GetIPGeolocationRetryDelay(ipGeolocationResult));
    }

    /// <summary>
    ///     Gets the result of a hop while the IP geolocation is paused: once per run with the reason of the pause (error
    ///     or rate limit, e.g. started by another tab), so the run shows its message; empty for the other hops.
    /// </summary>
    /// <param name="pause">Remaining time of the pause.</param>
    private IPGeolocationResult GetPausedResult(TimeSpan pause)
    {
        if (Interlocked.Exchange(ref _isPauseReported, 1) == 1)
            return TracerouteHop.GetIPGeolocationResult(null);

        return TracerouteHop.GetIPGeolocationResult(
            CreatePausedResult(Volatile.Read(ref _ipGeolocationPauseCause), pause));
    }

    /// <summary>
    ///     Creates the result that reports a pause of the IP geolocation: the error that started it (a copy, without the
    ///     IP geolocation), otherwise the rate limit with the remaining seconds (rounded up, never 0).
    /// </summary>
    /// <param name="cause">Result of ip-api.com that started the pause, <see langword="null" /> if unknown.</param>
    /// <param name="pause">Remaining time of the pause.</param>
    /// <returns>Result with the error or the rate limit.</returns>
    public static IPGeolocationResult CreatePausedResult(IPGeolocationResult cause, TimeSpan pause)
    {
        if (cause is { HasError: true })
            return new IPGeolocationResult
            {
                HasError = true, ErrorMessage = cause.ErrorMessage, ErrorCode = cause.ErrorCode, Error = cause.Error
            };

        return new IPGeolocationResult(true, Math.Max(1, (int)Math.Ceiling(pause.TotalSeconds)));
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
