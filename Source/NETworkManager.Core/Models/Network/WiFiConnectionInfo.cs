namespace NETworkManager.Models.Network;

/// <summary>
///     Current connection of a Wi-Fi adapter (dashboard), read without a scan (see
///     <see cref="WiFi.GetCurrentConnection" />). A record: two reads with the same values are equal, so the widget
///     only updates its values if something changed (a selection in a value stays).
/// </summary>
public record WiFiConnectionInfo
{
    /// <summary>
    ///     Description of the adapter (e.g. "Intel(R) Wi-Fi 6E AX211 160MHz").
    /// </summary>
    public string AdapterDescription { get; init; }

    /// <summary>
    ///     SSID of the network, the profile name for a hidden network.
    /// </summary>
    public string Ssid { get; init; }

    /// <summary>
    ///     BSSID (MAC address of the access point) in the default format of the application (e.g.
    ///     <c>AA:BB:CC:DD:EE:FF</c>), like <see cref="WiFiNetworkInfo.Bssid" />.
    /// </summary>
    public string Bssid { get; init; }

    /// <summary>
    ///     Received signal strength in dBm (e.g. -54).
    /// </summary>
    public int Rssi { get; init; }

    /// <summary>
    ///     Signal quality in percent (0 = -100 dBm or less, 100 = -50 dBm or more).
    /// </summary>
    public int SignalQuality { get; init; }

    /// <summary>
    ///     Radio like 2.4 GHz, 5 GHz, etc. (<see cref="WiFiRadio.Unknown" /> if the frequency could not be read).
    /// </summary>
    public WiFiRadio Radio { get; init; }

    /// <summary>
    ///     Primary channel (e.g. 36), 0 if unknown.
    /// </summary>
    public int Channel { get; init; }

    /// <summary>
    ///     Channel number reported by the connection (live, not from the last scan), 0 if unknown. Compared with the
    ///     next read to detect a channel change of the access point (see <see cref="WiFi.CreateConnectionInfo" />).
    /// </summary>
    public int ConnectionChannelNumber { get; init; }

    /// <summary>
    ///     Frequency of the primary channel in MHz (e.g. 5180), 0 if unknown.
    /// </summary>
    public int ChannelFrequencyInMegahertz { get; init; }

    /// <summary>
    ///     Channel width in MHz (e.g. 80), 0 if unknown.
    /// </summary>
    public int ChannelBandwidth { get; init; }

    /// <summary>
    ///     Indicates if the <see cref="ChannelBandwidth" /> is estimated from the radio band and the PHY kind (not read
    ///     from the beacon of the access point).
    /// </summary>
    public bool IsChannelBandwidthEstimated { get; init; }

    /// <summary>
    ///     Time (UTC) when the band and the channel were read from the BSS list, see
    ///     <see cref="WiFi.GetCurrentConnection" />.
    /// </summary>
    public System.DateTime ChannelReadTime { get; init; }

    /// <summary>
    ///     Frequency in MHz of the old channel that the BSS list still had after the access point changed its channel
    ///     (no scan since), 0 if the BSS list was up to date. A later read of the BSS list with this frequency is still
    ///     outdated, see <see cref="WiFi.CreateConnectionInfo" />.
    /// </summary>
    public int OutdatedChannelFrequencyInMegahertz { get; init; }

    /// <summary>
    ///     Human-readable PHY kind like "802.11ax".
    /// </summary>
    public string PhyKind { get; init; }

    /// <summary>
    ///     Human-readable authentication like "WPA2 Personal (PSK)".
    /// </summary>
    public string NetworkAuthenticationType { get; init; }

    /// <summary>
    ///     Receive rate (link speed) in Mbit/s.
    /// </summary>
    public double ReceiveRate { get; init; }

    /// <summary>
    ///     Transmit rate (link speed) in Mbit/s.
    /// </summary>
    public double TransmitRate { get; init; }
}
