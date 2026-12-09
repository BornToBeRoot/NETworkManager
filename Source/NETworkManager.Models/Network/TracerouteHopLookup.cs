using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Models.IPApi;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Hostname (PTR record) and IP geolocation of the hops of one trace or monitor run. After the first error of
///     ip-api.com (e.g. not reachable) no further hop is looked up: each request would wait for the timeout. The requests
///     to ip-api.com are sent one after the other (also of different runs): many at the same time (the hops of the
///     continuous mode) fail with "could not connect".
/// </summary>
/// <param name="resolveHostname">Resolve the hostname of a hop.</param>
/// <param name="checkIPGeolocation">Check the IP geolocation of a public hop via ip-api.com.</param>
public sealed class TracerouteHopLookup(bool resolveHostname, bool checkIPGeolocation)
{
    // One request to ip-api.com at a time, see the class
    private static readonly SemaphoreSlim IPGeolocationLock = new(1, 1);

    // Set by concurrent lookups of the monitor
    private volatile bool _isIPGeolocationFailed;

    /// <summary>
    ///     Looks up the hostname and IP geolocation of a hop.
    /// </summary>
    /// <param name="ipAddress">Address of the hop, <see langword="null" /> without reply.</param>
    /// <param name="cancellationToken">Token to cancel the lookups.</param>
    /// <returns>
    ///     Hostname (empty without PTR record or on error) and IP geolocation result (see
    ///     <see cref="TracerouteHop.GetIPGeolocationResult" />, never <see langword="null" />).
    /// </returns>
    public async Task<(string Hostname, IPGeolocationResult IPGeolocationResult)> LookupAsync(IPAddress ipAddress,
        CancellationToken cancellationToken)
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

        IPGeolocationResult ipGeolocationResult = null;

        if (checkIPGeolocation && !_isIPGeolocationFailed && TracerouteHop.IsPublicAddress(ipAddress))
        {
            await IPGeolocationLock.WaitAsync(cancellationToken).ConfigureAwait(false);

            // Failed while this lookup waited: no request that waits for the timeout again
            if (_isIPGeolocationFailed)
            {
                IPGeolocationLock.Release();
            }
            else
            {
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

                ipGeolocationResult = await request.WaitAsync(cancellationToken).ConfigureAwait(false);

                if (ipGeolocationResult.HasError)
                    _isIPGeolocationFailed = true;
            }
        }

        return (hostname, TracerouteHop.GetIPGeolocationResult(ipGeolocationResult));
    }
}
