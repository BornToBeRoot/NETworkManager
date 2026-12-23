using System.Linq;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class WindowsNTPServerTests
{
    [Theory]
    [InlineData("NTP", "time.windows.com,0x9", "time.windows.com:123")]
    [InlineData("NTP", "10.0.0.1,0x8  2001:db8::1 10.0.0.1", "10.0.0.1:123, [2001:db8::1]:123")]
    // Domain: the configured server is not used
    [InlineData("NT5DS", "time.windows.com,0x9", "dc01.example.com:123")]
    [InlineData("nt5ds", null, "dc01.example.com:123")]
    [InlineData("AllSync", "time.windows.com,0x9", "dc01.example.com:123, time.windows.com:123")]
    [InlineData("NoSync", "time.windows.com,0x9", "")]
    [InlineData("NTP", null, "")]
    [InlineData(null, "time.windows.com,0x9", "time.windows.com:123")]
    public void GetServers_ByType(string type, string ntpServer, string expected)
    {
        var servers = WindowsNTPServer.GetServers(type, ntpServer, () => "dc01.example.com");

        Assert.Equal(expected, string.Join(", ", servers.Select(x => x.ToString())));
    }

    [Fact]
    public void GetServers_NoDomainController_Empty()
    {
        Assert.Empty(WindowsNTPServer.GetServers("NT5DS", "time.windows.com,0x9", () => null));
    }
}
