using System.Linq;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class WakeOnLANTests
{
    [Theory]
    [InlineData("00:1A:2B:3C:4D:5E")]
    [InlineData("001a.2b3c.4d5e")]
    public void CreateMagicPacket(string macAddress)
    {
        var packet = WakeOnLAN.CreateMagicPacket(macAddress);

        // 6 x 0xFF, then 16 x the MAC address
        Assert.Equal(102, packet.Length);
        Assert.All(packet.Take(6), x => Assert.Equal(0xFF, x));

        for (var i = 1; i <= 16; i++)
            Assert.Equal([0x00, 0x1A, 0x2B, 0x3C, 0x4D, 0x5E], packet.Skip(i * 6).Take(6));
    }
}
