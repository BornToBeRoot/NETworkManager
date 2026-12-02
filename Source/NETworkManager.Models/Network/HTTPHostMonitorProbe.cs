using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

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

    // IP address of the last connection (keep-alive: the same until a new connection is opened)
    private volatile IPAddress _remoteAddress;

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
                        _remoteAddress = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;

                    return new NetworkStream(socket, true);
                }
                catch
                {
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
            DefaultRequestHeaders = { { "User-Agent", "NETworkManager" } }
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

            // Headers only: the body is not read, unless the content check needs it
            using var response = await _client
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token).ConfigureAwait(false);

            // Time to the response headers (like the round-trip time of a ping)
            var time = (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            var statusCode = (int)response.StatusCode;

            var pingInfo = CreatePingInfo(timestamp, IPStatus.Success);
            pingInfo.IPAddress = _remoteAddress;
            pingInfo.Time = time;
            pingInfo.HttpStatusCode = statusCode;
            pingInfo.HttpReasonPhrase = response.ReasonPhrase;

            if (!HttpStatusCodeList.Contains(_statusCodes, statusCode))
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
