using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using log4net;
using NETworkManager.Utilities;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace NETworkManager.Models.RDAP;

/// <summary>
///     Client for the Registration Data Access Protocol (RDAP, RFC 7480, RFC 9082, RFC 9083, RFC 9224).
/// </summary>
public class RDAPClient : SingletonBase<RDAPClient>
{
    #region Variables

    private static readonly ILog Log = LogManager.GetLogger(typeof(RDAPClient));

    private const string RDAPMediaType = "application/rdap+json";

    /// <summary>
    ///     Maximum number of redirects to follow for one request.
    /// </summary>
    private const int MaxRedirects = 5;

    /// <summary>
    ///     Maximum size of a response (after decompression). Real RDAP responses are well below 1 MB. Larger responses
    ///     are rejected, so a broken or malicious server (e.g. a referral target) cannot exhaust the memory.
    /// </summary>
    public const long MaxResponseSize = 10 * 1024 * 1024;

    private static readonly JsonSerializerSettings SerializerSettings = new()
    {
        // Keep dates as strings. Newtonsoft would otherwise convert them to DateTime and lose the offset.
        DateParseHandling = DateParseHandling.None,
        MissingMemberHandling = MissingMemberHandling.Ignore,
        Converters = [new RDAPValueConverter(), new RDAPStringListConverter()],
        // Ignore members with an unexpected type (e.g. a number sent as string) instead of failing the whole response.
        Error = (_, args) => args.ErrorContext.Handled = true
    };

    private readonly HttpClient _client;

    /// <summary>
    ///     Client for registrar referrals. The URL is sent by the registry and therefore untrusted. Direct connections
    ///     are only made to the addresses that were checked when connecting (no second DNS lookup, see
    ///     <see cref="ConnectToPublicAddressAsync" />), which prevents DNS rebinding to local or private addresses.
    /// </summary>
    private readonly HttpClient _referralClient;

    #endregion

    #region Constructor

    public RDAPClient() : this(
        // Redirects are followed manually to limit the hops, detect loops and prevent HTTPS to HTTP downgrades.
        new HttpClientHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All
        },
        new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
            ConnectCallback = ConnectToPublicAddressAsync
        })
    {
    }

    /// <summary>
    ///     Creates a client with own message handlers (e.g. for tests).
    /// </summary>
    /// <param name="handler">Handler for requests to the registries.</param>
    /// <param name="referralHandler">Handler for referrals to the registrar.</param>
    public RDAPClient(HttpMessageHandler handler, HttpMessageHandler referralHandler)
    {
        _client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        _referralClient = new HttpClient(referralHandler) { Timeout = Timeout.InfiniteTimeSpan };

        foreach (var client in new[] { _client, _referralClient })
        {
            client.MaxResponseContentBufferSize = MaxResponseSize;
            client.DefaultRequestHeaders.UserAgent.ParseAdd(HttpClientHelper.UserAgent);
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(RDAPMediaType));
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }
    }

    #endregion

    #region Public methods

    /// <summary>
    ///     Executes an RDAP query.
    /// </summary>
    /// <param name="query">Query to execute (see <see cref="RDAPQueryParser" />).</param>
    /// <param name="cacheDirectory">Directory where the IANA bootstrap files are cached.</param>
    /// <param name="timeout">Timeout for each request.</param>
    /// <param name="followReferral">Follow the referral to the registrar's RDAP record (domain queries only).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Result of the query.</returns>
    /// <exception cref="RDAPException">If the query fails.</exception>
    public async Task<RDAPResult> QueryAsync(RDAPQuery query, string cacheDirectory, TimeSpan timeout,
        bool followReferral, CancellationToken cancellationToken = default)
    {
        var bootstrapService = RDAPBootstrapService.GetInstance();

        // TLD queries go directly to IANA and don't need the bootstrap files.
        if (query.Type != RDAPQueryType.TLD)
            await bootstrapService.EnsureUpToDateAsync(cacheDirectory, cancellationToken).ConfigureAwait(false);

        return await QueryServersAsync(query, bootstrapService.GetBaseUrls(query), timeout, followReferral,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    ///     Queries the servers in order until one answers.
    /// </summary>
    /// <param name="query">Query to execute.</param>
    /// <param name="baseUrls">Base URLs of the servers (see <see cref="RDAPBootstrapService.GetBaseUrls" />).</param>
    /// <param name="timeout">Timeout for each request.</param>
    /// <param name="followReferral">Follow the referral to the registrar's RDAP record (domain queries only).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Result of the query.</returns>
    /// <exception cref="RDAPException">If the query fails.</exception>
    public async Task<RDAPResult> QueryServersAsync(RDAPQuery query, List<string> baseUrls, TimeSpan timeout,
        bool followReferral, CancellationToken cancellationToken)
    {
        try
        {
            return await QueryServersCoreAsync(query, baseUrls, timeout, followReferral, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (RDAPException ex) when (ex.Kind is RDAPErrorKind.NotFound or RDAPErrorKind.BadRequest &&
                                       RDAPQueryParser.GetSecondLevelNameDomain(query) is { } secondLevel)
        {
            return await QueryServersCoreAsync(secondLevel, baseUrls, timeout, followReferral, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async Task<RDAPResult> QueryServersCoreAsync(RDAPQuery query, List<string> baseUrls, TimeSpan timeout,
        bool followReferral, CancellationToken cancellationToken)
    {
        RDAPException lastError = null;

        // Try the next server only on network errors and timeouts. Any HTTP answer is authoritative for the query,
        // except from an HTTPS address that isn't listed by the registry, but derived from its HTTP address (see
        // RDAPBootstrapService): another web server can answer there.
        foreach (var baseUrl in baseUrls)
        {
            try
            {
                var result = await GetAsync(query, baseUrl + query.PathSegment, timeout, cancellationToken)
                    .ConfigureAwait(false);

                if (followReferral && query.Type == RDAPQueryType.Domain)
                    await FollowReferralAsync(result, timeout, cancellationToken).ConfigureAwait(false);

                return result;
            }
            catch (RDAPException ex) when (ex.Kind is RDAPErrorKind.Network or RDAPErrorKind.Timeout ||
                                           (IsDerivedFromHttp(baseUrl, baseUrls) && !ex.IsRDAPAnswer))
            {
                Log.Warn($"RDAP request to {ex.RequestUrl} failed: {ex.Message}");

                // Keep an answer (e.g. not found) if the next address can't be reached.
                if (lastError == null || ex.Kind is not (RDAPErrorKind.Network or RDAPErrorKind.Timeout) ||
                    lastError.Kind is RDAPErrorKind.Network or RDAPErrorKind.Timeout)
                    lastError = ex;
            }
        }

        throw lastError ?? new RDAPException(RDAPErrorKind.NoServer);
    }

    /// <summary>
    ///     Gets the link to the registrar's RDAP record from a domain response. Links with "rel" containing "related"
    ///     and an RDAP media type are preferred, otherwise "related" links without a type that look like the RDAP URL of a
    ///     domain are used. Links to other objects (e.g. the network of a reverse zone) and to the response itself are
    ///     skipped (some registries add a "related" link to themselves).
    /// </summary>
    /// <param name="response">Domain response.</param>
    /// <param name="requestUrl">URL of the request that returned the response.</param>
    /// <returns>URL of the referral, or null if there is none.</returns>
    public static string GetReferralUrl(RDAPResponse response, string requestUrl)
    {
        // Broken servers may send null items in an array.
        var links = response.Links?.OfType<RDAPLink>().ToList() ?? [];

        var selfUrls = new List<string> { requestUrl };

        selfUrls.AddRange(links.Where(x => HasRel(x, "self")).Select(x => x.Href));

        return links
            .Where(x => HasRel(x, "related") && IsHttpUrl(x.Href) &&
                        !selfUrls.Any(self => UrlEquals(self, x.Href)) &&
                        (IsRDAPMediaType(x.Type) ? !IsOtherObjectUrl(x.Href) :
                            string.IsNullOrEmpty(x.Type) && IsDomainUrl(x.Href)))
            // A referral is only followed over HTTPS.
            .OrderByDescending(x => x.Href.StartsWith("https:", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(x => IsRDAPMediaType(x.Type))
            .FirstOrDefault()?.Href;
    }

    #endregion

    #region Methods

    /// <summary>
    ///     Decodes a response. JSON is always UTF-8 (RFC 8259 8.1), so the charset of the header, which can be wrong or
    ///     unknown (e.g. "utf8"), is only used if the response isn't valid UTF-8.
    /// </summary>
    private static string Decode(byte[] body, string charset)
    {
        try
        {
            return new UTF8Encoding(false, true).GetString(body).TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            try
            {
                return Encoding.GetEncoding(charset?.Trim('"') ?? string.Empty).GetString(body);
            }
            catch (ArgumentException)
            {
                return Encoding.UTF8.GetString(body).TrimStart('\uFEFF');
            }
        }
    }

    private static bool IsDerivedFromHttp(string baseUrl, List<string> baseUrls)
    {
        return baseUrl.StartsWith("https:", StringComparison.OrdinalIgnoreCase) &&
               baseUrls.Any(x => x.StartsWith("http:", StringComparison.OrdinalIgnoreCase));
    }

    private async Task FollowReferralAsync(RDAPResult result, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var referralUrl = GetReferralUrl(result.Response, result.RequestUrl);

        if (referralUrl == null)
            return;

        try
        {
            result.Referral = await GetAsync(result.Query, referralUrl, timeout, cancellationToken, true)
                .ConfigureAwait(false);
        }
        catch (RDAPException ex)
        {
            Log.Warn($"Referral to the registrar failed ({ex.Kind}): {ex.RequestUrl} - {ex.Message}");

            // The registry response is still valid if the registrar fails.
            result.ReferralError = ex;
        }
        catch (OperationCanceledException ex)
        {
            result.ReferralError = new RDAPException(RDAPErrorKind.ReferralCanceled, ex.Message, ex)
                { RequestUrl = referralUrl };
        }
        catch (Exception ex)
        {
            Log.Error($"Referral to {referralUrl} failed.", ex);
            result.ReferralError = new RDAPException(RDAPErrorKind.InvalidResponse, ex.Message, ex)
                { RequestUrl = referralUrl };
        }
    }

    /// <summary>
    ///     Sends a GET request, follows redirects and parses the response.
    /// </summary>
    /// <param name="query">Query.</param>
    /// <param name="url">URL to request.</param>
    /// <param name="timeout">Timeout for each request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="isReferral">
    ///     The URL comes from a response (registrar referral) and is untrusted: only HTTPS and no local or private
    ///     addresses are allowed, for the referral and each redirect.
    /// </param>
    private async Task<RDAPResult> GetAsync(RDAPQuery query, string url, TimeSpan timeout,
        CancellationToken cancellationToken, bool isReferral = false)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var currentUrl = new Uri(url);

        for (var redirects = 0; ; redirects++)
        {
            if (!visited.Add(currentUrl.AbsoluteUri) || redirects > MaxRedirects)
                throw new RDAPException(RDAPErrorKind.TooManyRedirects) { RequestUrl = currentUrl.AbsoluteUri };

            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(timeout);

            HttpResponseMessage response;
            string body;

            try
            {
                if (isReferral)
                    await ValidateReferralTargetAsync(currentUrl, timeoutSource.Token).ConfigureAwait(false);

                response = await (isReferral ? _referralClient : _client).GetAsync(currentUrl, timeoutSource.Token)
                    .ConfigureAwait(false);

                body = Decode(await response.Content.ReadAsByteArrayAsync(timeoutSource.Token).ConfigureAwait(false),
                    response.Content.Headers.ContentType?.CharSet);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (HttpRequestException ex) when (ex.InnerException is RDAPException inner)
            {
                // Blocked by ConnectToPublicAddressAsync.
                throw new RDAPException(inner.Kind, inner.Message, ex) { RequestUrl = currentUrl.AbsoluteUri };
            }
            catch (OperationCanceledException ex)
            {
                // The message is only logged, the view model shows a localized one.
                throw new RDAPException(RDAPErrorKind.Timeout,
                        FormattableString.Invariant($"Timeout after {timeout.TotalSeconds} s."), ex)
                    { RequestUrl = currentUrl.AbsoluteUri };
            }
            catch (HttpRequestException ex)
            {
                // The server is reachable if its response exceeds MaxResponseSize.
                throw new RDAPException(ex.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded
                    ? RDAPErrorKind.InvalidResponse
                    : RDAPErrorKind.Network, ex.Message, ex) { RequestUrl = currentUrl.AbsoluteUri };
            }
            catch (Exception ex) when (ex is not RDAPException)
            {
                // E.g. a redirect to an unsupported scheme or content that can't be decompressed.
                throw new RDAPException(RDAPErrorKind.InvalidResponse, ex.Message, ex)
                    { RequestUrl = currentUrl.AbsoluteUri };
            }

            using (response)
            {
                if (IsRedirect(response.StatusCode) && response.Headers.Location != null)
                {
                    // The server returns the complete URL of the query (RFC 7480 5.2).
                    if (!Uri.TryCreate(currentUrl, response.Headers.Location, out var location))
                        throw new RDAPException(RDAPErrorKind.InvalidResponse, "Invalid redirect.")
                            { RequestUrl = currentUrl.AbsoluteUri };

                    if (currentUrl.Scheme == Uri.UriSchemeHttps && location.Scheme != Uri.UriSchemeHttps)
                        throw new RDAPException(RDAPErrorKind.InsecureRedirect, location.AbsoluteUri)
                            { RequestUrl = currentUrl.AbsoluteUri };

                    currentUrl = location;
                    continue;
                }

                if (response.StatusCode != HttpStatusCode.OK)
                    throw CreateHttpException(response, body, currentUrl.AbsoluteUri);

                return CreateResult(query, currentUrl.AbsoluteUri, body);
            }
        }
    }

    /// <summary>
    ///     Checks the target of a referral, which is sent by the registry and therefore untrusted. Only HTTPS is allowed
    ///     (no downgrade to plain text) and the host must not resolve to a local or private address, so a response
    ///     cannot make the client send requests into the local network. If the host can't be resolved locally and the
    ///     request goes through a proxy, the referral is followed without the check, since the proxy resolves the host
    ///     (networks where only the proxy resolves public names).
    /// </summary>
    private static async Task ValidateReferralTargetAsync(Uri url, CancellationToken cancellationToken)
    {
        if (url.Scheme != Uri.UriSchemeHttps)
            throw new RDAPException(RDAPErrorKind.InsecureReferral, url.AbsoluteUri) { RequestUrl = url.AbsoluteUri };

        IPAddress[] addresses;

        if (url.IsLoopback)
        {
            addresses = [IPAddress.Loopback];
        }
        else if (IPAddress.TryParse(url.DnsSafeHost, out var ipAddress))
        {
            addresses = [ipAddress];
        }
        else
        {
            try
            {
                addresses = await Dns.GetHostAddressesAsync(url.DnsSafeHost, cancellationToken).ConfigureAwait(false);
            }
            catch (SocketException) when (IsProxied(url))
            {
                // The proxy resolves the host.
                return;
            }
            catch (SocketException ex)
            {
                // Fail closed: without a proxy, a referral is only followed if its address could be checked.
                throw new RDAPException(RDAPErrorKind.Network, ex.Message, ex) { RequestUrl = url.AbsoluteUri };
            }
        }

        if (addresses.Any(IsLocalOrPrivateAddress))
            throw new RDAPException(RDAPErrorKind.PrivateAddress, url.AbsoluteUri) { RequestUrl = url.AbsoluteUri };
    }

    /// <summary>
    ///     Whether a request to the URL goes through the system proxy (the proxy of the referral client).
    /// </summary>
    private static bool IsProxied(Uri url)
    {
        var proxy = HttpClient.DefaultProxy;

        return !proxy.IsBypassed(url) && proxy.GetProxy(url) != null;
    }

    /// <summary>
    ///     Whether the connection for a request goes to the proxy instead of the host of the URL.
    /// </summary>
    /// <param name="proxy">Configured proxy.</param>
    /// <param name="url">URL of the request.</param>
    /// <param name="endPoint">Endpoint of the connection.</param>
    /// <returns>True if the endpoint is the proxy that is used for the URL.</returns>
    public static bool IsProxyEndPoint(IWebProxy proxy, Uri url, DnsEndPoint endPoint)
    {
        if (url == null || proxy.IsBypassed(url) || proxy.GetProxy(url) is not { } proxyUrl)
            return false;

        return proxyUrl.Port == endPoint.Port &&
               proxyUrl.IdnHost.Equals(endPoint.Host, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Connect callback of the referral client: resolves the host once, checks all addresses and connects to exactly
    ///     these addresses, so a second DNS answer (DNS rebinding) cannot redirect the connection to a local or private
    ///     address. TLS still validates the certificate against the host name. If a proxy is used, the connection goes to
    ///     the proxy, which resolves the target itself; in this case the check in
    ///     <see cref="ValidateReferralTargetAsync" /> applies.
    /// </summary>
    private static async ValueTask<Stream> ConnectToPublicAddressAsync(SocketsHttpConnectionContext context,
        CancellationToken cancellationToken)
    {
        var endPoint = context.DnsEndPoint;

        // A tunnel (CONNECT) to an HTTP proxy or a connection to a SOCKS proxy (the request is the one to the target).
        var isProxy = context.InitialRequestMessage.Method == HttpMethod.Connect ||
                      IsProxyEndPoint(HttpClient.DefaultProxy, context.InitialRequestMessage.RequestUri, endPoint);

        var addresses = IPAddress.TryParse(endPoint.Host, out var ipAddress)
            ? [ipAddress]
            : await Dns.GetHostAddressesAsync(endPoint.Host, cancellationToken).ConfigureAwait(false);

        if (!isProxy && (addresses.Length == 0 || addresses.Any(IsLocalOrPrivateAddress)))
            throw new RDAPException(RDAPErrorKind.PrivateAddress, endPoint.Host);

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };

        try
        {
            await socket.ConnectAsync(addresses, endPoint.Port, cancellationToken).ConfigureAwait(false);

            return new NetworkStream(socket, true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <summary>
    ///     Loopback, private (RFC 1918, RFC 4193), shared (RFC 6598), link-local, unspecified, multicast and special
    ///     purpose (IETF protocol assignments, benchmarking) addresses. IPv6 addresses that contain an IPv4 address
    ///     (NAT64, 6to4) are checked by that IPv4 address, since they are translated or tunneled to it.
    /// </summary>
    private static bool IsLocalOrPrivateAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        if (IPAddress.IsLoopback(address))
            return true;

        var bytes = address.GetAddressBytes();

        if (address.AddressFamily == AddressFamily.InterNetwork)
            return bytes[0] is 0 or 10 or >= 224 ||
                   bytes[0] == 172 && (bytes[1] & 0xF0) == 16 ||
                   bytes[0] == 192 && bytes[1] == 168 ||
                   bytes[0] == 169 && bytes[1] == 254 ||
                   bytes[0] == 100 && (bytes[1] & 0xC0) == 64 ||
                   bytes[0] == 192 && bytes[1] == 0 && bytes[2] == 0 ||
                   bytes[0] == 198 && (bytes[1] & 0xFE) == 18;

        // NAT64 (RFC 6052): the well-known prefix 64:ff9b::/96 contains the IPv4 address in the last 4 bytes. Other
        // addresses in 64:ff9b::/32, e.g. the local-use prefix 64:ff9b:1::/48 (RFC 8215), are translated by the local
        // network operator and are therefore treated as local.
        if (bytes[0] == 0x00 && bytes[1] == 0x64 && bytes[2] == 0xFF && bytes[3] == 0x9B)
            return bytes[4..12].Any(x => x != 0) || IsLocalOrPrivateAddress(new IPAddress(bytes[12..]));

        // 6to4 (RFC 3056): 2002::/16 contains the IPv4 address in bytes 2-5.
        if (bytes[0] == 0x20 && bytes[1] == 0x02)
            return IsLocalOrPrivateAddress(new IPAddress(bytes[2..6]));

        return address.Equals(IPAddress.IPv6Any) || address.IsIPv6LinkLocal || address.IsIPv6SiteLocal ||
               address.IsIPv6Multicast || (bytes[0] & 0xFE) == 0xFC;
    }

    private static bool IsRedirect(HttpStatusCode statusCode)
    {
        return statusCode is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;
    }

    /// <summary>
    ///     Parses the response of a server.
    /// </summary>
    /// <param name="query">Query.</param>
    /// <param name="url">URL that returned the response.</param>
    /// <param name="body">Response body.</param>
    /// <returns>Result of the query.</returns>
    /// <exception cref="RDAPException">If the response is not a valid RDAP response.</exception>
    public static RDAPResult CreateResult(RDAPQuery query, string url, string body)
    {
        RDAPResponse response;
        string formattedJson;

        try
        {
            using var reader = new JsonTextReader(new StringReader(body))
            {
                DateParseHandling = DateParseHandling.None,
                FloatParseHandling = FloatParseHandling.Decimal
            };

            var token = JToken.ReadFrom(reader);

            if (token is not JObject)
                throw new JsonException("The response is not a JSON object.");

            formattedJson = token.ToString(Formatting.Indented);
            response = JsonConvert.DeserializeObject<RDAPResponse>(body, SerializerSettings) ??
                       throw new JsonException("The response could not be parsed.");
        }
        catch (JsonException ex)
        {
            throw new RDAPException(RDAPErrorKind.InvalidResponse, ex.Message, ex) { RequestUrl = url };
        }

        // Some servers send an error object with HTTP 200.
        if (response.ErrorCode is >= 400)
            throw CreateErrorException(response.ErrorCode.Value, response.Title, response, null, true, url);

        // Every member is optional, but an object without any of these contains no registration data (e.g. "{}").
        if (response.ObjectClassName == null && response.Handle == null && response.LdhName == null &&
            response.UnicodeName == null && response.Name == null && response.StartAddress == null &&
            response.StartAutnum == null && response.Entities == null)
            throw new RDAPException(RDAPErrorKind.InvalidResponse, "The response does not contain an RDAP object.")
                { RequestUrl = url };

        return new RDAPResult
        {
            Query = query,
            RequestUrl = url,
            RawJson = body,
            FormattedJson = formattedJson,
            Response = response
        };
    }

    private static RDAPException CreateHttpException(HttpResponseMessage response, string body, string url)
    {
        // Use the RDAP error response (RFC 9083 6), if the server sent one.
        RDAPResponse error = null;

        try
        {
            if (!string.IsNullOrWhiteSpace(body) && body.TrimStart().StartsWith('{'))
                error = JsonConvert.DeserializeObject<RDAPResponse>(body, SerializerSettings);
        }
        catch (JsonException)
        {
            // Not an RDAP error response (e.g. an HTML error page).
        }

        return CreateErrorException((int)response.StatusCode, response.ReasonPhrase, error,
            GetRetryAfter(response.Headers.RetryAfter),
            error?.ErrorCode != null || IsRDAPMediaType(response.Content.Headers.ContentType?.MediaType), url);
    }

    private static RDAPException CreateErrorException(int statusCode, string reason, RDAPResponse error,
        TimeSpan? retryAfter, bool isRDAPAnswer, string url)
    {
        var kind = (HttpStatusCode)statusCode switch
        {
            HttpStatusCode.NotFound => RDAPErrorKind.NotFound,
            HttpStatusCode.BadRequest => RDAPErrorKind.BadRequest,
            HttpStatusCode.TooManyRequests => RDAPErrorKind.RateLimited,
            HttpStatusCode.NotImplemented => RDAPErrorKind.NotImplemented,
            _ => RDAPErrorKind.HttpError
        };

        var description = error?.Description?.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();

        return new RDAPException(kind, $"{statusCode} {reason}")
        {
            StatusCode = statusCode,
            IsRDAPAnswer = isRDAPAnswer,
            ErrorTitle = error?.Title,
            ErrorDescription = description is { Count: > 0 } ? string.Join(" ", description) : null,
            RetryAfter = retryAfter,
            RequestUrl = url
        };
    }

    private static TimeSpan? GetRetryAfter(RetryConditionHeaderValue retryAfter)
    {
        if (retryAfter?.Delta != null)
            return retryAfter.Delta;

        if (retryAfter?.Date != null && retryAfter.Date > DateTimeOffset.Now)
            return retryAfter.Date - DateTimeOffset.Now;

        return null;
    }

    private static bool HasRel(RDAPLink link, string rel)
    {
        // "rel" can contain multiple space-separated relation types.
        return link.Rel?.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Any(x => x.Equals(rel, StringComparison.OrdinalIgnoreCase)) == true;
    }

    private static bool IsRDAPMediaType(string type)
    {
        return type != null && type.Split(';')[0].Trim().Equals(RDAPMediaType, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsHttpUrl(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
    }

    private static bool IsDomainUrl(string url)
    {
        return url.Contains("/domain/", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsOtherObjectUrl(string url)
    {
        return !IsDomainUrl(url) && new[] { "/ip/", "/autnum/", "/entity/", "/nameserver/" }
            .Any(x => url.Contains(x, StringComparison.OrdinalIgnoreCase));
    }

    private static bool UrlEquals(string a, string b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
            return false;

        return string.Equals(a.TrimEnd('/'), b.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
    }

    #endregion
}
