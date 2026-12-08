using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Models.IPApi;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Hostname (PTR record) and IP geolocation of the hops of one trace or monitor run. After the first error of
///     ip-api.com (e.g. not reachable) no further hop is looked up: each request would wait for the timeout.
/// </summary>
/// <param name="resolveHostname">Resolve the hostname of a hop.</param>
/// <param name="checkIPGeolocation">Check the IP geolocation of a public hop via ip-api.com.</param>
public sealed class TracerouteHopLookup(bool resolveHostname, bool checkIPGeolocation)
{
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
            ipGeolocationResult = await IPGeolocationService.GetInstance()
                .GetIPGeolocationAsync($"{ipAddress}").WaitAsync(cancellationToken).ConfigureAwait(false);

            if (ipGeolocationResult.HasError)
                _isIPGeolocationFailed = true;
        }

        return (hostname, TracerouteHop.GetIPGeolocationResult(ipGeolocationResult));
    }
}
