using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Models.RDAP;
using Xunit;

namespace NETworkManager.Tests.RDAP;

public sealed class RDAPBootstrapServiceTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("rdap").FullName;

    public void Dispose() => Directory.Delete(_directory, true);

    private sealed class Handler : HttpMessageHandler
    {
        public Func<string, CancellationToken, Task<HttpResponseMessage>> Respond { get; set; } =
            (file, _) => Task.FromResult(File(file));

        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var file = Path.GetFileName(request.RequestUri!.AbsolutePath);
            Requests.Add(file);

            return Respond(file, cancellationToken);
        }
    }

    private static HttpResponseMessage File(string file)
    {
        var services = file switch
        {
            "dns.json" => """[["com"], ["https://dns.example/"]], [["old"], ["http://old.example/rdap"]]""",
            "ipv4.json" => """[["192.0.0.0/8"], ["https://ipv4.example/"]]""",
            "ipv6.json" => """[["2001:db8::/32"], ["https://ipv6.example/"]]""",
            "asn.json" => """[["100-200", "300"], ["http://asn.example/", "https://asn.example/"]]""",
            _ => """[["x@example.com"], ["TEST"], ["https://tag.example/"]]"""
        };

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($$"""{ "services": [{{services}}] }""") };
    }

    private static RDAPQuery Parse(string input)
    {
        RDAPQueryParser.TryParse(RDAPQueryType.Auto, input, out var query);

        return query;
    }

    private async Task<RDAPBootstrapCacheInfo> GetInfo(RDAPBootstrapService service, RDAPBootstrapFileType type) =>
        (await service.GetCacheInfosAsync(_directory)).Single(x => x.Type == type);

    [Theory]
    [InlineData("example.com", "https://dns.example/")]
    [InlineData("example.old", "https://old.example/rdap/", "http://old.example/rdap/")]
    [InlineData("192.0.2.1", "https://ipv4.example/")]
    [InlineData("10.0.0.1", RDAPBootstrapService.NumberFallbackUrl)]
    [InlineData("2.0.192.in-addr.arpa", "https://ipv4.example/")]
    [InlineData("8.b.d.0.1.0.0.2.ip6.arpa", "https://ipv6.example/")]
    [InlineData("AS150", "https://asn.example/")]
    [InlineData("AS300", "https://asn.example/")]
    [InlineData("ORG-1-TEST", "https://tag.example/")]
    [InlineData("com", RDAPBootstrapService.IANARootZoneUrl)]
    public async Task GetBaseUrls_FindsTheServer(string input, params string[] expected)
    {
        var service = new RDAPBootstrapService(new Handler());
        await service.EnsureUpToDateAsync(_directory, TestContext.Current.CancellationToken);

        Assert.Equal(expected, service.GetBaseUrls(Parse(input)));
    }

    [Fact]
    public async Task EnsureUpToDate_DownloadsTheFilesOnce()
    {
        var handler = new Handler();
        var service = new RDAPBootstrapService(handler);

        await service.EnsureUpToDateAsync(_directory, TestContext.Current.CancellationToken);
        await service.EnsureUpToDateAsync(_directory, TestContext.Current.CancellationToken);
        await new RDAPBootstrapService(handler).EnsureUpToDateAsync(_directory, TestContext.Current.CancellationToken);

        Assert.Equal(5, handler.Requests.Count);
    }

    [Fact]
    public async Task EnsureUpToDate_UsesTheFilesDownloadedBeforeACancel()
    {
        using var source = new CancellationTokenSource();
        var handler = new Handler();
        var service = new RDAPBootstrapService(handler);

        handler.Respond = async (file, _) =>
        {
            // Canceled after the headers of the third file were received.
            if (file == "ipv6.json")
                await source.CancelAsync();

            return File(file);
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.EnsureUpToDateAsync(_directory, source.Token));

        Assert.Equal(["https://dns.example/"], service.GetBaseUrls(Parse("example.com")));
        Assert.Null((await GetInfo(service, RDAPBootstrapFileType.IPv6)).Expires);

        // The files that are missing are downloaded with the next query.
        handler.Requests.Clear();
        await service.EnsureUpToDateAsync(_directory, TestContext.Current.CancellationToken);

        Assert.Equal(["ipv6.json", "asn.json", "object-tags.json"], handler.Requests);
    }

    [Fact]
    public async Task EnsureUpToDate_RetriesADamagedFileSoon()
    {
        var handler = new Handler();
        await new RDAPBootstrapService(handler).EnsureUpToDateAsync(_directory, TestContext.Current.CancellationToken);

        await System.IO.File.WriteAllTextAsync(Path.Combine(_directory, "dns.json"), "damaged", TestContext.Current.CancellationToken);
        handler.Respond = (_, _) => throw new HttpRequestException("x");

        var service = new RDAPBootstrapService(handler);
        await service.EnsureUpToDateAsync(_directory, TestContext.Current.CancellationToken);

        Assert.True((await GetInfo(service, RDAPBootstrapFileType.DNS)).Expires < DateTime.Now.AddMinutes(2));
        Assert.True((await GetInfo(service, RDAPBootstrapFileType.IPv4)).Expires > DateTime.Now.AddDays(6));
        Assert.Equal(RDAPErrorKind.BootstrapUnavailable,
            Assert.Throws<RDAPException>(() => service.GetBaseUrls(Parse("example.com"))).Kind);
    }

    [Fact]
    public async Task UpdateNow_RetriesADeletedFileSoon()
    {
        var handler = new Handler();
        var service = new RDAPBootstrapService(handler);
        await service.EnsureUpToDateAsync(_directory, TestContext.Current.CancellationToken);

        foreach (var file in Directory.GetFiles(_directory))
            System.IO.File.Delete(file);

        handler.Respond = (file, _) => Task.FromResult(file == "dns.json"
            ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            : File(file));

        await Assert.ThrowsAsync<RDAPException>(() => service.UpdateNowAsync(_directory, TestContext.Current.CancellationToken));

        Assert.True((await GetInfo(service, RDAPBootstrapFileType.DNS)).Expires < DateTime.Now.AddMinutes(2));
    }

    [Fact]
    public async Task UpdateNow_DoesNotCountAsAutomaticAttempt()
    {
        var handler = new Handler();
        var service = new RDAPBootstrapService(handler);
        await service.EnsureUpToDateAsync(_directory, TestContext.Current.CancellationToken);

        handler.Respond = (_, _) => throw new HttpRequestException("x");

        for (var i = 0; i < 4; i++)
        {
            var ex = await Assert.ThrowsAsync<RDAPException>(() => service.UpdateNowAsync(_directory, TestContext.Current.CancellationToken));

            Assert.Equal("dns.json, ipv4.json, ipv6.json, asn.json, object-tags.json", ex.Message);
        }

        var info = await GetInfo(service, RDAPBootstrapFileType.DNS);

        Assert.Equal(0, info.FailedAttempts);
        Assert.True(info.Expires < DateTime.Now.AddHours(2));
        Assert.Equal(["https://dns.example/"], service.GetBaseUrls(Parse("example.com")));
    }
}
