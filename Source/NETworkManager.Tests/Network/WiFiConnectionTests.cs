using System;
using System.Text;
using NETworkManager.Models.Network;
using Windows.Devices.WiFi;
using Windows.Networking.Connectivity;
using Xunit;

namespace NETworkManager.Tests.Network;

public class WiFiConnectionTests
{
    /// <summary>
    ///     Creates a native WLAN_CONNECTION_ATTRIBUTES structure.
    /// </summary>
    private static byte[] ConnectionAttributes(string profileName, string ssid, byte[] bssid, uint phyType,
        uint signalQuality, uint rxRate, uint txRate, uint authAlgorithm)
    {
        var data = new byte[WlanApi.ConnectionAttributesSize];

        BitConverter.GetBytes(1u).CopyTo(data, 0); // isState: connected
        Encoding.Unicode.GetBytes(profileName).CopyTo(data, 8);

        var ssidBytes = Encoding.UTF8.GetBytes(ssid);
        BitConverter.GetBytes((uint)ssidBytes.Length).CopyTo(data, 520);
        ssidBytes.CopyTo(data, 524);

        BitConverter.GetBytes(1u).CopyTo(data, 556); // dot11BssType: infrastructure
        bssid.CopyTo(data, 560);
        BitConverter.GetBytes(phyType).CopyTo(data, 568);
        BitConverter.GetBytes(signalQuality).CopyTo(data, 576);
        BitConverter.GetBytes(rxRate).CopyTo(data, 580);
        BitConverter.GetBytes(txRate).CopyTo(data, 584);
        BitConverter.GetBytes(1u).CopyTo(data, 588); // bSecurityEnabled
        BitConverter.GetBytes(authAlgorithm).CopyTo(data, 596);
        BitConverter.GetBytes(4u).CopyTo(data, 600); // dot11CipherAlgorithm: CCMP

        return data;
    }

    private static readonly byte[] Bssid = [0x02, 0x00, 0x5E, 0x10, 0x00, 0x01];

    [Fact]
    public void ConnectionAttributes_HaveTheNativeSize()
    {
        Assert.Equal(604, WlanApi.ConnectionAttributesSize);
    }

    [Fact]
    public void ParseConnectionAttributes_ReadsAllValues()
    {
        var attributes = WlanApi.ParseConnectionAttributes(
            ConnectionAttributes("Home-WiFi", "Home-WiFi", Bssid, 10, 92, 1_201_000, 864_800, 9));

        Assert.NotNull(attributes);
        Assert.Equal("Home-WiFi", attributes.ProfileName);
        Assert.Equal("Home-WiFi", attributes.Ssid);
        Assert.Equal("02:00:5e:10:00:01", attributes.Bssid);
        Assert.Equal(10u, attributes.PhyType);
        Assert.Equal(92u, attributes.SignalQuality);
        Assert.Equal(1_201_000u, attributes.ReceiveRateKbps);
        Assert.Equal(864_800u, attributes.TransmitRateKbps);
        Assert.Equal(9u, attributes.AuthAlgorithm);
    }

    [Fact]
    public void ParseConnectionAttributes_ReadsAnUtf8Ssid()
    {
        var attributes = WlanApi.ParseConnectionAttributes(
            ConnectionAttributes("Café", "Café ☕", Bssid, 8, 50, 0, 0, 7));

        Assert.Equal("Café ☕", attributes.Ssid);
        Assert.Equal("Café", attributes.ProfileName);
    }

    [Fact]
    public void ParseConnectionAttributes_TooSmall_IsNull()
    {
        Assert.Null(WlanApi.ParseConnectionAttributes(new byte[100]));
        Assert.Null(WlanApi.ParseConnectionAttributes(null));
    }

    [Theory]
    [InlineData(1u, NetworkAuthenticationType.Open80211)]
    [InlineData(2u, NetworkAuthenticationType.SharedKey80211)]
    [InlineData(6u, NetworkAuthenticationType.Rsna)]
    [InlineData(7u, NetworkAuthenticationType.RsnaPsk)]
    [InlineData(8u, NetworkAuthenticationType.Wpa3Enterprise192Bits)]
    [InlineData(9u, NetworkAuthenticationType.Wpa3Sae)]
    [InlineData(10u, NetworkAuthenticationType.Owe)]
    [InlineData(11u, NetworkAuthenticationType.Wpa3Enterprise)]
    [InlineData(0u, NetworkAuthenticationType.Unknown)]
    [InlineData(0x80000000u, NetworkAuthenticationType.Unknown)] // DOT11_AUTH_ALGO_IHV_START
    public void ToNetworkAuthenticationType_MapsTheNativeValue(uint authAlgorithm, NetworkAuthenticationType expected)
    {
        Assert.Equal(expected, WlanApi.ToNetworkAuthenticationType(authAlgorithm));
    }

    [Theory]
    [InlineData(-30, WiFiSignalStrength.Good)]
    [InlineData(-67, WiFiSignalStrength.Good)]
    [InlineData(-68, WiFiSignalStrength.Fair)]
    [InlineData(-75, WiFiSignalStrength.Fair)]
    [InlineData(-76, WiFiSignalStrength.Weak)]
    [InlineData(-95, WiFiSignalStrength.Weak)]
    public void GetSignalStrength_UsesTheThresholds(int rssi, WiFiSignalStrength expected)
    {
        Assert.Equal(expected, WiFi.GetSignalStrength(rssi));
    }

    [Theory]
    [InlineData(0, -100)]
    [InlineData(50, -75)]
    [InlineData(100, -50)]
    [InlineData(120, -50)]
    public void ConvertSignalQualityToRssi_IsLinear(int signalQuality, int expected)
    {
        Assert.Equal(expected, WiFi.ConvertSignalQualityToRssi(signalQuality));
    }

    private static WlanApi.WlanCurrentConnection Connection(int primaryFrequencyMHz, int channelNumber,
        WlanApi.WlanBssChannel channel, uint phyType = 10, string ssid = "Home-WiFi", int? rssi = -54,
        bool isBssListRead = true)
    {
        return new WlanApi.WlanCurrentConnection(Guid.Empty, "Example Wi-Fi 6 Wireless Adapter",
            new WlanApi.WlanConnectionAttributes("Home-WiFi", ssid, "02:00:5e:10:00:01", phyType, 92, 1_201_000,
                864_800, 7), rssi, primaryFrequencyMHz, channelNumber, channel, isBssListRead);
    }

    [Fact]
    public void CreateConnectionInfo_UsesTheChannelOfTheBssList()
    {
        var info = WiFi.CreateConnectionInfo(Connection(5180, 36, new WlanApi.WlanBssChannel(80, 5210)), null);

        Assert.Equal("Home-WiFi", info.Ssid);
        Assert.Equal("02:00:5E:10:00:01", info.Bssid);
        Assert.Equal(-54, info.Rssi);
        Assert.Equal(92, info.SignalQuality);
        Assert.Equal(WiFiRadio.GHz5, info.Radio);
        Assert.Equal(36, info.Channel);
        Assert.Equal(80, info.ChannelBandwidth);
        Assert.False(info.IsChannelBandwidthEstimated);
        Assert.Equal("802.11ax", info.PhyKind);
        Assert.Equal("WPA2 Personal (PSK)", info.NetworkAuthenticationType);
        Assert.Equal(1201, info.ReceiveRate);
        Assert.Equal(864.8, info.TransmitRate);
    }

    [Fact]
    public void CreateConnectionInfo_WithoutChannelWidth_IsEstimated()
    {
        var info = WiFi.CreateConnectionInfo(Connection(2437, 6, default, (uint)WiFiPhyKind.HT), null);

        Assert.Equal(WiFiRadio.GHz2dot4, info.Radio);
        Assert.Equal(6, info.Channel);
        Assert.Equal(20, info.ChannelBandwidth);
        Assert.True(info.IsChannelBandwidthEstimated);
    }

    [Fact]
    public void CreateConnectionInfo_NotInTheBssList_UsesTheChannelNumber()
    {
        var info = WiFi.CreateConnectionInfo(Connection(0, 149, default), null);

        Assert.Equal(WiFiRadio.Unknown, info.Radio);
        Assert.Equal(149, info.Channel);
        Assert.Equal(0, info.ChannelBandwidth);
    }

    [Fact]
    public void CreateConnectionInfo_SameAccessPoint_KeepsTheChannel()
    {
        var previous = WiFi.CreateConnectionInfo(Connection(5955, 1, new WlanApi.WlanBssChannel(160, 6025)), null);

        // The BSS list is not read again: no frequency and channel, a new signal strength
        var info = WiFi.CreateConnectionInfo(Connection(0, 1, default, rssi: -70, isBssListRead: false), previous);

        Assert.Equal(WiFiRadio.GHz6, info.Radio);
        Assert.Equal(1, info.Channel);
        Assert.Equal(160, info.ChannelBandwidth);
        Assert.Equal(5955, info.ChannelFrequencyInMegahertz);
        Assert.Equal(-70, info.Rssi);
    }

    [Fact]
    public void CreateConnectionInfo_SameAccessPointOnAnotherChannel_UsesTheNewChannel()
    {
        var previous = WiFi.CreateConnectionInfo(Connection(5260, 52, new WlanApi.WlanBssChannel(80, 5290)), null);

        // DFS radar switch to channel 36 (same BSSID), the BSS list was not read
        var info = WiFi.CreateConnectionInfo(Connection(0, 36, default, isBssListRead: false), previous);

        Assert.Equal(36, info.Channel);
        Assert.Equal(WiFiRadio.GHz5, info.Radio);
    }

    [Fact]
    public void CreateConnectionInfo_ChannelChangeWithAnOutdatedBssList_UsesTheLiveChannel()
    {
        var previous = WiFi.CreateConnectionInfo(Connection(5260, 52, new WlanApi.WlanBssChannel(80, 5290)), null);

        // Moved to channel 100, the BSS list (last scan) still has 5260 MHz (channel 52)
        var info = WiFi.CreateConnectionInfo(Connection(5260, 100, new WlanApi.WlanBssChannel(80, 5290)), previous);

        Assert.Equal(100, info.Channel);
        Assert.Equal(WiFiRadio.GHz5, info.Radio);
        Assert.True(info.IsChannelBandwidthEstimated);
        Assert.Equal(0, info.ChannelFrequencyInMegahertz); // read again after the retry interval
    }

    [Fact]
    public void CreateConnectionInfo_RetryWithTheSameOutdatedBssList_KeepsTheLiveChannel()
    {
        var before = WiFi.CreateConnectionInfo(Connection(5260, 52, new WlanApi.WlanBssChannel(80, 5290)), null);
        var outdated = WiFi.CreateConnectionInfo(Connection(5260, 100, new WlanApi.WlanBssChannel(80, 5290)), before);

        // Retry interval: the BSS list is read again, Windows has not scanned yet (still 5260 MHz, channel 52)
        var info = WiFi.CreateConnectionInfo(Connection(5260, 100, new WlanApi.WlanBssChannel(80, 5290)), outdated);

        Assert.Equal(100, info.Channel);
        Assert.True(info.IsChannelBandwidthEstimated);
        Assert.Equal(0, info.ChannelFrequencyInMegahertz); // read again after the retry interval
        Assert.Equal(5260, info.OutdatedChannelFrequencyInMegahertz);
    }

    [Fact]
    public void CreateConnectionInfo_RetryAfterAScan_UsesTheChannelOfTheBssList()
    {
        var before = WiFi.CreateConnectionInfo(Connection(5260, 52, new WlanApi.WlanBssChannel(80, 5290)), null);
        var outdated = WiFi.CreateConnectionInfo(Connection(5260, 100, new WlanApi.WlanBssChannel(80, 5290)), before);

        // Windows scanned meanwhile: the BSS list has the new channel
        var info = WiFi.CreateConnectionInfo(Connection(5500, 100, new WlanApi.WlanBssChannel(80, 5530)), outdated);

        Assert.Equal(100, info.Channel);
        Assert.Equal(80, info.ChannelBandwidth);
        Assert.False(info.IsChannelBandwidthEstimated);
        Assert.Equal(5500, info.ChannelFrequencyInMegahertz);
        Assert.Equal(0, info.OutdatedChannelFrequencyInMegahertz);
    }

    [Fact]
    public void CreateConnectionInfo_DriverNumbersTheCenterChannelAfterAChannelChange_UsesTheUpdatedBssList()
    {
        // The driver reports the center channel (58, then 106), the BSS list was updated to the primary channel 100
        var before = WiFi.CreateConnectionInfo(Connection(5260, 58, new WlanApi.WlanBssChannel(80, 5290)), null);
        var info = WiFi.CreateConnectionInfo(Connection(5500, 106, new WlanApi.WlanBssChannel(80, 5530)), before);

        Assert.Equal(100, info.Channel);
        Assert.False(info.IsChannelBandwidthEstimated);
        Assert.Equal(5500, info.ChannelFrequencyInMegahertz);
    }

    [Fact]
    public void CreateConnectionInfo_DriverNumbersTheCenterChannelAfterAWidthChange_UsesTheBssListAfterAScan()
    {
        // The driver reports the center channel: 42 (36 with 80 MHz), then 50 (36 with 160 MHz)
        var before = WiFi.CreateConnectionInfo(Connection(5180, 42, new WlanApi.WlanBssChannel(80, 5210)), null);

        // No scan yet: the BSS list still has 80 MHz (center 42), the live channel 50 doesn't match it
        var outdated = WiFi.CreateConnectionInfo(Connection(5180, 50, new WlanApi.WlanBssChannel(80, 5210)), before);

        // Retry after the scan: same primary frequency, the new center matches the live channel
        var info = WiFi.CreateConnectionInfo(Connection(5180, 50, new WlanApi.WlanBssChannel(160, 5250)), outdated);

        Assert.Equal(0, outdated.ChannelFrequencyInMegahertz);
        Assert.Equal(36, info.Channel);
        Assert.Equal(160, info.ChannelBandwidth);
        Assert.False(info.IsChannelBandwidthEstimated);
        Assert.Equal(5180, info.ChannelFrequencyInMegahertz);
        Assert.Equal(0, info.OutdatedChannelFrequencyInMegahertz);
    }

    [Fact]
    public void CreateConnectionInfo_DriverNumbersTheCenterChannelAndSwitchesBack_UsesTheBssList()
    {
        // 36 with 80 MHz (driver: 42), DFS switch to 100 (driver: 106) without a scan, then back to 36
        var before = WiFi.CreateConnectionInfo(Connection(5180, 42, new WlanApi.WlanBssChannel(80, 5210)), null);
        var outdated = WiFi.CreateConnectionInfo(Connection(5180, 106, new WlanApi.WlanBssChannel(80, 5210)), before);
        var info = WiFi.CreateConnectionInfo(Connection(5180, 42, new WlanApi.WlanBssChannel(80, 5210)), outdated);

        Assert.Equal(106, outdated.Channel);
        Assert.Equal(36, info.Channel);
        Assert.Equal(80, info.ChannelBandwidth);
        Assert.False(info.IsChannelBandwidthEstimated);
    }

    [Fact]
    public void CreateConnectionInfo_RetryWithoutTheLiveChannel_UsesTheBssList()
    {
        var before = WiFi.CreateConnectionInfo(Connection(5260, 52, new WlanApi.WlanBssChannel(80, 5290)), null);
        var outdated = WiFi.CreateConnectionInfo(Connection(5260, 100, new WlanApi.WlanBssChannel(80, 5290)), before);

        // The channel number could not be read (0): it can't contradict the BSS list
        var info = WiFi.CreateConnectionInfo(Connection(5260, 0, new WlanApi.WlanBssChannel(80, 5290)), outdated);

        Assert.Equal(52, info.Channel);
        Assert.Equal(5260, info.ChannelFrequencyInMegahertz);
        Assert.False(info.IsChannelBandwidthEstimated);
    }

    [Fact]
    public void CreateConnectionInfo_DriverNumbersTheCenterChannel_KeepsTheChannelOfTheBssList()
    {
        // The driver reports 42 (center of 80 MHz), the BSS list the primary channel 36
        var previous = WiFi.CreateConnectionInfo(Connection(5180, 42, new WlanApi.WlanBssChannel(80, 5210)), null);
        var info = WiFi.CreateConnectionInfo(Connection(0, 42, default, isBssListRead: false), previous);

        Assert.Equal(36, previous.Channel);
        Assert.Equal(36, info.Channel);
        Assert.Equal(80, info.ChannelBandwidth);
        Assert.False(info.IsChannelBandwidthEstimated);
    }

    [Fact]
    public void CreateConnectionInfo_SameAccessPointNotInTheBssList_KeepsTheReadTime()
    {
        var previous = WiFi.CreateConnectionInfo(Connection(0, 149, default), null);

        var info = WiFi.CreateConnectionInfo(Connection(0, 149, default, isBssListRead: false), previous);

        Assert.Equal(previous.ChannelReadTime, info.ChannelReadTime);
        Assert.Equal(149, info.Channel);
    }

    [Fact]
    public void CreateConnectionInfo_NotInTheBssList_UsesTheBandOfAnUnambiguousChannel()
    {
        var info = WiFi.CreateConnectionInfo(Connection(0, 36, default), null);

        Assert.Equal(WiFiRadio.GHz5, info.Radio);
        Assert.Equal(36, info.Channel);
        Assert.Equal(80, info.ChannelBandwidth); // 802.11ax on 5 GHz
        Assert.True(info.IsChannelBandwidthEstimated);
    }

    [Theory]
    [InlineData(6, WiFiPhyKind.HE, WiFiRadio.GHz2dot4)]
    [InlineData(1, WiFiPhyKind.HT, WiFiRadio.GHz2dot4)]
    [InlineData(1, WiFiPhyKind.HE, WiFiRadio.Unknown)] // also 6 GHz channel 1
    [InlineData(36, WiFiPhyKind.HE, WiFiRadio.GHz5)]
    [InlineData(149, WiFiPhyKind.Vht, WiFiRadio.GHz5)]
    [InlineData(149, WiFiPhyKind.HE, WiFiRadio.Unknown)] // also 6 GHz channel 149
    [InlineData(197, WiFiPhyKind.HE, WiFiRadio.GHz6)]
    [InlineData(37, WiFiPhyKind.HE, WiFiRadio.GHz6)] // not a 5 GHz channel
    [InlineData(37, WiFiPhyKind.Vht, WiFiRadio.Unknown)]
    [InlineData(165, WiFiPhyKind.Vht, WiFiRadio.GHz5)]
    [InlineData(2, WiFiPhyKind.Eht, WiFiRadio.Unknown)] // 6 GHz channel 2 or 2.4 GHz channel 2
    [InlineData(197, WiFiPhyKind.Vht, WiFiRadio.Unknown)]
    [InlineData(0, WiFiPhyKind.HE, WiFiRadio.Unknown)]
    public void GetWiFiRadioFromChannel_OnlyUnambiguous(int channel, WiFiPhyKind phyKind, WiFiRadio expected)
    {
        Assert.Equal(expected, WiFi.GetWiFiRadioFromChannel(channel, phyKind));
    }

    [Fact]
    public void CreateConnectionInfo_HiddenNetwork_UsesTheProfileName()
    {
        var info = WiFi.CreateConnectionInfo(Connection(5180, 36, default, ssid: ""), null);

        Assert.Equal("Home-WiFi", info.Ssid);
    }

    [Fact]
    public void CreateConnectionInfo_WithoutRssi_UsesTheSignalQuality()
    {
        var info = WiFi.CreateConnectionInfo(Connection(5180, 36, default, rssi: null), null);

        Assert.Equal(-54, info.Rssi); // 92 % -> -54 dBm
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(-121)]
    public void CreateConnectionInfo_ImplausibleRssi_UsesTheSignalQuality(int rssi)
    {
        var info = WiFi.CreateConnectionInfo(Connection(5180, 36, default, rssi: rssi), null);

        Assert.Equal(-54, info.Rssi); // 92 % -> -54 dBm
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-120)]
    public void CreateConnectionInfo_PlausibleRssi_IsUsed(int rssi)
    {
        Assert.Equal(rssi, WiFi.CreateConnectionInfo(Connection(5180, 36, default, rssi: rssi), null).Rssi);
    }
}
