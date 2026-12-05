using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class HTTPHostMonitorProbeTests
{
    private static readonly HttpCheckOptions Default = new() { StatusCodes = "200-399" };

    /// <summary>
    ///     Minimal HTTP server on a loopback TcpListener (no HttpListener: needs a URL ACL on Windows without admin). Every
    ///     connection gets one response from the handler (request line, e.g. "GET /ok HTTP/1.1") and is closed. A null
    ///     response leaves the connection open without an answer (timeout).
    /// </summary>
    private sealed class TestServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _cts = new();
        private readonly X509Certificate2 _certificate;

        public TestServer(Func<string, string> handler, X509Certificate2 certificate = null)
        {
            _certificate = certificate;
            _listener.Start();

            _ = Task.Run(async () =>
            {
                while (!_cts.IsCancellationRequested)
                {
                    TcpClient client;

                    try
                    {
                        client = await _listener.AcceptTcpClientAsync(_cts.Token);
                    }
                    catch (Exception)
                    {
                        return;
                    }

                    _ = Task.Run(() => HandleAsync(client, handler));
                }
            });
        }

        public ConcurrentQueue<string> RequestLines { get; } = new();

        public string Url(string path = "/")
        {
            return $"{(_certificate == null ? "http" : "https")}://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}{path}";
        }

        private async Task HandleAsync(TcpClient client, Func<string, string> handler)
        {
            using (client)
            {
                try
                {
                    Stream stream = client.GetStream();

                    if (_certificate != null)
                    {
                        var sslStream = new SslStream(stream);
                        await sslStream.AuthenticateAsServerAsync(_certificate);
                        stream = sslStream;
                    }

                    // Read the request headers
                    var request = new StringBuilder();
                    var buffer = new byte[4096];

                    while (!request.ToString().Contains("\r\n\r\n"))
                    {
                        var read = await stream.ReadAsync(buffer, _cts.Token);

                        if (read == 0)
                            return;

                        request.Append(Encoding.ASCII.GetString(buffer, 0, read));
                    }

                    var requestLine = request.ToString().Split("\r\n")[0];
                    RequestLines.Enqueue(requestLine);

                    var response = handler(requestLine);

                    if (response == null)
                    {
                        await Task.Delay(Timeout.Infinite, _cts.Token);
                        return;
                    }

                    await stream.WriteAsync(Encoding.UTF8.GetBytes(response), _cts.Token);
                    await stream.FlushAsync(_cts.Token);
                }
                catch (Exception)
                {
                    // Client gone, TLS handshake rejected by the client, server stopped
                }
            }
        }

        public void Dispose()
        {
            _cts.Cancel();
            _listener.Stop();
            _certificate?.Dispose();
        }
    }

    private static string Response(string status, string body = "", string headers = "")
    {
        return $"HTTP/1.1 {status}\r\nContent-Type: text/html; charset=utf-8\r\n{headers}" +
               $"Content-Length: {Encoding.UTF8.GetByteCount(body)}\r\nConnection: close\r\n\r\n{body}";
    }

    private static async Task<PingInfo> ProbeAsync(string url, HttpCheckOptions options, int timeout = 5000)
    {
        using var probe = new HTTPHostMonitorProbe(new Uri(url), timeout, options);

        return await probe.ProbeAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Status200_IsSuccess()
    {
        using var server = new TestServer(_ => Response("200 OK", "Hello"));

        var info = await ProbeAsync(server.Url("/health"), Default);

        Assert.Equal(IPStatus.Success, info.Status);
        Assert.Equal(HostMonitorMethod.HTTP, info.Method);
        Assert.Equal(200, info.HttpStatusCode);
        Assert.Equal("OK", info.HttpReasonPhrase);
        Assert.Equal(new Uri(server.Url("/health")).AbsoluteUri, info.Url);
        Assert.False(info.ContentCheckFailed);
        Assert.True(info.Time >= 0);

        // The address that was connected to
        Assert.Equal(IPAddress.Loopback, info.IPAddress);
        Assert.StartsWith("GET /health ", Assert.Single(server.RequestLines));
    }

    [Fact]
    public async Task UrlWithPortAndPath_IsRequested()
    {
        // e.g. https://example.com:8006/test - the port is part of the URL
        using var server = new TestServer(_ => Response("200 OK"));

        var info = await ProbeAsync(server.Url("/test?x=1"), Default);

        Assert.Equal(IPStatus.Success, info.Status);
        Assert.StartsWith("GET /test?x=1 ", Assert.Single(server.RequestLines));
    }

    [Fact]
    public async Task Status503_IsDownWithStatusCode()
    {
        using var server = new TestServer(_ => Response("503 Service Unavailable"));

        var info = await ProbeAsync(server.Url(), Default);

        Assert.Equal(IPStatus.Unknown, info.Status);
        Assert.Equal(503, info.HttpStatusCode);
        Assert.Equal("Service Unavailable", info.HttpReasonPhrase);
    }

    [Fact]
    public async Task Status401_InSuccessList_IsSuccess()
    {
        using var server = new TestServer(_ => Response("401 Unauthorized"));

        var info = await ProbeAsync(server.Url(), Default with { StatusCodes = "200-399; 401" });

        Assert.Equal(IPStatus.Success, info.Status);
        Assert.Equal(401, info.HttpStatusCode);
    }

    [Fact]
    public async Task Redirect_FollowRedirects_ChecksTheFinalResponse()
    {
        using var server = new TestServer(x => x.StartsWith("GET /old ")
            ? Response("301 Moved Permanently", headers: "Location: /new\r\n")
            : Response("200 OK"));

        var info = await ProbeAsync(server.Url("/old"), Default with { StatusCodes = "200-299" });

        Assert.Equal(IPStatus.Success, info.Status);
        Assert.Equal(200, info.HttpStatusCode);
        Assert.Equal(2, server.RequestLines.Count);
    }

    [Fact]
    public async Task Redirect_Loop_IsDownAlsoIf3xxAreSuccess()
    {
        // More than 10 redirects: the client returns the last redirect, which is no page (default 200-399)
        using var server = new TestServer(_ => Response("302 Found", headers: "Location: /loop\r\n"));

        var info = await ProbeAsync(server.Url("/loop"), Default);

        Assert.Equal(IPStatus.Unknown, info.Status);
        Assert.Equal(302, info.HttpStatusCode);
    }

    [Fact]
    public async Task Redirect_NotFollowed_ChecksTheRedirect()
    {
        using var server = new TestServer(_ => Response("301 Moved Permanently", headers: "Location: /maintenance\r\n"));

        var info = await ProbeAsync(server.Url("/old"),
            Default with { StatusCodes = "200-299", FollowRedirects = false });

        Assert.Equal(IPStatus.Unknown, info.Status);
        Assert.Equal(301, info.HttpStatusCode);
        Assert.Single(server.RequestLines);
    }

    [Fact]
    public async Task Head_SendsHeadRequest()
    {
        using var server = new TestServer(_ => Response("200 OK"));

        var info = await ProbeAsync(server.Url(), Default with { Method = HttpCheckMethod.HEAD });

        Assert.Equal(IPStatus.Success, info.Status);
        Assert.StartsWith("HEAD / ", Assert.Single(server.RequestLines));
    }

    [Fact]
    public async Task Head_RejectedByTheServer_IsDown()
    {
        using var server = new TestServer(x => x.StartsWith("HEAD") ? Response("405 Method Not Allowed") : Response("200 OK"));

        var info = await ProbeAsync(server.Url(), Default with { Method = HttpCheckMethod.HEAD });

        Assert.Equal(IPStatus.Unknown, info.Status);
        Assert.Equal(405, info.HttpStatusCode);
    }

    [Theory]
    [InlineData("hello WORLD", HttpContentMode.Contains, IPStatus.Success)]
    [InlineData("Missing", HttpContentMode.Contains, IPStatus.Unknown)]
    [InlineData("maintenance", HttpContentMode.NotContains, IPStatus.Unknown)]
    [InlineData("Missing", HttpContentMode.NotContains, IPStatus.Success)]
    public async Task ContentCheck_Body(string content, HttpContentMode mode, IPStatus expected)
    {
        using var server = new TestServer(_ => Response("200 OK", "<html>Hello World - Maintenance</html>"));

        var info = await ProbeAsync(server.Url(), Default with { Content = content, ContentMode = mode });

        Assert.Equal(expected, info.Status);
        Assert.Equal(200, info.HttpStatusCode);
        Assert.Equal(expected != IPStatus.Success, info.ContentCheckFailed);
    }

    [Theory]
    [InlineData(HttpCheckMethod.GET)]
    [InlineData(HttpCheckMethod.HEAD)]
    public async Task ContentCheck_Headers(HttpCheckMethod method)
    {
        using var server = new TestServer(_ => Response("200 OK", "Hello", "X-Maintenance: 1\r\n"));

        var notContains = await ProbeAsync(server.Url(), Default with
        {
            Method = method, Content = "x-maintenance: 1", ContentMode = HttpContentMode.NotContains,
            ContentTarget = HttpContentTarget.Headers
        });

        var contains = await ProbeAsync(server.Url(), Default with
        {
            Method = method, Content = "text/html", ContentTarget = HttpContentTarget.Headers
        });

        Assert.Equal(IPStatus.Unknown, notContains.Status);
        Assert.True(notContains.ContentCheckFailed);

        // Content headers (Content-Type) are searched too
        Assert.Equal(IPStatus.Success, contains.Status);
    }

    [Fact]
    public async Task ContentCheck_StatusCodeNotInList_IsNotAContentFailure()
    {
        using var server = new TestServer(_ => Response("503 Service Unavailable", "Hello"));

        var info = await ProbeAsync(server.Url(), Default with { Content = "Hello" });

        Assert.Equal(IPStatus.Unknown, info.Status);
        Assert.False(info.ContentCheckFailed);
    }

    [Fact]
    public async Task ContentCheck_OnlyTheFirstMegabyteIsSearched()
    {
        var body = new string('a', HTTPHostMonitorProbe.MaxContentLength) + "Marker";
        using var server = new TestServer(_ => Response("200 OK", body));

        var info = await ProbeAsync(server.Url(), Default with { Content = "Marker" });

        Assert.Equal(IPStatus.Unknown, info.Status);
        Assert.True(info.ContentCheckFailed);
    }

    [Fact]
    public async Task NoResponse_IsTimedOut()
    {
        using var server = new TestServer(_ => null);

        var info = await ProbeAsync(server.Url(), Default, 300);

        Assert.Equal(IPStatus.TimedOut, info.Status);
        Assert.Null(info.HttpStatusCode);
        Assert.Equal(HostMonitorMethod.HTTP, info.Method);
    }

    [Fact]
    public async Task ConnectionRefused_Throws()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        await Assert.ThrowsAsync<HttpRequestException>(() => ProbeAsync($"http://127.0.0.1:{port}/", Default));
    }

    [Fact]
    public async Task Canceled_ThrowsOperationCanceledException()
    {
        using var server = new TestServer(_ => null);
        using var probe = new HTTPHostMonitorProbe(new Uri(server.Url()), 5000, Default);

        using var cts = new CancellationTokenSource(200);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => probe.ProbeAsync(cts.Token));
    }

    [Fact]
    public async Task SelfSignedCertificate_IsAnErrorUnlessIgnored()
    {
        using var server = new TestServer(_ => Response("200 OK"), CreateSelfSignedCertificate());

        await Assert.ThrowsAsync<HttpRequestException>(() => ProbeAsync(server.Url(), Default));

        var info = await ProbeAsync(server.Url(), Default with { IgnoreCertificateErrors = true });

        Assert.Equal(IPStatus.Success, info.Status);
        Assert.Equal(200, info.HttpStatusCode);
    }

    [Fact]
    public void Constructor_InvalidOptionsOrUrl_Throws()
    {
        var url = new Uri("https://example.com");

        Assert.Throws<ArgumentException>(() => new HTTPHostMonitorProbe(url, 1000, Default with { StatusCodes = "abc" }));
        Assert.Throws<ArgumentException>(() => new HTTPHostMonitorProbe(url, 1000,
            Default with { Method = HttpCheckMethod.HEAD, Content = "OK", ContentTarget = HttpContentTarget.Body }));
        Assert.Throws<ArgumentException>(() => new HTTPHostMonitorProbe(new Uri("ftp://example.com"), 1000, Default));
    }

    [Fact]
    public void Name_IsTheScheme()
    {
        using var https = new HTTPHostMonitorProbe(new Uri("https://example.com"), 1000, Default);
        using var http = new HTTPHostMonitorProbe(new Uri("http://example.com"), 1000, Default);

        Assert.Equal("HTTPS", https.Name);
        Assert.Equal("HTTP", http.Name);
    }

    private static X509Certificate2 CreateSelfSignedCertificate()
    {
        using var key = RSA.Create(2048);

        var request = new CertificateRequest("CN=127.0.0.1", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var san = new SubjectAlternativeNameBuilder();
        san.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(san.Build());

        using var certificate = request.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1));

        // An ephemeral key can't be used by SChannel (Windows): export and load it again
        return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), null);
    }
}
