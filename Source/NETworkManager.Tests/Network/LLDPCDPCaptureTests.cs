using System;
using System.Linq;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class LLDPCDPCaptureTests
{
    private static readonly LLDPCDPAdapter[] Adapters =
    [
        new(20, "Ethernet", "Example Network Connection"),
        new(21, "Ethernet 2", "Example Network Connection #2")
    ];

    /// <summary>
    ///     LLDP frame with the port and the time to live.
    /// </summary>
    private static LLDPCDPFrame Lldp(int interfaceIndex, byte source, string port, byte timeToLive = 120)
    {
        return new LLDPCDPFrame(interfaceIndex,
        [
            .. Convert.FromHexString("0180C200000E0200000000"), source, 0x88, 0xCC,
            0x04, (byte)(port.Length + 1), 0x05, .. port.Select(x => (byte)x),
            0x06, 0x02, 0x00, timeToLive,
            0x00, 0x00
        ]);
    }

    /// <summary>
    ///     CDP frame with the port.
    /// </summary>
    private static LLDPCDPFrame Cdp(int interfaceIndex, byte source, string port)
    {
        return new LLDPCDPFrame(interfaceIndex,
        [
            .. Convert.FromHexString("01000CCCCCCC0200000000"), source, 0x00, (byte)(16 + port.Length),
            .. Convert.FromHexString("AAAA0300000C200002B40000"),
            0x00, 0x03, 0x00, (byte)(4 + port.Length), .. port.Select(x => (byte)x)
        ]);
    }

    private static string[] GetPackages(params LLDPCDPFrame[] frames)
    {
        return LLDPCDPCapture.GetPackages(frames, Adapters)
            .Select(x => $"{x.LocalConnection}|{x.Protocol}|{x.Port}").ToArray();
    }

    [Fact]
    public void GetPackages_OnePerAdapterProtocolAndSource()
    {
        Assert.Equal(["Ethernet|LLDP|1", "Ethernet|CDP|1", "Ethernet|LLDP|phone", "Ethernet 2|LLDP|1"],
            GetPackages(Lldp(20, 1, "1"), Cdp(20, 1, "1"), Lldp(20, 2, "phone"), Lldp(21, 1, "1"), Lldp(20, 1, "1"),
                Cdp(20, 1, "1")));
    }

    [Fact]
    public void GetPackages_LatestFrameIsUsed()
    {
        Assert.Equal(["Ethernet|LLDP|2"], GetPackages(Lldp(20, 1, "1"), Lldp(20, 1, "2")));
    }

    [Fact]
    public void GetPackages_FrameThatEndsLldp_OnlyIfThereIsNoOther()
    {
        Assert.Equal(["Ethernet|LLDP|1"], GetPackages(Lldp(20, 1, "1"), Lldp(20, 1, "end", 0)));
        Assert.Equal(["Ethernet|LLDP|1"], GetPackages(Lldp(20, 1, "end", 0), Lldp(20, 1, "1")));
        Assert.Equal(["Ethernet|LLDP|end"], GetPackages(Lldp(20, 1, "end", 0)));
    }

    [Fact]
    public void GetPackages_OtherFrames_AreIgnored()
    {
        Assert.Empty(GetPackages(new LLDPCDPFrame(20, []), new LLDPCDPFrame(20, new byte[60])));
    }

    [Fact]
    public void GetPackages_UnknownAdapter_HasNoLocalConnection()
    {
        var info = Assert.Single(LLDPCDPCapture.GetPackages([Lldp(99, 1, "1")], Adapters));

        Assert.Null(info.LocalConnection);
        Assert.Null(info.LocalInterface);
    }
}
