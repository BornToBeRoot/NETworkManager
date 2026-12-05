using System;
using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class HttpUrlHelperTests
{
    [Theory]
    [InlineData("https://example.com")]
    [InlineData("https://example.com:8006/test")]
    [InlineData("http://10.0.0.1:8080/health?full=1")]
    [InlineData("https://[2001:db8::1]/")]
    [InlineData(" https://example.com/ ")]
    public void TryParse_Valid(string entry)
    {
        Assert.True(HttpUrlHelper.TryParse(entry, out var url));
        Assert.NotNull(url);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("example.com")]
    [InlineData("10.0.0.1")]
    [InlineData("ftp://example.com")]
    [InlineData("ssh://server-01")]
    [InlineData("https://")]
    [InlineData("https://admin:secret@nas.local/")]
    public void TryParse_Invalid(string entry)
    {
        Assert.False(HttpUrlHelper.TryParse(entry, out _));
    }

    [Fact]
    public void TryParse_KeepsPortAndPath()
    {
        Assert.True(HttpUrlHelper.TryParse("https://example.com:8006/test", out var url));

        Assert.Equal(8006, url.Port);
        Assert.Equal("/test", url.AbsolutePath);
    }

    [Fact]
    public void SplitEntries_SemicolonsAndLines()
    {
        Assert.Equal(["https://a.example", "http://b.example/x", "https://c.example"],
            HttpUrlHelper.SplitEntries("https://a.example; http://b.example/x\r\nhttps://c.example;"));
    }

    [Fact]
    public void SplitEntries_SemicolonInThePathBelongsToTheUrl()
    {
        Assert.Equal(["https://example.com/cart;jsessionid=1", "https://b.example"],
            HttpUrlHelper.SplitEntries("https://example.com/cart;jsessionid=1;https://b.example"));
    }

    [Fact]
    public void TryParseList()
    {
        Assert.True(HttpUrlHelper.TryParseList("https://a.example;http://b.example:8080", out var urls));
        Assert.Equal(2, urls.Count);

        Assert.False(HttpUrlHelper.TryParseList("https://a.example\nserver-01", out _));
        Assert.False(HttpUrlHelper.TryParseList("", out _));
        Assert.False(HttpUrlHelper.TryParseList("10.0.0.1", out _));

        // A host after a URL with a path is not joined into the URL
        Assert.False(HttpUrlHelper.TryParseList("https://example.com/health; 10.0.0.1", out _));
        Assert.False(HttpUrlHelper.TryParseList("https://example.com/health;server-01", out _));
    }

    [Theory]
    [InlineData("https://google.com; 1.1.1.1", true)]
    [InlineData("github.com;https://github.com", true)]
    [InlineData("https://a.example", true)]
    [InlineData("10.0.0.1; server-01", false)]
    [InlineData("ssh://server-01", false)]
    // Not a valid URL for the check, but refused as URL (not converted to its host)
    [InlineData("https://user:password@example.com", true)]
    [InlineData("", false)]
    public void ContainsHttpUrl(string input, bool expected)
    {
        Assert.Equal(expected, HttpUrlHelper.ContainsHttpUrl(input));
    }

    [Theory]
    [InlineData("HTTPS://Example.com:443/", "https://example.com")]
    [InlineData("https://example.com", "https://example.com")]
    [InlineData("https://example.com/", "https://example.com")]
    [InlineData("https://example.com/api/", "https://example.com/api/")]
    [InlineData("https://example.com/api", "https://example.com/api")]
    [InlineData("https://example.com/api?x=1#top", "https://example.com/api?x=1")]
    [InlineData("https://example.com:8006/test", "https://example.com:8006/test")]
    public void GetKey(string url, string expected)
    {
        Assert.Equal(expected, HttpUrlHelper.GetKey(new Uri(url)));
    }

    [Fact]
    public void GetKey_PathIsCaseSensitive()
    {
        Assert.NotEqual(HttpUrlHelper.GetKey(new Uri("https://example.com/API")),
            HttpUrlHelper.GetKey(new Uri("https://example.com/api")));
    }

    [Theory]
    [InlineData("server-01", null, "https://server-01")]
    [InlineData("server-01", 443, "https://server-01")]
    [InlineData("server-01", 80, "http://server-01")]
    [InlineData("server-01", 8006, "https://server-01:8006")]
    [InlineData("10.0.0.1", null, "https://10.0.0.1")]
    [InlineData("2001:db8::1", 8443, "https://[2001:db8::1]:8443")]
    public void FromHost(string host, int? port, string expected)
    {
        Assert.Equal(expected, HttpUrlHelper.FromHost(host, port));
    }
}
