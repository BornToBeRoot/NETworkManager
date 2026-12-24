using System.Collections.Generic;
using System.Linq;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class SNTPServerTests
{
    private static readonly List<ServerConnectionInfoProfile> Profiles =
    [
        new("Cloudflare", [new("time.cloudflare.com", 123)]),
        new("Company", [new("10.0.0.1", 123), new("10.0.0.2", 1123)])
    ];

    [Theory]
    [InlineData("Company", "10.0.0.1:123, 10.0.0.2:1123")]
    [InlineData(" cloudflare ", "time.cloudflare.com:123")]
    [InlineData("10.0.0.3", "10.0.0.3:123")]
    [InlineData("dc01:1123", "dc01:1123")]
    [InlineData("2001:db8::1", "[2001:db8::1]:123")]
    [InlineData("[2001:db8::1]:1123", "[2001:db8::1]:1123")]
    [InlineData("Cloudflare; ntp.example.com", "time.cloudflare.com:123, ntp.example.com:123")]
    // Every server only once
    [InlineData("Company; 10.0.0.1; TIME.cloudflare.com; Cloudflare",
        "10.0.0.1:123, 10.0.0.2:1123, TIME.cloudflare.com:123")]
    public void TryResolveServers_Valid(string input, string expected)
    {
        Assert.True(SNTPServer.TryResolveServers(input, Profiles, out var servers, out var useWindows));
        Assert.False(useWindows);
        Assert.Equal(expected, string.Join(", ", servers.Select(x => x.ToString())));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("Cloudflare;")]
    [InlineData("not a server")]
    [InlineData("Cloudflare; 10.0.0.1:99999")]
    public void TryResolveServers_Invalid(string input)
    {
        Assert.False(SNTPServer.TryResolveServers(input, Profiles, out var servers, out _));
        Assert.Empty(servers);
    }

    [Theory]
    [InlineData("[Windows NTP]", 0)]
    [InlineData(" [windows ntp] ; Company", 2)]
    public void TryResolveServers_WindowsNTPServer(string input, int expectedServers)
    {
        Assert.True(SNTPServer.TryResolveServers(input, Profiles, out var servers, out var useWindows));
        Assert.True(useWindows);
        Assert.Equal(expectedServers, servers.Count);
    }

    [Theory]
    [InlineData("[Windows NTP]", true)]
    [InlineData("company", true)]
    [InlineData("10.0.0.1", false)]
    [InlineData("[Windows NTP]; Company", false)]
    public void IsSingleName(string input, bool expected)
    {
        Assert.Equal(expected, SNTPServer.IsSingleName(input, Profiles));
    }
}
