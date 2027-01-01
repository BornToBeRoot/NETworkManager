using System;
using System.Linq;
using System.Text;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class LLDPCDPParserTests
{
    #region Frames

    private static byte[] Hex(string hex)
    {
        return Convert.FromHexString(hex.Replace(" ", ""));
    }

    private static byte[] Text(string text)
    {
        return Encoding.UTF8.GetBytes(text);
    }

    private static byte[] LldpTlv(int type, params byte[][] value)
    {
        var data = value.SelectMany(x => x).ToArray();

        return [(byte)((type << 1) | (data.Length >> 8)), (byte)data.Length, .. data];
    }

    private static byte[] CdpTlv(int type, params byte[][] value)
    {
        var data = value.SelectMany(x => x).ToArray();
        var length = data.Length + 4;

        return [(byte)(type >> 8), (byte)type, (byte)(length >> 8), (byte)length, .. data];
    }

    private static readonly byte[] LldpEnd = [0, 0];

    /// <summary>
    ///     LLDP frame with the mandatory values (chassis ID, port ID, time to live) and the passed ones.
    /// </summary>
    private static byte[] Lldp(params byte[][] tlvs)
    {
        return LldpRaw([
            LldpTlv(1, Hex("04 02005E1000AB")), LldpTlv(2, Hex("05"), Text("gi1/0/12")), LldpTlv(3, Hex("0078")), .. tlvs
        ]);
    }

    private static byte[] LldpRaw(params byte[][] tlvs)
    {
        return [.. Hex("0180C200000E 020000000001 88CC"), .. tlvs.SelectMany(x => x)];
    }

    private static byte[] Cdp(params byte[][] tlvs)
    {
        var data = tlvs.SelectMany(x => x).ToArray();
        var length = data.Length + 12;

        return
        [
            .. Hex("01000CCCCCCC 020000000001"), (byte)(length >> 8), (byte)length,
            .. Hex("AAAA03 00000C 2000 02 B4 0000"), .. data
        ];
    }

    private const string CdpIPv4 = "01 01 CC 0004 C0A80102";
    private const string CdpIPv6 = "02 08 AAAA0300000086DD 0010 FE800000000000000000000000000001";

    #endregion

    [Fact]
    public void Parse_Lldp_AllValues()
    {
        var info = LLDPCDPParser.Parse(Lldp(
            LldpTlv(4, Text("Office - PC-01")),
            LldpTlv(5, Text("switch-01")),
            LldpTlv(6, Text("Example Switch OS 4.2.1")),
            LldpTlv(8, Hex("05 01 C0A80102 02 00000001 00")),
            LldpTlv(8, Hex("11 02 FE800000000000000000000000000001 02 00000001 00")),
            LldpTlv(127, Hex("0080C2 01 000A")),
            LldpTlv(127, Hex("0012BB 0A"), Text("GS-24P")),
            LldpEnd), "Ethernet", "Example Network Connection");

        Assert.Equal("LLDP", info.Protocol);
        Assert.Equal("switch-01", info.Device);
        Assert.Equal("Example Switch OS 4.2.1", info.DeviceDescription);
        Assert.Equal("gi1/0/12", info.Port);
        Assert.Equal("Office - PC-01", info.PortDescription);
        Assert.Equal("GS-24P", info.Model);
        Assert.Equal("10", info.VLAN);
        Assert.Equal("192.168.1.2; fe80::1", info.IPAddress);
        Assert.Equal("192.168.1.2; fe80::1", info.Management);
        Assert.Equal("02:00:5E:10:00:AB", info.ChassisId);
        Assert.Equal("120", info.TimeToLive);
        Assert.Equal("Ethernet", info.LocalConnection);
        Assert.Equal("Example Network Connection", info.LocalInterface);
    }

    [Fact]
    public void Parse_Cdp_AllValues()
    {
        var info = LLDPCDPParser.Parse(Cdp(
            CdpTlv(0x0001, Text("switch-01")),
            CdpTlv(0x0002, Hex("00000002" + CdpIPv4 + CdpIPv6)),
            CdpTlv(0x0003, Text("GigabitEthernet0/1")),
            CdpTlv(0x0005, Text("Example IOS 15.2")),
            CdpTlv(0x0006, Text("cisco WS-C2960")),
            CdpTlv(0x000A, Hex("000A")),
            CdpTlv(0x0016, Hex("00000001" + CdpIPv4))), "Ethernet", "Example Network Connection");

        Assert.Equal("CDP", info.Protocol);
        Assert.Equal("switch-01", info.Device);
        Assert.Equal("Example IOS 15.2", info.DeviceDescription);
        Assert.Equal("GigabitEthernet0/1", info.Port);
        Assert.Null(info.PortDescription);
        Assert.Equal("cisco WS-C2960", info.Model);
        Assert.Equal("10", info.VLAN);
        Assert.Equal("192.168.1.2; fe80::1", info.IPAddress);
        Assert.Equal("192.168.1.2", info.Management);
        Assert.Null(info.ChassisId);
        Assert.Equal("180", info.TimeToLive);
        Assert.Equal("Ethernet", info.LocalConnection);
        Assert.Equal("Example Network Connection", info.LocalInterface);
    }

    [Fact]
    public void Parse_MissingValues_AreNull()
    {
        var lldp = LLDPCDPParser.Parse(Lldp(LldpEnd));
        var cdp = LLDPCDPParser.Parse(Cdp(CdpTlv(0x0001, Text("switch-01"))));

        Assert.All(new[] { lldp.Device, lldp.DeviceDescription, lldp.PortDescription, lldp.Model, lldp.VLAN, lldp.IPAddress, lldp.Management },
            Assert.Null);
        Assert.All(new[] { cdp.DeviceDescription, cdp.Port, cdp.Model, cdp.VLAN, cdp.IPAddress, cdp.Management }, Assert.Null);
    }

    #region Protocol

    [Fact]
    public void Parse_LldpWithChassisIdLikeCdp_IsLldp()
    {
        // Bytes 20-21 of the frame are 20-00, the position of the CDP protocol ID
        var info = LLDPCDPParser.Parse(LldpRaw(LldpTlv(1, Hex("04 02005E2000AB")), LldpTlv(5, Text("switch-01")), LldpEnd));

        Assert.Equal("LLDP", info.Protocol);
        Assert.Equal("switch-01", info.Device);
        Assert.Equal("02:00:5E:20:00:AB", info.ChassisId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0180C200000E 020000000001 88")]
    // Spanning tree
    [InlineData("0180C2000000 020000000001 0026 424203 0000 02 02 7C 8000020000000001 00000000 8000020000000001 8001 0000 1400 0200 0F00 00")]
    // DTP, same destination address as CDP
    [InlineData("01000CCCCCCC 020000000001 0022 AAAA03 00000C 2004 01 0001 0008 00000000")]
    // IPv4
    [InlineData("020000000002 020000000001 0800 4500001400000000400100000A0000010A000002")]
    public void Parse_OtherFrames_ReturnsNull(string frame)
    {
        Assert.Null(LLDPCDPParser.GetProtocol(Hex(frame)));
        Assert.Null(LLDPCDPParser.Parse(Hex(frame)));
    }

    #endregion

    #region LLDP

    [Theory]
    [InlineData(20)]
    [InlineData(21)]
    public void Parse_LldpPadding_IsIgnored(int length)
    {
        byte[] frame = [.. Lldp(LldpTlv(5, Text("switch-01")), LldpEnd), .. Enumerable.Repeat((byte)0xFF, length)];

        var info = LLDPCDPParser.Parse(frame);

        Assert.Equal("switch-01", info.Device);
        Assert.Null(info.DeviceDescription);
    }

    [Fact]
    public void Parse_LldpEmptyTexts_AreNull()
    {
        var info = LLDPCDPParser.Parse(Lldp(LldpTlv(4), LldpTlv(5), LldpTlv(6), LldpEnd));

        Assert.Null(info.PortDescription);
        Assert.Null(info.Device);
        Assert.Null(info.DeviceDescription);
    }

    [Fact]
    public void Parse_LldpRepeatedValues_FirstOneIsUsed()
    {
        var info = LLDPCDPParser.Parse(Lldp(
            LldpTlv(127, Hex("0080C2 01 000A")), LldpTlv(127, Hex("0080C2 01 0014")),
            LldpTlv(5, Text("switch-01")), LldpTlv(5, Text("switch-02")), LldpEnd));

        Assert.Equal("10", info.VLAN);
        Assert.Equal("switch-01", info.Device);
    }

    [Fact]
    public void Parse_LldpVlan0_IsNotReported()
    {
        Assert.Null(LLDPCDPParser.Parse(Lldp(LldpTlv(127, Hex("0080C2 01 0000")), LldpEnd)).VLAN);
    }

    [Fact]
    public void Parse_LldpManagementMACAddress_IsNoIPAddress()
    {
        var info = LLDPCDPParser.Parse(Lldp(LldpTlv(8, Hex("07 06 02005E1000AB 02 00000001 00")), LldpEnd));

        Assert.Null(info.IPAddress);
        Assert.Equal("02:00:5E:10:00:AB", info.Management);
    }

    [Theory]
    // MAC address
    [InlineData("04 02005E1000AB", "02:00:5E:10:00:AB")]
    // IPv4 and IPv6 address
    [InlineData("05 01 C0A80102", "192.168.1.2")]
    [InlineData("05 02 FE800000000000000000000000000001", "fe80::1")]
    // MAC address sent as text
    [InlineData("07 30323A30303A35653A31303A30303A6162", "02:00:5E:10:00:AB")]
    // Text (locally assigned) and binary data sent as text
    [InlineData("07 7377312D31", "sw1-1")]
    [InlineData("07 02005E1000AB", "02:00:5E:10:00:AB")]
    [InlineData("07 0026B94567A1", "00:26:B9:45:67:A1")]
    [InlineData("07 F826B94567A1", "F8:26:B9:45:67:A1")]
    [InlineData("07 7377312D310D0A00", "sw1-1")]
    [InlineData("07 42FC726F2D31 31", "Büro-11")]
    // Without a value
    [InlineData("04", null)]
    public void Parse_LldpChassisId(string value, string expected)
    {
        Assert.Equal(expected, LLDPCDPParser.Parse(LldpRaw(LldpTlv(1, Hex(value)), LldpEnd)).ChassisId);
    }

    [Theory]
    [InlineData("03 02005E1000AB", "02:00:5E:10:00:AB")]
    [InlineData("04 01 C0A80102", "192.168.1.2")]
    [InlineData("05 6769312F302F3132", "gi1/0/12")]
    [InlineData("07 3132", "12")]
    public void Parse_LldpPort(string value, string expected)
    {
        Assert.Equal(expected, LLDPCDPParser.Parse(LldpRaw(LldpTlv(2, Hex(value)), LldpEnd)).Port);
    }

    #endregion

    #region CDP

    [Fact]
    public void Parse_CdpPadding_IsIgnored()
    {
        byte[] frame = [.. Cdp(CdpTlv(0x0001, Text("SW1"))), .. new byte[14]];

        Assert.Equal("SW1", LLDPCDPParser.Parse(frame).Device);
    }

    [Theory]
    [InlineData("7FFFFFFF")]
    [InlineData("FFFFFFFF")]
    public void Parse_CdpWrongNumberOfAddresses_EndsWithTheData(string count)
    {
        var info = LLDPCDPParser.Parse(Cdp(
            CdpTlv(0x0002, Hex(count + CdpIPv4)), CdpTlv(0x0003, Text("Gi0/1"))));

        Assert.Equal("192.168.1.2", info.IPAddress);
        Assert.Equal("Gi0/1", info.Port);
    }

    [Theory]
    // IPv4 and IPv6 with the type of the other one
    [InlineData("02 01 CC 0004 C0A80103")]
    [InlineData("01 08 AAAA0300000086DD 0010 FE800000000000000000000000000002")]
    public void Parse_CdpAddressWithWrongProtocolType_IsSkipped(string address)
    {
        var info = LLDPCDPParser.Parse(Cdp(CdpTlv(2, Hex("00000002" + address + CdpIPv4))));

        Assert.Equal("192.168.1.2", info.IPAddress);
    }

    [Fact]
    public void Parse_CdpUnknownAddress_IsSkipped()
    {
        // Protocol with 3 bytes, address with 2 bytes
        var info = LLDPCDPParser.Parse(Cdp(
            CdpTlv(0x0002, Hex("00000002 02 03 AAAA03 0002 0102" + CdpIPv4)), CdpTlv(0x0003, Text("Gi0/1"))));

        Assert.Equal("192.168.1.2", info.IPAddress);
        Assert.Equal("Gi0/1", info.Port);
    }

    #endregion

    #region Texts

    [Fact]
    public void Parse_Umlauts_KeepTheFollowingValues()
    {
        var lldp = LLDPCDPParser.Parse(Lldp(LldpTlv(5, Text("B\u00FCro-Switch")), LldpTlv(6, Text("OS")), LldpEnd));
        var cdp = LLDPCDPParser.Parse(Cdp(CdpTlv(0x0001, Text("B\u00FCro-Switch")), CdpTlv(0x0003, Text("Gi0/1"))));

        Assert.Equal("B\u00FCro-Switch", lldp.Device);
        Assert.Equal("OS", lldp.DeviceDescription);
        Assert.Equal("B\u00FCro-Switch", cdp.Device);
        Assert.Equal("Gi0/1", cdp.Port);
    }

    [Fact]
    public void Parse_Latin1Text()
    {
        var info = LLDPCDPParser.Parse(Cdp(CdpTlv(0x0001, Encoding.Latin1.GetBytes("B\u00FCro-Switch"))));

        Assert.Equal("B\u00FCro-Switch", info.Device);
    }

    [Fact]
    public void Parse_NullTerminatedText_IsTrimmed()
    {
        Assert.Equal("switch-01", LLDPCDPParser.Parse(Lldp(LldpTlv(5, Text("switch-01\0\0")), LldpEnd)).Device);
    }

    #endregion

    #region Invalid frames

    [Theory]
    [InlineData("8100 0001")]
    // Priority tag, two tags
    [InlineData("8100 E000")]
    [InlineData("88A8 0064 8100 0001")]
    public void Parse_VlanTag_IsSkipped(string tag)
    {
        var lldp = Lldp(LldpTlv(5, Text("switch")));
        var cdp = Cdp(CdpTlv(1, Text("switch")), CdpTlv(3, Text("Gi1/0/12")));

        var lldpInfo = LLDPCDPParser.Parse([.. lldp[..12], .. Hex(tag), .. lldp[12..]]);
        var cdpInfo = LLDPCDPParser.Parse([.. cdp[..12], .. Hex(tag), .. cdp[12..], 0, 0, 0, 0]);

        Assert.Equal(("LLDP", "switch", "gi1/0/12", "120"),
            (lldpInfo?.Protocol, lldpInfo?.Device, lldpInfo?.Port, lldpInfo?.TimeToLive));
        Assert.Equal(("CDP", "switch", "Gi1/0/12", "180"),
            (cdpInfo?.Protocol, cdpInfo?.Device, cdpInfo?.Port, cdpInfo?.TimeToLive));
    }

    [Fact]
    public void Parse_CutFrames_DontThrow()
    {
        byte[][] frames =
        [
            Lldp(LldpTlv(5, Text("switch-01")), LldpTlv(8, Hex("05 01 C0A80102 02 00000001 00")),
                LldpTlv(127, Hex("0080C2 01 000A")), LldpEnd),
            Cdp(CdpTlv(0x0001, Text("switch-01")), CdpTlv(0x0002, Hex("00000002" + CdpIPv4 + CdpIPv6)),
                CdpTlv(0x000A, Hex("000A")))
        ];

        foreach (var frame in frames)
            for (var length = 0; length <= frame.Length; length++)
                LLDPCDPParser.Parse(frame.AsSpan(0, length));
    }

    [Fact]
    public void Parse_RandomData_DoesntThrow()
    {
        var random = new Random(1);

        byte[][] headers = [LldpRaw(), Cdp()];

        for (var i = 0; i < 20_000; i++)
        {
            var data = new byte[random.Next(0, 200)];
            random.NextBytes(data);

            // Small types and lengths, so the values are read instead of ending at the first one
            for (var j = 0; j < data.Length; j++)
                if (random.Next(2) == 0)
                    data[j] = (byte)random.Next(0, 23);

            byte[] frame = [.. headers[i % 2], .. data];

            // Length of the CDP data
            if (i % 2 == 1)
                frame[12] = 0x05;

            Assert.NotNull(LLDPCDPParser.Parse(frame));
        }
    }

    #endregion
}
