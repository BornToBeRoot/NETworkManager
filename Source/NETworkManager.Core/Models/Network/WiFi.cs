using log4net;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Devices.WiFi;
using Windows.Networking.Connectivity;
using Windows.Security.Credentials;
using NETworkManager.Models.Lookup;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Class with Wi-Fi related methods.
/// </summary>
public static class WiFi
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(WiFi));

    /// <summary>
    ///     Get all Wi-Fi adapters async with additional information from <see cref="NetworkInterface" />.
    /// </summary>
    /// <returns>
    ///     <see cref="WiFiAdapterInfo" /> with <see cref="NetworkInterface" /> and <see cref="WiFiAdapter" /> as
    ///     <see cref="List{T}" />.
    /// </returns>
    public static async Task<List<WiFiAdapterInfo>> GetAdapterAsync()
    {
        List<WiFiAdapterInfo> wifiAdapterInfos = [];

        var wifiAdapters = await WiFiAdapter.FindAllAdaptersAsync();

        if (wifiAdapters.Count <= 0)
            return wifiAdapterInfos;

        var networkInterfaces = await NetworkInterface.GetNetworkInterfacesAsync();

        foreach (var wiFiAdapter in wifiAdapters)
        {
            var wiFiAdapterId = wiFiAdapter.NetworkAdapter.NetworkAdapterId.ToString();

            var networkInterface = networkInterfaces.FirstOrDefault(x => x.Id.TrimStart('{').TrimEnd('}')
                .Equals(wiFiAdapterId, StringComparison.OrdinalIgnoreCase));

            if (networkInterface != null)
                wifiAdapterInfos.Add(new WiFiAdapterInfo
                {
                    NetworkInterfaceInfo = networkInterface,
                    WiFiAdapter = wiFiAdapter,
                    IsOperational = networkInterface.IsOperational
                });
            else
                Log.Warn($"Could not find network interface for WiFi adapter with id: {wiFiAdapterId}");
        }

        return wifiAdapterInfos;
    }

    /// <summary>
    ///     Updates <see cref="WiFiAdapterInfo.IsOperational" /> of the adapters (e.g. after connecting or
    ///     disconnecting). Reads only the operational status of the network interfaces (fast), not all
    ///     their information like <see cref="NetworkInterface.GetNetworkInterfacesAsync" />.
    /// </summary>
    /// <param name="adapters">Wi-Fi adapters to update.</param>
    public static void UpdateAdapterStates(IEnumerable<WiFiAdapterInfo> adapters)
    {
        // Optional (only the icon of the adapter selection): an error keeps the previous states instead of failing the
        // scan it is called after
        try
        {
            var states = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

            foreach (var networkInterface in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                states.TryAdd(networkInterface.Id,
                    networkInterface.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up);

            foreach (var adapter in adapters)
                if (states.TryGetValue(adapter.NetworkInterfaceInfo.Id, out var isOperational))
                    adapter.IsOperational = isOperational;
        }
        catch (Exception ex)
        {
            Log.Error("Error while reading the state of the WiFi adapters.", ex);
        }
    }

    /// <summary>
    ///     Get all available Wi-Fi networks for an adapter with additional information's.
    /// </summary>
    /// <param name="adapter">WiFi adapter as <see cref="WiFiAdapter" />.</param>
    /// <returns>A report as <see cref="WiFiNetworkScanInfo" /> including a list of <see cref="WiFiNetworkInfo" />.</returns>
    public static async Task<WiFiNetworkScanInfo> GetNetworksAsync(WiFiAdapter adapter)
    {
        // Scan network adapter async
        await adapter.ScanAsync();

        // The rest (native calls, vendor lookups) runs in the background - the caller continues on the UI thread
        // after ScanAsync
        return await Task.Run(() => CreateScanInfo(adapter));
    }

    /// <summary>
    ///     Creates the result of a scan from the network report of the adapter.
    /// </summary>
    /// <param name="adapter">WiFi adapter as <see cref="WiFiAdapter" /> after the scan.</param>
    /// <returns>A report as <see cref="WiFiNetworkScanInfo" /> including a list of <see cref="WiFiNetworkInfo" />.</returns>
    private static WiFiNetworkScanInfo CreateScanInfo(WiFiAdapter adapter)
    {
        var adapterId = adapter.NetworkAdapter.NetworkAdapterId;

        // Read once: every access returns the current report, the networks and the time must be of the same one
        var report = adapter.NetworkReport;

        // BSSID of the network this adapter is connected to (null if not connected or not read). The WinRT API does
        // not expose the channel bandwidth (and its center), so it is read from the native BSS list (wlanapi.dll)
        // and matched by BSSID below. Failures yield an empty map and we fall back to a heuristic per network.
        var (connection, channels) = WlanApi.GetBssInfo(adapterId);
        var bssid = connection?.Bssid;

        var wifiNetworkInfos = new List<WiFiNetworkInfo>();

        foreach (var availableNetwork in report.AvailableNetworks)
        {
            var channelFrequencyInGigahertz = ConvertChannelFrequencyToGigahertz(availableNetwork.ChannelCenterFrequencyInKilohertz);
            var radio = GetWiFiRadioFromChannelFrequency(channelFrequencyInGigahertz);
            var (channelBandwidth, channelBandwidthCenterFrequencyInGigahertz, isChannelBandwidthEstimated) =
                GetChannelBandwidth(channels, availableNetwork.Bssid, radio, availableNetwork.PhyKind,
                    channelFrequencyInGigahertz);

            var isConnected = availableNetwork.Bssid.Equals(bssid, StringComparison.OrdinalIgnoreCase);

            var wifiNetworkInfo = new WiFiNetworkInfo
            {
                AvailableNetwork = availableNetwork,
                Bssid = MACAddressHelper.GetDefaultFormat(availableNetwork.Bssid),
                Radio = radio,
                ChannelCenterFrequencyInGigahertz = channelFrequencyInGigahertz,
                Channel = GetChannelFromChannelFrequency(channelFrequencyInGigahertz),
                ChannelBandwidth = channelBandwidth,
                ChannelBandwidthCenterFrequencyInGigahertz = channelBandwidthCenterFrequencyInGigahertz,
                IsChannelBandwidthEstimated = isChannelBandwidthEstimated,
                IsHidden = string.IsNullOrEmpty(availableNetwork.Ssid),
                IsConnected = isConnected,
                // Link speed of the connection (only known for the connected access point)
                ReceiveRate = isConnected ? connection.ReceiveRateKbps / 1000.0 : 0,
                TransmitRate = isConnected ? connection.TransmitRateKbps / 1000.0 : 0,
                NetworkAuthenticationType = GetHumanReadableNetworkAuthenticationType(availableNetwork.SecuritySettings.NetworkAuthenticationType),
                Vendor = OUILookup.LookupByMacAddress(availableNetwork.Bssid).FirstOrDefault()?.Vendor ?? "-/-",
                PhyKind = GetHumanReadablePhyKind(availableNetwork.PhyKind)
            };

            wifiNetworkInfos.Add(wifiNetworkInfo);
        }

        return new WiFiNetworkScanInfo
        {
            WiFiNetworkInfos = wifiNetworkInfos,
            Timestamp = report.Timestamp.LocalDateTime
        };
    }

    /// <summary>
    ///     Signal strength in dBm from which a connection is rated <see cref="WiFiSignalStrength.Good" /> (-67 dBm, the
    ///     common minimum for voice and video calls).
    /// </summary>
    public const int SignalStrengthGoodThreshold = -67;

    /// <summary>
    ///     Signal strength in dBm from which a connection is rated <see cref="WiFiSignalStrength.Fair" /> (-75 dBm),
    ///     below it is <see cref="WiFiSignalStrength.Weak" />.
    /// </summary>
    public const int SignalStrengthFairThreshold = -75;

    /// <summary>
    ///     Lowest plausible signal strength in dBm (below the noise floor of WiFi adapters), see
    ///     <see cref="CreateConnectionInfo" />.
    /// </summary>
    private const int MinRssi = -120;

    /// <summary>
    ///     Highest plausible signal strength in dBm (a received signal is always below 0 dBm = 1 mW).
    /// </summary>
    private const int MaxRssi = -1;

    /// <summary>
    ///     Reads the current connection of the first connected Wi-Fi adapter without a scan (native WLAN API, fast
    ///     enough to be called every few seconds). Blocking: call it from a background thread.
    /// </summary>
    /// <param name="previous">
    ///     Result of the previous call: if the adapter is still connected to the same access point, its band and
    ///     channel are kept (the BSS list is only read again after roaming).
    /// </param>
    /// <returns>State and the connection (<c>null</c> if not <see cref="WiFiConnectionState.Connected" />).</returns>
    public static (WiFiConnectionState State, WiFiConnectionInfo Info) GetCurrentConnection(
        WiFiConnectionInfo previous = null)
    {
        // The BSS list (band, channel width) is only read again after roaming, or at most every 30 s while the access
        // point is not in it (no scan of Windows since the connection). The native BSSID is lowercase (aa:bb:...), the
        // BSSID of the info is in the default format
        var knownBssid = previous != null && (previous.ChannelFrequencyInMegahertz > 0 ||
                                              DateTime.UtcNow - previous.ChannelReadTime < ChannelReadRetryInterval)
            ? previous.Bssid?.ToLowerInvariant()
            : null;

        var (status, connection) = WlanApi.GetCurrentConnection(knownBssid, previous?.ConnectionChannelNumber ?? 0);

        if (status != WlanApi.WlanConnectionStatus.Connected)
            return (status switch
            {
                WlanApi.WlanConnectionStatus.NotConnected => WiFiConnectionState.NotConnected,
                WlanApi.WlanConnectionStatus.Connecting => WiFiConnectionState.Connecting,
                WlanApi.WlanConnectionStatus.NoInterface => WiFiConnectionState.NoAdapter,
                WlanApi.WlanConnectionStatus.AccessDenied => WiFiConnectionState.AccessDenied,
                _ => WiFiConnectionState.Error
            }, null);

        return (WiFiConnectionState.Connected, CreateConnectionInfo(connection, previous));
    }

    /// <summary>
    ///     Creates the <see cref="WiFiConnectionInfo" /> from the native values of the connection.
    /// </summary>
    /// <param name="connection">Current connection of the interface.</param>
    /// <param name="previous">Previous info, or <c>null</c>. Its band and channel are kept if the BSS list was not
    ///     read (same access point, see <see cref="WlanApi.GetCurrentConnection" />).</param>
    public static WiFiConnectionInfo CreateConnectionInfo(WlanApi.WlanCurrentConnection connection,
        WiFiConnectionInfo previous)
    {
        var attributes = connection.Attributes;
        var phyKind = (WiFiPhyKind)attributes.PhyType;
        var bssid = MACAddressHelper.GetDefaultFormat(attributes.Bssid);

        int frequencyInMegahertz;
        WiFiRadio radio;
        int channel;
        int channelBandwidth;
        bool isChannelBandwidthEstimated;
        DateTime channelReadTime;
        int outdatedFrequencyInMegahertz;

        var isSameAccessPoint = previous != null &&
                                string.Equals(previous.Bssid, bssid, StringComparison.OrdinalIgnoreCase);

        // The live channel number changed since the previous read (compared raw: a driver may number differently than
        // the channel of the frequency, e.g. the center of a wide channel)
        var hasChannelChanged = isSameAccessPoint && previous.ConnectionChannelNumber > 0 &&
                                connection.ChannelNumber > 0 &&
                                previous.ConnectionChannelNumber != connection.ChannelNumber;

        // Same access point on the same channel and the BSS list was not read: band and channel of the previous read
        if (isSameAccessPoint && !connection.IsBssListRead && !hasChannelChanged)
        {
            frequencyInMegahertz = previous.ChannelFrequencyInMegahertz;
            radio = previous.Radio;
            channel = previous.Channel;
            channelBandwidth = previous.ChannelBandwidth;
            isChannelBandwidthEstimated = previous.IsChannelBandwidthEstimated;
            channelReadTime = previous.ChannelReadTime;
            outdatedFrequencyInMegahertz = previous.OutdatedChannelFrequencyInMegahertz;
        }
        else
        {
            frequencyInMegahertz = connection.PrimaryFrequencyMHz;
            channelReadTime = DateTime.UtcNow;

            // Frequency of the old channel that an outdated BSS list (no scan since the channel change) still has: the
            // frequency before the change, or the one already found outdated by an earlier read (retry)
            var staleFrequencyInMegahertz = !isSameAccessPoint
                ? 0
                : hasChannelChanged && previous.ChannelFrequencyInMegahertz > 0
                    ? previous.ChannelFrequencyInMegahertz
                    : previous.OutdatedChannelFrequencyInMegahertz;

            // The access point changed its channel (e.g. a DFS radar switch), but the BSS list (last scan) still has
            // the old one: the live channel number, the band if unambiguous, an estimated width. The frequency stays
            // unknown, so the BSS list is read again after the retry interval, and it stays outdated as long as the
            // list has the old frequency and the live channel is neither its primary nor its center channel (some
            // drivers number the center of a wide channel, e.g. 42 for 36 with 80 MHz). Exact once Windows scanned,
            // also if only the width changed (same primary channel, new center) or the access point switched back
            var centerFrequencyInMegahertz = connection.Channel.CenterFrequencyMHz;

            // An unknown live channel (0, the query failed) can't contradict the BSS list
            var isBssListOutdated = frequencyInMegahertz > 0 && connection.ChannelNumber > 0 &&
                                    frequencyInMegahertz == staleFrequencyInMegahertz &&
                                    GetChannelFromChannelFrequency(frequencyInMegahertz / 1000.0) !=
                                    connection.ChannelNumber &&
                                    (centerFrequencyInMegahertz <= 0 ||
                                     GetChannelFromChannelFrequency(centerFrequencyInMegahertz / 1000.0) !=
                                     connection.ChannelNumber);

            outdatedFrequencyInMegahertz = isBssListOutdated ? frequencyInMegahertz : 0;

            if (isBssListOutdated)
                frequencyInMegahertz = 0;

            if (frequencyInMegahertz > 0)
            {
                radio = GetWiFiRadioFromChannelFrequency(frequencyInMegahertz / 1000.0);
                channel = GetChannelFromChannelFrequency(frequencyInMegahertz / 1000.0);

                if (channel <= 0)
                    channel = connection.ChannelNumber;
            }
            else
            {
                // Not in the BSS list: the channel number of the connection, the band if it is unambiguous
                channel = connection.ChannelNumber;
                radio = GetWiFiRadioFromChannel(channel, phyKind);
            }

            // Like the networks of the WiFi tool: from the beacon, otherwise estimated (only with a known band)
            isChannelBandwidthEstimated = isBssListOutdated || connection.Channel.BandwidthMHz <= 0;
            channelBandwidth = !isChannelBandwidthEstimated
                ? connection.Channel.BandwidthMHz
                : radio == WiFiRadio.Unknown
                    ? 0
                    : GetHeuristicChannelBandwidth(radio, phyKind);
        }

        return new WiFiConnectionInfo
        {
            AdapterDescription = connection.InterfaceDescription,
            Ssid = string.IsNullOrEmpty(attributes.Ssid) ? attributes.ProfileName : attributes.Ssid,
            Bssid = bssid,
            // Some drivers report 0 (or another value outside of the range of a WiFi signal) instead of no value
            Rssi = connection.Rssi is >= MinRssi and <= MaxRssi
                ? connection.Rssi.Value
                : ConvertSignalQualityToRssi((int)attributes.SignalQuality),
            SignalQuality = (int)attributes.SignalQuality,
            Radio = radio,
            Channel = channel,
            ChannelFrequencyInMegahertz = frequencyInMegahertz,
            ChannelBandwidth = channelBandwidth,
            IsChannelBandwidthEstimated = isChannelBandwidthEstimated,
            ChannelReadTime = channelReadTime,
            OutdatedChannelFrequencyInMegahertz = outdatedFrequencyInMegahertz,
            ConnectionChannelNumber = connection.ChannelNumber,
            PhyKind = GetHumanReadablePhyKind(phyKind),
            NetworkAuthenticationType =
                GetHumanReadableNetworkAuthenticationType(WlanApi.ToNetworkAuthenticationType(attributes.AuthAlgorithm)),
            ReceiveRate = attributes.ReceiveRateKbps / 1000.0,
            TransmitRate = attributes.TransmitRateKbps / 1000.0
        };
    }

    /// <summary>
    ///     Interval in which the BSS list is read again while the connected access point is not in it, see
    ///     <see cref="GetCurrentConnection" />.
    /// </summary>
    private static readonly TimeSpan ChannelReadRetryInterval = TimeSpan.FromSeconds(30);

    /// <summary>
    ///     Gets the band of a channel number if it is unambiguous: the 6 GHz channels (1, 5, 9, ... 233, and 2) overlap
    ///     with the 2.4 GHz and 5 GHz channel numbers, but 6 GHz needs WiFi 6E or newer (802.11ax / be).
    /// </summary>
    /// <param name="channel">Channel number, e.g. 36.</param>
    /// <param name="phyKind">WiFi standard of the connection.</param>
    /// <returns>The band, <see cref="WiFiRadio.Unknown" /> if it is ambiguous or not a channel.</returns>
    public static WiFiRadio GetWiFiRadioFromChannel(int channel, WiFiPhyKind phyKind)
    {
        var is2Dot4GHzChannel = channel is >= 1 and <= 14;
        // 32 - 144 every 4 channels, 149 - 177 every 4 channels (UNII-3 / UNII-4)
        var is5GHzChannel = channel is >= 32 and <= 144 && channel % 4 == 0 ||
                            channel is >= 149 and <= 177 && (channel - 149) % 4 == 0;
        var is6GHzChannel = channel == 2 || (channel is >= 1 and <= 233 && (channel - 1) % 4 == 0);

        if (is6GHzChannel && phyKind is WiFiPhyKind.HE or WiFiPhyKind.Eht or WiFiPhyKind.Unknown)
            return is2Dot4GHzChannel || is5GHzChannel ? WiFiRadio.Unknown : WiFiRadio.GHz6;

        if (is2Dot4GHzChannel)
            return WiFiRadio.GHz2dot4;

        return is5GHzChannel ? WiFiRadio.GHz5 : WiFiRadio.Unknown;
    }

    /// <summary>
    ///     Rates the signal strength of a connection.
    /// </summary>
    /// <param name="rssi">Signal strength in dBm (e.g. -54).</param>
    /// <returns>Good from -67 dBm, fair from -75 dBm, weak below.</returns>
    public static WiFiSignalStrength GetSignalStrength(int rssi)
    {
        return rssi switch
        {
            >= SignalStrengthGoodThreshold => WiFiSignalStrength.Good,
            >= SignalStrengthFairThreshold => WiFiSignalStrength.Fair,
            _ => WiFiSignalStrength.Weak
        };
    }

    /// <summary>
    ///     Converts the signal quality of Windows to dBm (linear between -100 dBm = 0 % and -50 dBm = 100 %), used if
    ///     the RSSI could not be read.
    /// </summary>
    /// <param name="signalQuality">Signal quality in percent (0 - 100).</param>
    /// <returns>Signal strength in dBm (-100 to -50).</returns>
    public static int ConvertSignalQualityToRssi(int signalQuality)
    {
        return Math.Clamp(signalQuality, 0, 100) / 2 - 100;
    }

    /// <summary>
    ///     Connect to a Wi-Fi network with Pre-shared key, EAP or no security.
    /// </summary>
    /// <param name="adapter">Wi-Fi adapter which should be used for the connection.</param>
    /// <param name="network">Wi-Fi network to connect to.</param>
    /// <param name="reconnectionKind">Reconnection type to automatically or manuel reconnect.</param>
    /// <param name="credential">Credentials for EAP or PSK. Empty for open networks.</param>
    /// <param name="ssid">SSID for hidden networks.</param>
    /// <returns></returns>
    public static async Task<WiFiConnectionStatus> ConnectAsync(WiFiAdapter adapter, WiFiAvailableNetwork network,
        WiFiReconnectionKind reconnectionKind, PasswordCredential credential, string ssid = null)
    {
        WiFiConnectionResult connectionResult;

        if (string.IsNullOrEmpty(ssid))
            connectionResult = await adapter.ConnectAsync(network, reconnectionKind, credential);
        else
            connectionResult = await adapter.ConnectAsync(network, reconnectionKind, credential, ssid);

        return GetConnectionStatus(adapter, connectionResult);
    }

    /// <summary>
    ///     Connect to a Wi-Fi network with WPS push button.
    /// </summary>
    /// <param name="adapter">Wi-Fi adapter which should be used for the connection.</param>
    /// <param name="network">Wi-Fi network to connect to.</param>
    /// <param name="reconnectionKind">Reconnection type to automatically or manuel reconnect.</param>
    /// <returns></returns>
    public static async Task<WiFiConnectionStatus> ConnectWpsAsync(WiFiAdapter adapter, WiFiAvailableNetwork network,
        WiFiReconnectionKind reconnectionKind)
    {
        var connectionResult = await adapter.ConnectAsync(network, reconnectionKind, null,
            string.Empty, WiFiConnectionMethod.WpsPushButton);

        return GetConnectionStatus(adapter, connectionResult);
    }

    /// <summary>
    ///     Gets the status of a connection attempt. After a timeout the adapter is disconnected.
    /// </summary>
    /// <param name="adapter">Wi-Fi adapter which was used for the connection.</param>
    /// <param name="connectionResult">Result of the connection attempt.</param>
    /// <returns>Status of the connection.</returns>
    private static WiFiConnectionStatus GetConnectionStatus(WiFiAdapter adapter, WiFiConnectionResult connectionResult)
    {
        // Wrong password may cause connection to timeout.
        // Disconnect any network from the adapter to return it to a non-busy state.
        if (connectionResult.ConnectionStatus == WiFiConnectionStatus.Timeout)
            Disconnect(adapter);

        return connectionResult.ConnectionStatus;
    }

    /// <summary>
    ///     Disconnect the Wi-Fi adapter from the current Wi-Fi network.
    /// </summary>
    /// <param name="adapter">Wi-Fi adapter from which the Wi-Fi network should be disconnected.</param>
    public static void Disconnect(WiFiAdapter adapter)
    {
        adapter.Disconnect();
    }

    /// <summary>
    ///     Get the connect mode of a Wi-Fi network like Open, Eap (WPA2-Enterprise)
    ///     or Psk (WPA2-Personal).
    /// </summary>
    /// <param name="network">Wi-Fi network as <see cref="WiFiAvailableNetwork" />.</param>
    /// <returns>Connect mode as <see cref="WiFiConnectMode" />.</returns>
    public static WiFiConnectMode GetConnectMode(WiFiAvailableNetwork network)
    {
        return GetConnectMode(network.SecuritySettings.NetworkAuthenticationType,
            network.SecuritySettings.NetworkEncryptionType);
    }

    /// <summary>
    ///     Get the connect mode from the authentication and encryption type of a Wi-Fi network.
    /// </summary>
    /// <param name="authenticationType">Authentication type of the network.</param>
    /// <param name="encryptionType">Encryption type of the network.</param>
    /// <returns>Connect mode as <see cref="WiFiConnectMode" />.</returns>
    public static WiFiConnectMode GetConnectMode(NetworkAuthenticationType authenticationType,
        NetworkEncryptionType encryptionType)
    {
        // Enterprise (WPA, WPA2, WPA3)
        if (authenticationType is NetworkAuthenticationType.Rsna or NetworkAuthenticationType.Wpa
            or NetworkAuthenticationType.Wpa3Enterprise or NetworkAuthenticationType.Wpa3Enterprise192Bits)
            return WiFiConnectMode.Eap;

        // Open (no encryption), also OWE (Enhanced Open: encrypted, but without a password). Not Open80211 with WEP:
        // the authentication is open, but the WEP key is needed (Pre-Shared-Key)
        if (authenticationType == NetworkAuthenticationType.Owe || encryptionType == NetworkEncryptionType.None)
            return WiFiConnectMode.Open;

        // Pre-Shared-Key (WEP, WPA, WPA2, WPA3 SAE)
        return WiFiConnectMode.Psk;
    }

    /// <summary>
    ///     Check if WPS is available for a Wi-Fi network.
    /// </summary>
    /// <param name="adapter">WiFi adapter as <see cref="WiFiAdapter" />.</param>
    /// <param name="network">WiFi network as <see cref="WiFiAvailableNetwork" />.</param>
    /// <returns>Ture if WPS is available.</returns>
    public static async Task<bool> IsWpsAvailable(WiFiAdapter adapter, WiFiAvailableNetwork network)
    {
        var result = await adapter.GetWpsConfigurationAsync(network);

        return result.SupportedWpsKinds.Contains(WiFiWpsKind.PushButton);
    }

    /// <summary>
    ///     Get the Wi-Fi channel from channel frequency.
    /// </summary>
    /// <param name="gigahertz">Input like 2.422 or 5.240.</param>
    /// <returns>Wi-Fi channel like 3 or 48, -1 if the frequency is not a channel.</returns>
    public static int GetChannelFromChannelFrequency(double gigahertz)
    {
        // Convert to integer MHz to avoid floating-point precision issues from the
        // kilohertz / 1_000_000.0 conversion in ConvertChannelFrequencyToGigahertz.
        var mhz = (int)Math.Round(gigahertz * 1000);

        // 2.4 GHz: channels 1-13 follow f = 2407 + ch×5 MHz; channel 14 is at 2484 MHz
        if (mhz is >= 2412 and <= 2472)
            return (mhz - 2407) / 5;
        if (mhz == 2484)
            return 14;

        // 5 GHz: channels 32-177 follow f = 5000 + ch×5 MHz (169-177 = UNII-4)
        if (mhz is >= 5160 and <= 5885)
            return (mhz - 5000) / 5;

        // 6 GHz: channel 2 is at 5935 MHz, channels 1-233 follow f = 5950 + ch×5 MHz
        if (mhz == 5935)
            return 2;

        if (mhz is >= 5955 and <= 7115)
            return (mhz - 5950) / 5;

        return -1;
    }

    /// <summary>
    ///     Get the frequency of a Wi-Fi channel (the inverse of <see cref="GetChannelFromChannelFrequency" />).
    /// </summary>
    /// <param name="channel">Channel like 3 or 48.</param>
    /// <param name="radio">Band of the channel (the channel numbers of the bands overlap).</param>
    /// <returns>Frequency in MHz like 2422 or 5240.</returns>
    public static int GetFrequencyFromChannel(int channel, WiFiRadio radio)
    {
        return radio switch
        {
            // Channel 14 is at 2484 MHz and does not follow the ch×5 + 2407 spacing
            WiFiRadio.GHz2dot4 => channel == 14 ? 2484 : 2407 + channel * 5,
            WiFiRadio.GHz5 => 5000 + channel * 5,
            // Channel 2 is at 5935 MHz, below channel 1 (5955 MHz)
            WiFiRadio.GHz6 => channel == 2 ? 5935 : 5950 + channel * 5,
            _ => 0
        };
    }

    /// <summary>
    ///     Convert the channel frequency to gigahertz.
    /// </summary>
    /// <param name="kilohertz">Frequency in kilohertz like 2422000 or 5240000.</param>
    /// <returns>Frequency in gigahertz like 2.422 or 5.240.</returns>
    private static double ConvertChannelFrequencyToGigahertz(int kilohertz)
    {
        return Convert.ToDouble(kilohertz) / 1000 / 1000;
    }

    /// <summary>
    ///    Get the Wi-Fi radio like 2.4 GHz, 5 GHz, etc. from the channel frequency.
    /// </summary>
    /// <param name="gigahertz">Frequency in gigahertz like 2.412 or 5.180.</param>
    /// <returns>Radio like 2.4 GHz, 5 GHz, etc. as <see cref="WiFiRadio" />.</returns>
    public static WiFiRadio GetWiFiRadioFromChannelFrequency(double gigahertz)
    {
        return gigahertz switch
        {
            >= 2.412 and <= 2.484 => WiFiRadio.GHz2dot4,
            >= 5.160 and <= 5.885 => WiFiRadio.GHz5,
            >= 5.925 and <= 7.125 => WiFiRadio.GHz6,
            _ => WiFiRadio.Unknown
        };
    }

    /// <summary>
    ///     Determines the channel bandwidth (MHz) and its center frequency (GHz) for a network. Prefers
    ///     the values parsed from the native BSS list (<see cref="WlanApi" />); if unavailable, falls back
    ///     to a heuristic based on the radio band and PHY kind (centered on the primary channel, marked as estimated).
    /// </summary>
    private static (int Bandwidth, double CenterFrequencyInGigahertz, bool IsEstimated) GetChannelBandwidth(
        IReadOnlyDictionary<string, WlanApi.WlanBssChannel> channels, string networkBssid, WiFiRadio radio,
        WiFiPhyKind phyKind, double primaryFrequencyInGigahertz)
    {
        if (!string.IsNullOrEmpty(networkBssid) && channels.TryGetValue(networkBssid, out var channel) &&
            channel.BandwidthMHz > 0 && channel.CenterFrequencyMHz > 0)
            return (channel.BandwidthMHz, channel.CenterFrequencyMHz / 1000.0, false);

        return (GetHeuristicChannelBandwidth(radio, phyKind), primaryFrequencyInGigahertz, true);
    }

    /// <summary>
    ///     Estimates the channel bandwidth (MHz) from the radio band and PHY kind when the exact
    ///     value could not be read from the BSS list. 2.4 GHz is always 20 MHz: 40 MHz is supported since
    ///     802.11n, but rarely used (only 3 channels without overlap).
    /// </summary>
    private static int GetHeuristicChannelBandwidth(WiFiRadio radio, WiFiPhyKind phyKind)
    {
        return radio switch
        {
            WiFiRadio.GHz2dot4 => 20,
            WiFiRadio.GHz5 => phyKind switch
            {
                WiFiPhyKind.Vht or WiFiPhyKind.HE or WiFiPhyKind.Eht => 80,
                WiFiPhyKind.HT => 40,
                _ => 20
            },
            WiFiRadio.GHz6 => phyKind is WiFiPhyKind.HE or WiFiPhyKind.Eht ? 160 : 20,
            _ => 20
        };
    }

    /// <summary>
    ///     Get the human-readable network authentication type.
    /// </summary>
    /// <param name="networkAuthenticationType">Wi-Fi network authentication type as <see cref="NetworkAuthenticationType" />.</param>
    /// <returns>Human-readable authentication type as string like "Open" or "WPA2 Enterprise".</returns>
    public static string GetHumanReadableNetworkAuthenticationType(NetworkAuthenticationType networkAuthenticationType)
    {
        return networkAuthenticationType switch
        {
            // No value like an unknown vendor ("Unknown" is not translated in the model)
            NetworkAuthenticationType.None or NetworkAuthenticationType.Unknown => "-/-",
            NetworkAuthenticationType.Open80211 => "Open",
            NetworkAuthenticationType.SharedKey80211 => "WEP",
            NetworkAuthenticationType.Wpa => "WPA Enterprise",
            NetworkAuthenticationType.WpaPsk => "WPA PSK",
            NetworkAuthenticationType.WpaNone => "WPA None",
            NetworkAuthenticationType.Rsna => "WPA2 Enterprise",
            NetworkAuthenticationType.RsnaPsk => "WPA2 Personal (PSK)",
            NetworkAuthenticationType.Ihv => "IHV",
            NetworkAuthenticationType.Wpa3Enterprise192Bits => "WPA3 Enterprise (192-bit)", // Same as Wpa3
            NetworkAuthenticationType.Wpa3Sae => "WPA3 Personal (SAE)",
            NetworkAuthenticationType.Owe => "OWE",
            NetworkAuthenticationType.Wpa3Enterprise => "WPA3 Enterprise",
            _ => "-/-"
        };
    }

    /// <summary>
    ///     Get the human-readable network phy kind.
    /// </summary>
    /// <param name="phyKind">Wi-Fi network phy kind as <see cref="WiFiPhyKind" />.</param>
    /// <returns>Human-readable phy kind as string like "802.11g" or "802.11ax".</returns>
    public static string GetHumanReadablePhyKind(WiFiPhyKind phyKind)
    {
        return phyKind switch
        {
            WiFiPhyKind.Unknown => "-/-",
            WiFiPhyKind.Dsss or WiFiPhyKind.Fhss => "802.11",
            WiFiPhyKind.Ofdm => "802.11a",
            WiFiPhyKind.Hrdsss => "802.11b",
            WiFiPhyKind.Erp => "802.11g",
            WiFiPhyKind.HT => "802.11n",
            WiFiPhyKind.Vht => "802.11ac",
            WiFiPhyKind.Dmg => "802.11ad",
            WiFiPhyKind.HE => "802.11ax",
            WiFiPhyKind.Eht => "802.11be",
            _ => "-/-"
        };
    }
}