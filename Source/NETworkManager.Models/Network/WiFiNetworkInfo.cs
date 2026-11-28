using Windows.Devices.WiFi;

namespace NETworkManager.Models.Network;

/// <summary>
///     Class contains information about a Wi-Fi network.
/// </summary>
public class WiFiNetworkInfo
{
    #region Variables

    /// <summary>
    ///     Information's about an available Wi-Fi network.
    /// </summary>
    public WiFiAvailableNetwork AvailableNetwork { get; init; }

    /// <summary>
    ///     BSSID (MAC address of the access point) in the default format of the application (e.g.
    ///     <c>AA:BB:CC:DD:EE:FF</c>), like the MAC addresses of the other tools.
    /// </summary>
    public string Bssid { get; init; }

    /// <summary>
    ///    Radio that is used like 2.4 GHz, 5 GHz, etc.
    /// </summary>
    public WiFiRadio Radio { get; init; }

    /// <summary>
    ///    The channel center frequency in Gigahertz like 2.4 GHz, 5 GHz, etc. of the primary 20 MHz channel (where the
    ///    beacons are sent).
    /// </summary>
    public double ChannelCenterFrequencyInGigahertz { get; set; }

    /// <summary>
    ///     The channel used by the Wi-Fi network.
    /// </summary>
    public int Channel { get; set; }

    /// <summary>
    ///     The channel bandwidth in MHz (e.g. 20, 40, 80, 160). Always &gt;= 20: native value from
    ///     the BSS list when available, otherwise estimated from radio band and PHY kind.
    /// </summary>
    public int ChannelBandwidth { get; set; }

    /// <summary>
    ///     The center frequency in Gigahertz of the whole channel (<see cref="ChannelBandwidth" />), e.g. 5.21 for
    ///     80 MHz on the channels 36 - 48. The frequency of the primary channel if the bandwidth is estimated.
    /// </summary>
    public double ChannelBandwidthCenterFrequencyInGigahertz { get; set; }

    /// <summary>
    ///     Indicates if the <see cref="ChannelBandwidth" /> is estimated from the radio band and the PHY kind, because it
    ///     could not be read from the beacon of the access point.
    /// </summary>
    public bool IsChannelBandwidthEstimated { get; set; }

    /// <summary>
    ///     Indicates if the Wi-Fi network Ssid is hidden.
    /// </summary>
    public bool IsHidden { get; set; }

    /// <summary>
    ///     Indicates if the Wi-Fi network is connected to the current WiFi adapter.
    /// </summary>
    public bool IsConnected { get; set; }

    /// <summary>
    ///     Receive rate (link speed) in Mbit/s of the connection to this access point, 0 if it is not connected.
    /// </summary>
    public double ReceiveRate { get; init; }

    /// <summary>
    ///     Transmit rate (link speed) in Mbit/s of the connection to this access point, 0 if it is not connected.
    /// </summary>
    public double TransmitRate { get; init; }

    /// <summary>
    ///     Indicates if the link speed is known: connected and the rates could be read.
    /// </summary>
    public bool HasLinkSpeed => IsConnected && ReceiveRate > 0;

    /// <summary>
    /// Human-readable network authentication type.
    /// </summary>
    public string NetworkAuthenticationType { get; set; }

    /// <summary>
    /// Vendor of the Wi-Fi network like Cisco, Netgear, etc.
    /// </summary>
    public string Vendor { get; set; }

    /// <summary>
    /// Human-readable phy kind.
    /// </summary>
    public string PhyKind { get; set; }

    /// <summary>
    ///     Change since the previous scan of the same adapter (set by the view model after the scan, see
    ///     <see cref="WiFiScanComparer" />).
    /// </summary>
    public WiFiNetworkChange Change { get; set; }

    /// <summary>
    ///     The network of the previous scan if it <see cref="WiFiNetworkChange.Changed" /> (channel, channel width or
    ///     security), otherwise null.
    /// </summary>
    public WiFiNetworkInfo Previous { get; set; }
    #endregion
}