using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class UrlTrimmingTests
{
    [Theory]
    [InlineData("https://example.com/api/v1/healthz", "https://example.com/…/healthz")]
    [InlineData("https://example.com:8006/api/test", "https://example.com:8006/…/test")]
    [InlineData("https://example.com/api/v1/healthz?full=1", "https://example.com/…/healthz?full=1")]
    [InlineData("https://example.com/api/v1/", "https://example.com/…/v1/")]
    [InlineData("https://[2001:db8::1]:8443/a/b", "https://[2001:db8::1]:8443/…/b")]
    public void GetCandidates_HostAndLastSegment(string url, string expected)
    {
        Assert.Equal([url, expected], UrlTrimming.GetCandidates(url));
    }

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("https://example.com/")]
    [InlineData("https://example.com:8006/test")]
    [InlineData("https://example.com/health?x=1/2")]
    // No path: a "/" in the query or fragment is no path
    [InlineData("https://example.com?next=/a/b/c")]
    [InlineData("https://example.com#/a/b/c")]
    public void GetCandidates_NothingToShorten(string url)
    {
        Assert.Equal([url], UrlTrimming.GetCandidates(url));
    }

    [Fact]
    public void GetCandidates_Empty()
    {
        Assert.Empty(UrlTrimming.GetCandidates(null));
    }
}
