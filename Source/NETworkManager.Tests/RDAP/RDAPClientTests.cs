using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Models.RDAP;
using Xunit;

namespace NETworkManager.Tests.RDAP;

public class RDAPClientTests
{
    // Public addresses, so the check of the referral target doesn't need DNS.
    private const string Registry = "https://192.0.2.1/";
    private const string Registrar = "https://192.0.2.2/";
    private const string Domain = """{ "objectClassName": "domain", "ldhName": "example.com" }""";

    private const string DomainWithReferral = """
        { "objectClassName": "domain", "ldhName": "example.com",
          "links": [{ "rel": "related", "type": "application/rdap+json", "href": "https://192.0.2.2/domain/example.com" }] }
        """;

    private sealed class Handler(Func<string, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!.AbsoluteUri);

            return send(request.RequestUri.AbsoluteUri, cancellationToken);
        }
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/rdap+json") };

    private static HttpResponseMessage Redirect(string url) =>
        new(HttpStatusCode.Redirect) { Headers = { Location = new Uri(url, UriKind.RelativeOrAbsolute) } };

    private static async Task<(RDAPResult Result, Handler Handler)> Query(
        Func<string, CancellationToken, Task<HttpResponseMessage>> send, string[] baseUrls = null,
        CancellationToken cancellationToken = default, double timeout = 10)
    {
        var handler = new Handler(send);

        RDAPQueryParser.TryParse(RDAPQueryType.Domain, "example.com", out var query);

        return (await new RDAPClient(handler, handler).QueryServersAsync(query, [.. baseUrls ?? [Registry]],
            TimeSpan.FromSeconds(timeout), true, cancellationToken), handler);
    }

    private static Task<(RDAPResult Result, Handler Handler)> Query(Func<string, HttpResponseMessage> send,
        string[] baseUrls = null) => Query((url, _) => Task.FromResult(send(url)), baseUrls);

    private static RDAPResponse Parse(string json) => RDAPClient.CreateResult(null, "https://rdap.example/x", json).Response;

    [Theory]
    [InlineData("""{ "country": ["US"], "handle": "H" }""", "US")]
    [InlineData("""{ "country": ["US", null, "CA"], "handle": "H" }""", "US, CA")]
    [InlineData("""{ "country": { "a": 1 }, "handle": "H" }""", null)]
    [InlineData("""{ "country": 1, "handle": "H" }""", "1")]
    [InlineData("""{ "country": [], "handle": "H" }""", null)]
    public void CreateResult_AcceptsOtherTypesForText(string json, string expected)
    {
        var response = Parse(json);

        Assert.Equal(expected, response.Country);
        Assert.Equal("H", response.Handle);
    }

    [Theory]
    [InlineData("\"startAutnum\": [1]")]
    [InlineData("\"startAutnum\": { \"a\": 1 }")]
    [InlineData("\"startAutnum\": \"x\"")]
    [InlineData("\"events\": \"x\"")]
    [InlineData("\"events\": { \"eventAction\": \"x\" }")]
    [InlineData("\"events\": [\"x\", [1]]")]
    [InlineData("\"secureDNS\": [1]")]
    [InlineData("\"secureDNS\": { \"delegationSigned\": [true], \"dsData\": [{ \"keyTag\": [1] }] }")]
    [InlineData("\"entities\": [{ \"publicIds\": { \"type\": \"x\" } }]")]
    public void CreateResult_KeepsTheOtherMembers(string member)
    {
        var response = Parse($$"""{ "handle": "H", {{member}}, "ldhName": "example.com" }""");

        Assert.Equal("H", response.Handle);
        Assert.Equal("example.com", response.LdhName);
    }

    [Theory]
    [InlineData("{}", RDAPErrorKind.InvalidResponse)]
    [InlineData("""{ "rdapConformance": ["rdap_level_0"], "notices": [] }""", RDAPErrorKind.InvalidResponse)]
    [InlineData("[]", RDAPErrorKind.InvalidResponse)]
    [InlineData("null", RDAPErrorKind.InvalidResponse)]
    [InlineData("<html>", RDAPErrorKind.InvalidResponse)]
    [InlineData("""{ "errorCode": 404, "title": "Not found" }""", RDAPErrorKind.NotFound)]
    [InlineData("""{ "errorCode": "500", "title": "Failed", "description": ["Text"] }""", RDAPErrorKind.HttpError)]
    public void CreateResult_ThrowsForErrorsAndEmptyResponses(string json, RDAPErrorKind expected)
    {
        Assert.Equal(expected, Assert.Throws<RDAPException>(() => Parse(json)).Kind);
    }

    [Fact]
    public async Task Query_ReadsUTF8WithAnUnknownCharset()
    {
        var content = new ByteArrayContent(Encoding.UTF8.GetBytes("\uFEFF{ \"handle\": \"Bücher\" }"));
        content.Headers.TryAddWithoutValidation("Content-Type", "application/rdap+json; charset=utf8");

        var (result, _) = await Query(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = content });

        Assert.Equal("Bücher", result.Response.Handle);
    }

    [Theory]
    [InlineData("iso-8859-1", true)]
    [InlineData("iso-8859-1", false)]
    public async Task Query_UsesTheCharsetIfTheResponseIsNotUTF8(string charset, bool isLatin1)
    {
        const string json = "{ \"handle\": \"Müller\" }";
        var content = new ByteArrayContent((isLatin1 ? Encoding.Latin1 : Encoding.UTF8).GetBytes(json));
        content.Headers.TryAddWithoutValidation("Content-Type", $"application/rdap+json; charset={charset}");

        var (result, _) = await Query(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = content });

        Assert.Equal("Müller", result.Response.Handle);
    }

    [Fact]
    public async Task Query_ShowsAnInvalidResponseIfItIsTooLarge()
    {
        var ex = await Assert.ThrowsAsync<RDAPException>(() => Query(_ => new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new ByteArrayContent(new byte[RDAPClient.MaxResponseSize + 1]) }));

        Assert.Equal(RDAPErrorKind.InvalidResponse, ex.Kind);
    }

    [Fact]
    public async Task Query_FollowsTheReferral()
    {
        var (result, _) = await Query(url => Json(url.StartsWith(Registry) ? DomainWithReferral : Domain));

        Assert.Equal(Registrar + "domain/example.com", result.Referral.RequestUrl);
        Assert.Null(result.ReferralError);
    }

    [Fact]
    public async Task Query_KeepsTheRegistryResultIfTheRegistrarFails()
    {
        var (result, _) = await Query(url =>
            url.StartsWith(Registry) ? Json(DomainWithReferral) : throw new InvalidOperationException("x"));

        Assert.Equal("example.com", result.Response.LdhName);
        Assert.Null(result.Referral);
        Assert.Equal(RDAPErrorKind.InvalidResponse, result.ReferralError.Kind);
    }

    [Fact]
    public async Task Query_MapsUnexpectedErrors()
    {
        var ex = await Assert.ThrowsAsync<RDAPException>(() => Query(_ => throw new NotSupportedException("x")));

        Assert.Equal(RDAPErrorKind.InvalidResponse, ex.Kind);
    }

    [Fact]
    public async Task Query_FollowsRedirectsThatOnlyChangeTheCase()
    {
        var (result, _) = await Query(url => url.EndsWith("EXAMPLE.COM") ? Json(Domain) : Redirect("/domain/EXAMPLE.COM"));

        Assert.Equal(Registry + "domain/EXAMPLE.COM", result.RequestUrl);
    }

    [Fact]
    public async Task Query_StopsAtARedirectLoop()
    {
        var ex = await Assert.ThrowsAsync<RDAPException>(() => Query(url => Redirect(url)));

        Assert.Equal(RDAPErrorKind.TooManyRedirects, ex.Kind);
    }

    [Fact]
    public async Task Query_ReportsATimeout()
    {
        var ex = await Assert.ThrowsAsync<RDAPException>(() => Query(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return null;
        }, timeout: 0.05));

        Assert.Equal(RDAPErrorKind.Timeout, ex.Kind);
    }

    [Theory]
    [InlineData("http://192.0.2.2/domain/x", RDAPErrorKind.InsecureReferral)]
    [InlineData("https://10.0.0.1/domain/x", RDAPErrorKind.PrivateAddress)]
    [InlineData("https://localhost/domain/x", RDAPErrorKind.PrivateAddress)]
    [InlineData("https://[::ffff:192.168.0.1]/domain/x", RDAPErrorKind.PrivateAddress)]
    public async Task Query_DoesNotFollowUnsafeReferrals(string url, RDAPErrorKind expected)
    {
        var (result, handler) = await Query(_ => Json(DomainWithReferral.Replace(Registrar + "domain/example.com", url)));

        Assert.Equal(expected, result.ReferralError.Kind);
        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData("socks5://127.0.0.1:1080", "127.0.0.1", 1080, true)]
    [InlineData("socks5://localhost:1080", "LOCALHOST", 1080, true)]
    [InlineData("socks5://127.0.0.1:1080", "127.0.0.1", 443, false)]
    [InlineData("socks5://127.0.0.1:1080", "rdap.example", 443, false)]
    public void IsProxyEndPoint_ComparesTheEndPointWithTheProxy(string proxy, string host, int port, bool expected)
    {
        Assert.Equal(expected, RDAPClient.IsProxyEndPoint(new WebProxy(proxy), new Uri("https://rdap.example/"),
            new DnsEndPoint(host, port)));
    }

    [Fact]
    public void IsProxyEndPoint_IsFalseIfTheProxyIsBypassed()
    {
        var proxy = new WebProxy("socks5://127.0.0.1:1080", false, ["rdap\\.example"]);

        Assert.False(RDAPClient.IsProxyEndPoint(proxy, new Uri("https://rdap.example/"), new DnsEndPoint("127.0.0.1", 1080)));
    }

    [Theory]
    [InlineData("""{ "rel": "related", "type": "application/rdap+json", "href": "http://a/domain/x" }, { "rel": "related", "type": "application/rdap+json", "href": "https://b/domain/x" }""", "https://b/domain/x")]
    [InlineData("""{ "rel": "related", "href": "https://a/domain/x" }, { "rel": "related", "type": "application/rdap+json", "href": "https://b/domain/x" }""", "https://b/domain/x")]
    [InlineData("""{ "rel": "related", "type": "application/rdap+json", "href": "http://a/domain/x" }, { "rel": "related", "href": "https://b/domain/x" }""", "https://b/domain/x")]
    [InlineData("""{ "rel": "related", "type": "application/rdap+json", "href": "https://a/ip/192.0.2.0/24" }, { "rel": "related", "type": "application/rdap+json", "href": "https://b/domain/x" }""", "https://b/domain/x")]
    [InlineData("""{ "rel": "related", "type": "application/rdap+json", "href": "https://a/entity/x" }""", null)]
    [InlineData("""{ "rel": "related", "href": "https://a/ip/192.0.2.0/24" }""", null)]
    [InlineData("""{ "rel": "related", "type": "application/rdap+json", "href": "https://RDAP.example/x/" }""", null)]
    [InlineData("""{ "rel": "related", "type": "text/html", "href": "https://a/domain/x" }""", null)]
    [InlineData("""{ "rel": "self", "type": "application/rdap+json", "href": "https://a/domain/x" }""", null)]
    [InlineData("null", null)]
    public void GetReferralUrl_SelectsTheRegistrarLink(string links, string expected)
    {
        var response = Parse($$"""{ "handle": "H", "links": [{{links}}] }""");

        Assert.Equal(expected, RDAPClient.GetReferralUrl(response, "https://rdap.example/x"));
    }

    [Fact]
    public async Task Query_FallsBackToTheListedHttpAddress()
    {
        var (result, _) = await Query(url => url.StartsWith("https:") ? Json("<html>") : Json(Domain),
            ["https://192.0.2.1/", "http://192.0.2.1/"]);

        Assert.Equal("http://192.0.2.1/domain/example.com", result.RequestUrl);
    }

    [Fact]
    public async Task Query_DoesNotTryTheNextServerAfterAnAnswer()
    {
        var requests = 0;

        var ex = await Assert.ThrowsAsync<RDAPException>(() => Query(_ =>
        {
            requests++;
            return Json("{}", HttpStatusCode.NotFound);
        }, ["https://192.0.2.1/", "https://192.0.2.3/"]));

        Assert.Equal(RDAPErrorKind.NotFound, ex.Kind);
        Assert.Equal(1, requests);
    }

    [Fact]
    public async Task Query_TriesTheNextServerAfterANetworkError()
    {
        var (result, _) = await Query(url =>
            url.StartsWith(Registry) ? throw new HttpRequestException("x") : Json(Domain), [Registry, "https://192.0.2.3/"]);

        Assert.StartsWith("https://192.0.2.3/", result.RequestUrl);
    }

    [Fact]
    public async Task Query_KeepsTheRegistryResultIfTheReferralIsCanceled()
    {
        using var source = new CancellationTokenSource();

        var (result, _) = await Query(async (url, token) =>
        {
            if (url.StartsWith(Registry))
                return Json(DomainWithReferral);

            await source.CancelAsync();
            await Task.Delay(Timeout.Infinite, token);
            return null;
        }, cancellationToken: source.Token);

        Assert.Equal("example.com", result.Response.LdhName);
        Assert.Equal(RDAPErrorKind.ReferralCanceled, result.ReferralError.Kind);
    }

    [Fact]
    public async Task Query_ThrowsIfTheRegistryQueryIsCanceled()
    {
        using var source = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Query(async (_, token) =>
        {
            await source.CancelAsync();
            await Task.Delay(Timeout.Infinite, token);
            return null;
        }, cancellationToken: source.Token));
    }

    [Theory]
    [InlineData("""{ "errorCode": 404 }""", "application/json", 404, 404)]
    [InlineData("", "application/rdap+json", 404, 404)]
    [InlineData("""{ "errorCode": 429 }""", "application/rdap+json", 429, 429)]
    [InlineData("""{ "errorCode": 404 }""", "application/rdap+json", 200, 404)]
    public async Task Query_DoesNotRepeatAnAnsweredQueryOverHttp(string body, string mediaType, int status, int expected)
    {
        var requests = new List<string>();

        var ex = await Assert.ThrowsAsync<RDAPException>(() => Query(url =>
        {
            requests.Add(url);

            return url.StartsWith("https:")
                ? new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body, Encoding.UTF8, mediaType) }
                : new HttpResponseMessage { Content = new StringContent("<html>") };
        }, ["https://192.0.2.1/", "http://192.0.2.1/"]));

        Assert.Equal(expected, ex.StatusCode);
        Assert.Equal(["https://192.0.2.1/domain/example.com"], requests);
    }

    [Fact]
    public async Task Query_FallsBackToTheListedHttpAddressIfAnotherWebServerAnswers()
    {
        var (result, _) = await Query(url => url.StartsWith("https:")
            ? new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("<html>", Encoding.UTF8, "text/html") }
            : Json(Domain), ["https://192.0.2.1/", "http://192.0.2.1/"]);

        Assert.Equal("http://192.0.2.1/domain/example.com", result.RequestUrl);
    }

    [Fact]
    public async Task Query_KeepsTheAnswerIfTheListedHttpAddressIsNotReachable()
    {
        var ex = await Assert.ThrowsAsync<RDAPException>(() => Query(url => url.StartsWith("https:")
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : throw new HttpRequestException("x"), ["https://192.0.2.1/", "http://192.0.2.1/"]));

        Assert.Equal(RDAPErrorKind.NotFound, ex.Kind);
    }

    [Theory]
    [InlineData("john.smith.name", "john.smith.name")]
    [InlineData("www.example.name", "example.name")]
    public async Task Query_TriesTheSecondLevelOfANameDomain(string input, string expected)
    {
        var handler = new Handler((url, _) => Task.FromResult(url.EndsWith("/" + expected)
            ? Json(Domain)
            : Json("{}", HttpStatusCode.NotFound)));

        RDAPQueryParser.TryParse(RDAPQueryType.Domain, input, out var query);

        var result = await new RDAPClient(handler, handler).QueryServersAsync(query, [Registry], TimeSpan.FromSeconds(10),
            false, TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Query.Value);
    }
}
