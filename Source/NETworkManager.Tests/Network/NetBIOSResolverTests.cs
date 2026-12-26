using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class NetBIOSResolverTests
{
    // 57 bytes header, 18 bytes per name, then the MAC address
    private static byte[] CreateResponse(int names, params byte[] macAddress)
    {
        return [.. new byte[57 + 18 * names], .. macAddress];
    }

    [Fact]
    public void MACAddress()
    {
        Assert.Equal("001A2B3C4D5E",
            NetBIOSResolver.GetMACAddress(CreateResponse(2, 0x00, 0x1A, 0x2B, 0x3C, 0x4D, 0x5E, 0x00), 2));
    }

    [Fact]
    public void NoMACAddress_OnlyZeros()
    {
        Assert.Equal(string.Empty, NetBIOSResolver.GetMACAddress(CreateResponse(2, 0, 0, 0, 0, 0, 0), 2));
    }

    [Fact]
    public void NoMACAddress_ShortResponse()
    {
        Assert.Equal(string.Empty, NetBIOSResolver.GetMACAddress(CreateResponse(2, 0x00, 0x1A), 2));
    }
}
