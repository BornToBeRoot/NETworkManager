using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class WhoisTests
{
    [Theory]
    [InlineData("borntoberoot.net", "borntoberoot.net")]
    [InlineData("www.borntoberoot.net", "borntoberoot.net")]
    [InlineData("a.b.borntoberoot.net", "borntoberoot.net")]
    [InlineData("www.bbc.co.uk", "bbc.co.uk")]
    [InlineData(" WWW.BornToBeRoot.net. ", "borntoberoot.net")]
    // A public suffix itself is queried as it is.
    [InlineData("co.uk", "co.uk")]
    // .name domains are also registered at the third level, reverse zones at any level.
    [InlineData("john.smith.name", "john.smith.name")]
    [InlineData("mail.john.smith.name", "john.smith.name")]
    [InlineData("www.example.name", "www.example.name")]
    [InlineData("example.name", "example.name")]
    [InlineData("2.0.192.in-addr.arpa", "2.0.192.in-addr.arpa")]
    // An IP address is not a domain.
    [InlineData("10.0.0.1", "10.0.0.1")]
    [InlineData("2001:db8::1", "2001:db8::1")]
    // Short numeric forms are not treated as IP addresses (IPAddress.TryParse accepts them).
    [InlineData("1.2", "1.2")]
    [InlineData("www.1.2", "1.2")]
    // Internationalized domains are queried in their ASCII form.
    [InlineData("www.München.de", "xn--mnchen-3ya.de")]
    [InlineData("www.пример.рф", "xn--e1afmkfd.xn--p1ai")]
    [InlineData("www。example。com。", "example.com")]
    public void GetQueryDomain(string domain, string expected)
    {
        Assert.Equal(expected, Whois.GetQueryDomain(domain));
    }

    [Theory]
    [InlineData("mail.example.name", "No match for domain \"MAIL.EXAMPLE.NAME\".\r\n", "example.name")]
    [InlineData("john.smith.name", "Domain Name: JOHN.SMITH.NAME\r\nRegistrar: x\r\n", null)]
    [InlineData("john.smith.name", "x\r\n   Domain Name: john.smith.name\r\n", null)]
    [InlineData("example.name", "No match", null)]
    [InlineData("example.net", "No match", null)]
    [InlineData("a.example.net", "No match", null)]
    public void GetFallbackDomain(string domain, string response, string expected)
    {
        Assert.Equal(expected, Whois.GetFallbackDomain(domain, response));
    }

    [Theory]
    [InlineData("example.com", true)]
    [InlineData("example.com.", true)]
    [InlineData("münchen.de", true)]
    [InlineData("пример.рф", true)]
    [InlineData("example.xn--p1ai", true)]
    [InlineData("", false)]
    [InlineData("example", false)]
    [InlineData("10.0.0.1", false)]
    [InlineData("exa mple.com", false)]
    [InlineData("-example.com", false)]
    [InlineData("example..com", false)]
    public void IsValidDomain(string input, bool isValid)
    {
        Assert.Equal(isValid, Whois.IsValidDomain(input));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("tr-TR")] // The upper case of "i" is "İ"
    public void CultureIsIgnored(string culture)
    {
        var currentCulture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);

            Assert.Equal("whois.nic.io", Whois.GetWhoisServer("example.io"));
            Assert.Null(Whois.GetFallbackDomain("john.smith.name", "Domain Name: JOHN.SMITH.NAME\r\n"));
        }
        finally
        {
            CultureInfo.CurrentCulture = currentCulture;
        }
    }

    [Theory]
    [InlineData("example.com", "whois.verisign-grs.com")]
    [InlineData("example.COM.", "whois.verisign-grs.com")]
    [InlineData("xn--e1afmkfd.xn--p1ai", "whois.tcinet.ru")]
    public void GetWhoisServer(string domain, string expected)
    {
        Assert.Equal(expected, Whois.GetWhoisServer(domain));
    }

    [Theory]
    [InlineData("example.app")] // In the list, but without a server
    [InlineData("10.0.0.1")]
    public void GetWhoisServer_NotFound(string domain)
    {
        Assert.True(string.IsNullOrEmpty(Whois.GetWhoisServer(domain)));
    }

    [Theory]
    [InlineData("xn--mnchen-3ya.de", "whois.denic.de", "-T dn,ace xn--mnchen-3ya.de")]
    [InlineData("example.jp", "whois.jprs.jp", "example.jp/e")]
    [InlineData("example.com", "whois.verisign-grs.com", "example.com")]
    public void GetQueryText(string domain, string whoisServer, string expected)
    {
        Assert.Equal(expected, Whois.GetQueryText(domain, whoisServer));
    }

    [Fact]
    public void DecodeResponse()
    {
        Assert.Equal("São Paulo", Whois.DecodeResponse(Encoding.UTF8.GetBytes("São Paulo")));
        Assert.Equal("São Paulo", Whois.DecodeResponse(Encoding.Latin1.GetBytes("São Paulo")));
        Assert.Equal($"a{Environment.NewLine}b{Environment.NewLine}c", Whois.DecodeResponse("a\nb\r\nc"u8.ToArray()));
        Assert.Equal(string.Empty, Whois.DecodeResponse([]));
    }

    [Theory]
    [InlineData("smith.name", "Domain Name: SMITH.NAME\r\nRegistrar: x\r\n", true)]
    [InlineData("smith.name", "x\r\n   domain:   smith.name\r\n", true)]
    [InlineData("smith.name", "Domain Name: JOHN.SMITH.NAME\r\n", false)]
    [InlineData("smith.name", "No match for domain \"SMITH.NAME\".\r\n", false)]
    // Second level shared by several third-level domains
    [InlineData("smith.name", "Not available for second level registration.\r\nThird level registrations may be available on this shared name.\r\n", false)]
    public void HasRecord(string domain, string response, bool expected)
    {
        Assert.Equal(expected, Whois.HasRecord(domain, response));
    }

    [Fact]
    public void DecodeResponse_BrokenCharacter()
    {
        byte[] response = [.. "Müller, Köln "u8, 0xC3, .. "\r\nEnd"u8];

        Assert.Equal($"Müller, Köln \uFFFD{Environment.NewLine}End", Whois.DecodeResponse(response));
    }

    [Fact]
    public void DecodeResponse_CutCharacter()
    {
        var response = Encoding.UTF8.GetBytes("São Paulo ã")[..^1];

        Assert.Equal("São Paulo ", Whois.DecodeResponse(response, false));
    }

    [Fact]
    public async Task QueryAsync_ReturnsResponse()
    {
        var query = string.Empty;

        var response = await QueryTestServer(async (socket, text) =>
        {
            query = text;
            await socket.SendAsync("Domain Name: EXAMPLE.COM"u8.ToArray());
        });

        Assert.Equal(("Domain Name: EXAMPLE.COM", true), response);
        Assert.Equal("example.com\r\n", query);
    }

    [Fact]
    public async Task QueryAsync_ConnectionStaysOpen()
    {
        var response = await QueryTestServer(async (socket, _) =>
        {
            await socket.SendAsync("Domain Name: EXAMPLE.COM"u8.ToArray());
            await Task.Delay(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }, 1);

        Assert.Equal(("Domain Name: EXAMPLE.COM", false), response);
    }

    [Fact]
    public async Task QueryAsync_TooLargeResponseIsCut()
    {
        var response = await QueryTestServer(async (socket, _) =>
        {
            var data = new byte[1024 * 1024];
            Array.Fill(data, (byte)'a');

            try
            {
                while (true)
                    await socket.SendAsync(data);
            }
            catch (SocketException)
            {
                // Closed by the client
            }
        }, 30);

        Assert.False(response.IsComplete);
        Assert.InRange(response.Text.Length, 1024 * 1024, 2 * 1024 * 1024);
    }

    [Fact]
    public async Task QueryAsync_ServerDoesNotRespond()
    {
        // Connections are accepted by the system, but never answered.
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();

        var port = ((IPEndPoint)server.LocalEndpoint).Port;

        await Assert.ThrowsAsync<TimeoutException>(() => Whois.QueryAsync("example.com", "127.0.0.1",
            TimeSpan.FromMilliseconds(200), CancellationToken.None, port));

        using var cancellationTokenSource = new CancellationTokenSource(200);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Whois.QueryAsync("example.com", "127.0.0.1",
            TimeSpan.FromSeconds(30), cancellationTokenSource.Token, port));
    }

    [Fact]
    public async Task ConnectAsync_UsesNextAddress()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();

        // Nothing listens on the IPv6 address.
        using var client = await Whois.ConnectAsync([IPAddress.IPv6Loopback, IPAddress.Loopback],
            ((IPEndPoint)server.LocalEndpoint).Port, TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

        Assert.True(client.Connected);
    }

    /// <summary>
    ///     Queries "example.com" at a local server, which handles the connection with <paramref name="respond" />
    ///     (socket and received query) and closes it afterwards.
    /// </summary>
    private static async Task<(string Text, bool IsComplete)> QueryTestServer(Func<Socket, string, Task> respond,
        int timeout = 10)
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();

        _ = Task.Run(async () =>
        {
            using var socket = await server.AcceptSocketAsync();

            var buffer = new byte[100];
            var length = await socket.ReceiveAsync(buffer);

            await respond(socket, Encoding.ASCII.GetString(buffer, 0, length));
        }, TestContext.Current.CancellationToken);

        return await Whois.QueryAsync("example.com", "127.0.0.1", TimeSpan.FromSeconds(timeout),
            CancellationToken.None, ((IPEndPoint)server.LocalEndpoint).Port);
    }
}
