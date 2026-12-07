using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Checks a web service with one HTTP(S) request per call. A status code of the success list (and a passed content
///     check) is up, another status code or a failed content check is down (<see cref="IPStatus.Unknown" /> with the
///     status code, not an error - the server answered), no response within the timeout is
///     <see cref="IPStatus.TimedOut" />. Name resolution, connection and TLS errors are thrown
///     (<see cref="HttpRequestException" />) and shown as error by the <see cref="HostMonitor" />.
/// </summary>
/// <remarks>
///     One <see cref="HttpClient" /> per probe: the connection is kept alive, so the first check includes the TCP and
///     TLS setup, the next ones only the request. The name of the URL is resolved by the client (system proxy, name
///     checked against the certificate).
/// </remarks>
public sealed class HTTPHostMonitorProbe : IHostMonitorProbe
{
    /// <summary>
    ///     Maximum number of bytes of the body read for a content check, the rest is ignored.
    /// </summary>
    public const int MaxContentLength = 1024 * 1024;

    private readonly Uri _url;
    private readonly int _timeout;
    private readonly HttpCheckOptions _options;
    private readonly IReadOnlyList<(int Start, int End)> _statusCodes;
    private readonly HttpClient _client;

    // IP address of the connection per host and port (keep-alive: the same until a new connection is opened), e.g. the
    // one of the redirect target next to the one of the URL
    private readonly ConcurrentDictionary<string, IPAddress> _remoteAddresses = new(StringComparer.OrdinalIgnoreCase);

    // IP address of the last connection: through a proxy, the connections go to the proxy (not to the host of the URL)
    private volatile IPAddress _remoteAddress;

    // Host and port of a connection that failed (e.g. a redirect target or the proxy), by the exception of the connect.
    // Matched with the exception of the check: a connect of an earlier check that timed out can still fail later (the
    // handler doesn't cancel it with the request), its host must not be shown for another error
    private readonly ConditionalWeakTable<Exception, DnsEndPoint> _failedEndPoints = new();

    // Key of the failed host and port in the data of the exception, see GetFailedEndPoint
    private const string FailedEndPointKey = "NETworkManager.FailedEndPoint";

    /// <summary>
    ///     Creates a new HTTP probe.
    /// </summary>
    /// <param name="url">URL to check (http or https).</param>
    /// <param name="timeout">Time in milliseconds to wait for the response (and the body of a content check).</param>
    /// <param name="options">Options of the check.</param>
    /// <exception cref="ArgumentException">The URL is not http(s) or the options are not valid.</exception>
    public HTTPHostMonitorProbe(Uri url, int timeout, HttpCheckOptions options)
    {
        if (url is not { IsAbsoluteUri: true } || url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("The URL must be an absolute http or https URL.", nameof(url));

        if (!options.IsValid || !HttpStatusCodeList.TryParse(options.StatusCodes, out _statusCodes))
            throw new ArgumentException("The options of the HTTP check are not valid.", nameof(options));

        _url = url;
        _timeout = timeout;
        _options = options;

        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = options.FollowRedirects,
            MaxAutomaticRedirections = 10,
            UseProxy = true,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.All,
            // DNS changes are picked up with a new connection
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            // Like the default connect, and the IP address that was connected to is kept (e.g. the load balancer; the
            // proxy if one is used)
            ConnectCallback = async (context, cancellationToken) =>
            {
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };

                try
                {
                    await socket.ConnectAsync(context.DnsEndPoint, cancellationToken).ConfigureAwait(false);

                    if (socket.RemoteEndPoint is IPEndPoint { Address: var address })
                    {
                        var remoteAddress = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;

                        _remoteAddresses[GetEndPointKey(context.DnsEndPoint.Host, context.DnsEndPoint.Port)] =
                            remoteAddress;
                        _remoteAddress = remoteAddress;
                    }

                    return new NetworkStream(socket, true);
                }
                catch (Exception ex)
                {
                    _failedEndPoints.AddOrUpdate(ex, context.DnsEndPoint);
                    socket.Dispose();
                    throw;
                }
            }
        };

        if (options.IgnoreCertificateErrors)
            handler.SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, _, _, _) => true
            };

        _client = new HttpClient(handler)
        {
            // The timeout of each request is set with its cancellation token
            Timeout = Timeout.InfiniteTimeSpan,
            DefaultRequestHeaders = { { "User-Agent", HttpClientHelper.UserAgent } }
        };
    }

    /// <inheritdoc />
    public string Name => _url.Scheme.ToUpperInvariant();

    /// <inheritdoc />
    public async Task<PingInfo> ProbeAsync(CancellationToken cancellationToken)
    {
        var timestamp = DateTime.Now;

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_timeout);

        var start = Stopwatch.GetTimestamp();

        try
        {
            using var request = new HttpRequestMessage(
                _options.Method == HttpCheckMethod.HEAD ? HttpMethod.Head : HttpMethod.Get, _url);

            // Completes with the headers; the body is only read here for a content check. GET still transfers it: on
            // dispose, the client reads up to 1 MB of the rest to reuse the connection, a larger one closes it (the next
            // check connects again) - HEAD for large pages
            using var response = await _client
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token).ConfigureAwait(false);

            // Time to the response headers (like the round-trip time of a ping)
            var time = (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            var statusCode = (int)response.StatusCode;

            var pingInfo = CreatePingInfo(timestamp, IPStatus.Success);
            pingInfo.IPAddress = GetRemoteAddress(response.RequestMessage?.RequestUri);
            pingInfo.Time = time;
            pingInfo.HttpStatusCode = statusCode;
            pingInfo.HttpReasonPhrase = response.ReasonPhrase;

            // A redirect that was not followed although redirects are followed (more than 10, e.g. a loop, or https to
            // http, which the client doesn't follow): the page can't be opened, also if 3xx are success status codes
            var redirectNotFollowed = _options.FollowRedirects && statusCode is >= 300 and <= 399 &&
                                      response.Headers.Location != null;

            if (redirectNotFollowed || !HttpStatusCodeList.Contains(_statusCodes, statusCode))
            {
                pingInfo.Status = IPStatus.Unknown;

                return pingInfo;
            }

            if (!_options.HasContentCheck)
                return pingInfo;

            var text = _options.ContentTarget == HttpContentTarget.Headers
                ? FormatHeaders(response)
                : WebPageResolver.Decode(
                    await WebPageResolver.ReadContentAsync(response, MaxContentLength, timeoutCts.Token)
                        .ConfigureAwait(false), response.Content.Headers.ContentType?.CharSet);

            if (!_options.IsContentMatch(text))
            {
                pingInfo.Status = IPStatus.Unknown;
                pingInfo.ContentCheckFailed = true;
            }

            return pingInfo;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // No (complete) response within the timeout - not an error, like a ping without a reply
            return CreatePingInfo(timestamp, IPStatus.TimedOut);
        }
        catch (HttpRequestException ex) when (FindFailedEndPoint(ex) is { } failedEndPoint)
        {
            // The host that failed can be another one than the host of the URL (redirect target, proxy)
            ex.Data[FailedEndPointKey] = failedEndPoint;
            throw;
        }
    }

    /// <summary>
    ///     Finds the host and port of the connect that caused the error of the check (the exception of the connect is
    ///     an inner exception of it).
    /// </summary>
    /// <param name="ex">Exception of the check.</param>
    /// <returns>Host and port, null if the error was not caused by a connect.</returns>
    private DnsEndPoint FindFailedEndPoint(Exception ex)
    {
        for (var inner = ex; inner != null; inner = inner.InnerException)
            if (_failedEndPoints.TryGetValue(inner, out var endPoint))
                return endPoint;

        return null;
    }

    /// <summary>
    ///     Gets the host and port of the connection that failed in a check (e.g. a redirect target or the proxy, not
    ///     necessarily the host of the URL).
    /// </summary>
    /// <param name="ex">Exception of the check.</param>
    /// <returns>Host and port, null if no connection failed (e.g. a TLS error).</returns>
    public static DnsEndPoint GetFailedEndPoint(HttpRequestException ex)
    {
        return ex.Data[FailedEndPointKey] as DnsEndPoint;
    }

    /// <summary>
    ///     Formats the headers of a response (incl. the content headers, e.g. Content-Type) as "Name: Value" lines,
    ///     several values of a header separated by ", ". Searched by a content check of the headers.
    /// </summary>
    /// <param name="response">Response.</param>
    /// <returns>One line per header.</returns>
    public static string FormatHeaders(HttpResponseMessage response)
    {
        return string.Join("\n", response.Headers.Concat(response.Content.Headers)
            .Select(x => $"{x.Key}: {string.Join(", ", x.Value)}"));
    }

    /// <summary>
    ///     Checks if the requests to a URL go through a proxy (system proxy): the IP address of the connection is then
    ///     the one of the proxy.
    /// </summary>
    /// <param name="url">URL.</param>
    /// <returns>True if a proxy is used for the URL.</returns>
    public static bool UsesProxy(Uri url)
    {
        try
        {
            return HttpClient.DefaultProxy.GetProxy(url) is { } proxy && proxy != url;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    ///     Gets the IP address of the connection that served a response: the one to the host and port of its request
    ///     (after redirects the last one), otherwise the last connection (e.g. to the proxy).
    /// </summary>
    /// <param name="requestUri">URL of the request of the response.</param>
    /// <returns>IP address, null before the first connection.</returns>
    private IPAddress GetRemoteAddress(Uri requestUri)
    {
        return requestUri != null &&
               _remoteAddresses.TryGetValue(GetEndPointKey(requestUri.IdnHost, requestUri.Port), out var address)
            ? address
            : _remoteAddress;
    }

    // An IPv6 address with or without brackets
    private static string GetEndPointKey(string host, int port)
    {
        return $"{host.Trim('[', ']')}:{port}";
    }

    private PingInfo CreatePingInfo(DateTime timestamp, IPStatus status)
    {
        return new PingInfo(timestamp, null, status)
        {
            Method = HostMonitorMethod.HTTP,
            Url = _url.AbsoluteUri
        };
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _client.Dispose();
    }
}
