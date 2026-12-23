using System.Linq;
using System.Net;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class SNTPLookupInfoTests
{
    private static SNTPLookupInfo Create(string ipAddress, int port = 123)
    {
        return new SNTPLookupInfo("pool.ntp.org", IPAddress.Parse(ipAddress), port, new SNTPDateTime());
    }

    [Theory]
    [InlineData("1.2.3.4", "1.2.3.4:123")]
    [InlineData("2001:db8::1", "[2001:db8::1]:123")]
    public void IPEndPoint_IPv6AddressInBrackets(string ipAddress, string expected)
    {
        Assert.Equal(expected, Create(ipAddress).IPEndPoint);
    }

    [Fact]
    public void OpenInTarget_HasHostnameAndIPAddress()
    {
        var target = Create("1.2.3.4").OpenInTarget;

        Assert.Equal("pool.ntp.org", target.Hostname);
        Assert.Equal("1.2.3.4", target.IPAddress);
    }

    [Fact]
    public void CompareIPEndPoints_SortsByAddressThenPort()
    {
        SNTPLookupInfo[] results = [Create("10.0.0.10"), Create("10.0.0.9", 124), Create("10.0.0.9")];

        Assert.Equal(["10.0.0.9:123", "10.0.0.9:124", "10.0.0.10:123"],
            results.OrderBy(x => x, System.Collections.Generic.Comparer<SNTPLookupInfo>.Create(
                SNTPLookupInfo.CompareIPEndPoints)).Select(x => x.IPEndPoint));
    }
}
