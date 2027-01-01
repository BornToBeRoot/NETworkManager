using System;
using System.Linq;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class LLDPCDPCaptureTests
{
    private static readonly LLDPCDPAdapter[] Adapters =
    [
        new(20, "Ethernet", "Example Network Connection", "02-00-00-00-00-AA", true),
        new(21, "Ethernet 2", "Example Network Connection #2", null, true)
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
    public void GetPackages_FrameWithVlanTag_OnlyIfThereIsNoOther()
    {
        var vlan = Lldp(20, 1, "vlan10");
        vlan = vlan with { Data = [.. vlan.Data[..12], 0x81, 0x00, 0x00, 0x0A, .. vlan.Data[12..]] };

        Assert.Equal(["Ethernet|LLDP|ether5"], GetPackages(Lldp(20, 1, "ether5"), vlan));
        Assert.Equal(["Ethernet|LLDP|vlan10"], GetPackages(vlan));
        // The other one only ends LLDP
        Assert.Equal(["Ethernet|LLDP|vlan10"], GetPackages(vlan, Lldp(20, 1, "end", 0)));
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

    [Fact]
    public void GetPackages_FramesOfThisComputer_AreIgnored()
    {
        Assert.Equal(["Ethernet 2|LLDP|1"], GetPackages(Lldp(21, 0xAA, "own"), Cdp(21, 0xAA, "own"), Lldp(21, 1, "1")));
    }

    [Fact]
    public void GetPackages_HasTheInterfaceIndex()
    {
        Assert.Equal(21, Assert.Single(LLDPCDPCapture.GetPackages([Lldp(21, 1, "1")], Adapters)).LocalInterfaceIndex);
    }

    [Fact]
    public void GetPackages_SharedAdapter_HasTheInterfaceIndexOfTheVirtualOne()
    {
        LLDPCDPAdapter[] adapters =
        [
            new(10, "vEthernet (Default Switch)", null, "02-00-00-00-00-BB", false),
            new(17, "vEthernet (External)", null, "02-00-00-00-00-AA", false),
            .. Adapters
        ];

        var package = Assert.Single(LLDPCDPCapture.GetPackages([Lldp(20, 1, "1")], adapters));

        Assert.Equal("Ethernet", package.LocalConnection);
        Assert.Equal(17, package.LocalInterfaceIndex);
    }

    [Theory]
    // Own process, crashed instance
    [InlineData("NETworkManager_100", true)]
    [InlineData("NETworkManager_300", true)]
    // Running instance
    [InlineData("NETworkManager_200", false)]
    // Other programs
    [InlineData("NETworkManager_", false)]
    [InlineData("NETworkManager_1a", false)]
    // Cut off by "pktmon filter list"
    [InlineData("NETworkManager_LLDPCDPCa...", false)]
    [InlineData("Capture-637000000000000000", false)]
    [InlineData("300", false)]
    public void IsLeftover_OnlyOfInstancesThatAreNotRunning(string name, bool expected)
    {
        Assert.Equal(expected, LLDPCDPCapture.IsLeftover(name, 100, id => id == 200));
    }
}
