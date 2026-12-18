using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Windows.Networking.Connectivity;
using log4net;

namespace NETworkManager.Models.Network;

/// <summary>
///     Native Wi-Fi (<c>wlanapi.dll</c>) interop used to determine the channel bandwidth
///     (20 / 40 / 80 / 160 / 320 MHz) and its center frequency of nearby access points, and to read the current
///     connection of a Wi-Fi interface without a scan (see <see cref="GetCurrentConnection" />).
///     <para>
///     The Windows Runtime Wi-Fi API (<see cref="Windows.Devices.WiFi.WiFiAvailableNetwork" />) does
///     not expose the channel width, its frequency is the one of the primary 20 MHz channel (where
///     the beacons are sent). The native BSS list (<c>WlanGetNetworkBssList</c>) however returns the
///     raw 802.11 information elements (IEs) of each beacon / probe response. The width and the
///     center of the whole channel are parsed from the HT-Operation (802.11n), VHT-Operation
///     (802.11ac), HE-Operation (802.11ax / 6 GHz) and EHT-Operation (802.11be) elements.
///     </para>
///     All calls are wrapped in try/catch; on any failure an empty result is returned so the caller
///     can fall back to a heuristic (see <see cref="WiFi" />).
/// </summary>
public static class WlanApi
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(WlanApi));

    private const uint WlanApiVersion2 = 0x00000002;
    private const uint ErrorSuccess = 0;

    // The caller has no access to the Wi-Fi interface, e.g. the location permission is not granted (Windows 11 24H2+).
    private const uint ErrorAccessDenied = 5;

    // The interface is not in the state for the query, e.g. it disconnected since it was enumerated.
    private const uint ErrorInvalidState = 5023;

    // The service has not been started (WLAN AutoConfig).
    private const uint ErrorServiceNotActive = 1062;

    // A device attached to the system is not functioning (used for an unexpected exception).
    private const uint ErrorGenFailure = 31;

    // WLAN_INTERFACE_STATE wlan_interface_state_connected.
    private const uint WlanInterfaceStateConnected = 1;

    // WLAN_INTERFACE_STATE wlan_interface_state_associating (5), _discovering (6) and _authenticating (7): the
    // interface (re)connects, e.g. while it roams to another access point.
    private const uint WlanInterfaceStateAssociating = 5;
    private const uint WlanInterfaceStateAuthenticating = 7;

    // WLAN_INTF_OPCODE wlan_intf_opcode_current_connection: WLAN_CONNECTION_ATTRIBUTES of the interface.
    private const uint WlanIntfOpcodeCurrentConnection = 7;

    // WLAN_INTF_OPCODE wlan_intf_opcode_channel_number: channel of the current connection (ULONG).
    private const uint WlanIntfOpcodeChannelNumber = 8;

    // WLAN_INTF_OPCODE wlan_intf_opcode_rssi: received signal strength of the current connection in dBm (LONG).
    private const uint WlanIntfOpcodeRssi = 0x10000102;

    // Offsets in WLAN_CONNECTION_ATTRIBUTES (no pointers, the same on x64 and ARM64): isState (4), wlanConnectionMode
    // (4), strProfileName (WCHAR[256] = 512), then WLAN_ASSOCIATION_ATTRIBUTES: dot11Ssid (4 + 32), dot11BssType (4),
    // dot11Bssid (6 + 2 padding), dot11PhyType (4), uDot11PhyIndex (4), wlanSignalQuality (4), ulRxRate (4),
    // ulTxRate (4), then WLAN_SECURITY_ATTRIBUTES: bSecurityEnabled (4), bOneXEnabled (4), dot11AuthAlgorithm (4),
    // dot11CipherAlgorithm (4).
    private const int ConnectionAttributesProfileNameOffset = 8;
    private const int ConnectionAttributesSsidOffset = 4 + 4 + 512;
    private const int ConnectionAttributesBssidOffset = ConnectionAttributesSsidOffset + 36 + 4;
    private const int ConnectionAttributesPhyTypeOffset = ConnectionAttributesBssidOffset + 8;
    private const int ConnectionAttributesSignalQualityOffset = ConnectionAttributesPhyTypeOffset + 8;
    private const int ConnectionAttributesRxRateOffset = ConnectionAttributesSignalQualityOffset + 4;
    private const int ConnectionAttributesTxRateOffset = ConnectionAttributesRxRateOffset + 4;
    private const int ConnectionAttributesAuthAlgorithmOffset = ConnectionAttributesTxRateOffset + 4 + 8;

    /// <summary>
    ///     Size of <c>WLAN_CONNECTION_ATTRIBUTES</c> in bytes.
    /// </summary>
    public const int ConnectionAttributesSize = ConnectionAttributesAuthAlgorithmOffset + 8;

    // 802.11 information element identifiers.
    private const byte EidHtOperation = 61;
    private const byte EidVhtOperation = 192;
    private const byte EidExtension = 255;
    private const byte ExtEidHeOperation = 36;
    private const byte ExtEidEhtOperation = 106;

    /// <summary>
    ///     Channel of an access point parsed from its information elements.
    /// </summary>
    /// <param name="BandwidthMHz">Channel width in MHz (20, 40, 80, 160, 320), 0 if unknown.</param>
    /// <param name="CenterFrequencyMHz">
    ///     Center frequency of the whole channel in MHz (e.g. 5210 for 80 MHz on the channels 36 - 48), 0 if unknown.
    /// </param>
    public readonly record struct WlanBssChannel(int BandwidthMHz, int CenterFrequencyMHz);

    /// <summary>
    ///     Values of the native <c>WLAN_CONNECTION_ATTRIBUTES</c> of a connected interface.
    /// </summary>
    /// <param name="ProfileName">Name of the profile (usually the SSID).</param>
    /// <param name="Ssid">SSID (UTF-8), empty for a hidden network.</param>
    /// <param name="Bssid">BSSID of the access point (lowercase, colon-separated).</param>
    /// <param name="PhyType"><c>DOT11_PHY_TYPE</c>, the same values as <see cref="Windows.Devices.WiFi.WiFiPhyKind" />.</param>
    /// <param name="SignalQuality">Signal quality in percent (0 = -100 dBm or less, 100 = -50 dBm or more).</param>
    /// <param name="ReceiveRateKbps">Receive rate in kbit/s.</param>
    /// <param name="TransmitRateKbps">Transmit rate in kbit/s.</param>
    /// <param name="AuthAlgorithm"><c>DOT11_AUTH_ALGORITHM</c>, see <see cref="ToNetworkAuthenticationType" />.</param>
    public sealed record WlanConnectionAttributes(string ProfileName, string Ssid, string Bssid, uint PhyType,
        uint SignalQuality, uint ReceiveRateKbps, uint TransmitRateKbps, uint AuthAlgorithm);

    /// <summary>
    ///     Current connection of a Wi-Fi interface, see <see cref="GetCurrentConnection" />.
    /// </summary>
    /// <param name="InterfaceGuid">GUID of the interface.</param>
    /// <param name="InterfaceDescription">Description of the interface (adapter name).</param>
    /// <param name="Attributes">Values of the connection.</param>
    /// <param name="Rssi">Received signal strength in dBm, <c>null</c> if it could not be read.</param>
    /// <param name="PrimaryFrequencyMHz">Frequency of the primary channel in MHz (from the BSS list), 0 if unknown.</param>
    /// <param name="ChannelNumber">Channel number of the connection, 0 if unknown.</param>
    /// <param name="Channel">Width and center of the channel, width 0 if unknown.</param>
    /// <param name="IsBssListRead">The BSS list was read (another access point than the known one): a frequency of 0
    ///     means that the access point is not in it (no scan of Windows since the connection).</param>
    public sealed record WlanCurrentConnection(Guid InterfaceGuid, string InterfaceDescription,
        WlanConnectionAttributes Attributes, int? Rssi, int PrimaryFrequencyMHz, int ChannelNumber,
        WlanBssChannel Channel, bool IsBssListRead);

    /// <summary>
    ///     Result of <see cref="GetCurrentConnection" />.
    /// </summary>
    public enum WlanConnectionStatus
    {
        /// <summary>
        ///     A Wi-Fi interface is connected.
        /// </summary>
        Connected,

        /// <summary>
        ///     There are Wi-Fi interfaces, but none is connected.
        /// </summary>
        NotConnected,

        /// <summary>
        ///     No interface is connected, but one is (re)connecting (associating, discovering, authenticating), e.g.
        ///     while it roams to another access point.
        /// </summary>
        Connecting,

        /// <summary>
        ///     There is no Wi-Fi interface (or the WLAN service is not running).
        /// </summary>
        NoInterface,

        /// <summary>
        ///     The access is denied (location permission, Windows 11 24H2+).
        /// </summary>
        AccessDenied,

        /// <summary>
        ///     Unexpected error (logged).
        /// </summary>
        Error
    }

    private enum DOT11_BSS_TYPE
    {
        // ReSharper disable UnusedMember.Local
        Infrastructure = 1,
        Independent = 2,
        Any = 3
        // ReSharper restore UnusedMember.Local
    }

    [DllImport("wlanapi.dll")]
    private static extern uint WlanOpenHandle(uint dwClientVersion, IntPtr pReserved,
        out uint pdwNegotiatedVersion, out IntPtr phClientHandle);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanCloseHandle(IntPtr hClientHandle, IntPtr pReserved);

    [DllImport("wlanapi.dll")]
    private static extern void WlanFreeMemory(IntPtr pMemory);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanGetNetworkBssList(IntPtr hClientHandle, ref Guid pInterfaceGuid,
        IntPtr pDot11Ssid, DOT11_BSS_TYPE dot11BssType, [MarshalAs(UnmanagedType.Bool)] bool bSecurityEnabled,
        IntPtr pReserved, out IntPtr ppWlanBssList);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanQueryInterface(IntPtr hClientHandle, ref Guid pInterfaceGuid, uint opCode,
        IntPtr pReserved, out uint pdwDataSize, out IntPtr ppData, IntPtr pWlanOpcodeValueType);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanEnumInterfaces(IntPtr hClientHandle, IntPtr pReserved,
        out IntPtr ppInterfaceList);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WLAN_INTERFACE_INFO
    {
        public Guid InterfaceGuid;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string strInterfaceDescription;

        public uint isState;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DOT11_SSID
    {
        public uint uSSIDLength;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] ucSSID;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WLAN_RATE_SET
    {
        public uint uRateSetLength;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 126)]
        public ushort[] usRateSet;
    }

    /// <summary>
    ///     Mirror of the native <c>WLAN_BSS_ENTRY</c> structure. Only <see cref="dot11Bssid" />,
    ///     <see cref="ulIeOffset" /> and <see cref="ulIeSize" /> are used; the remaining fields are
    ///     required so the layout (and therefore <see cref="Marshal.SizeOf{T}()" />) matches the
    ///     native struct exactly.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct WLAN_BSS_ENTRY
    {
        public DOT11_SSID dot11Ssid;
        public uint uPhyId;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)]
        public byte[] dot11Bssid;

        public uint dot11BssType;
        public uint dot11BssPhyType;
        public int lRssi;
        public uint uLinkQuality;

        // Native type is BOOLEAN (1 byte), not BOOL (4 bytes).
        [MarshalAs(UnmanagedType.U1)]
        public bool bInRegDomain;

        public ushort usBeaconPeriod;
        public ulong ullTimestamp;
        public ulong ullHostTimestamp;
        public ushort usCapabilityInformation;
        public uint ulChCenterFrequency;
        public WLAN_RATE_SET wlanRateSet;
        public uint ulIeOffset;
        public uint ulIeSize;
    }

    /// <summary>
    ///     Reads the connection (BSSID, link speed) of the connected access point and the channels (width and center)
    ///     of all access points visible to the given Wi-Fi interface, with one client handle.
    /// </summary>
    /// <param name="interfaceGuid">GUID of the Wi-Fi interface (<c>NetworkAdapter.NetworkAdapterId</c>).</param>
    /// <returns>
    ///     The connection of the interface (its BSSID is lowercase, colon-separated, e.g. <c>aa:bb:cc:dd:ee:ff</c>; null
    ///     if not connected or not read) and a (possibly empty) map of BSSID to its channel. BSSIDs whose width could
    ///     not be parsed are omitted.
    /// </returns>
    public static (WlanConnectionAttributes Connection, Dictionary<string, WlanBssChannel> Channels) GetBssInfo(
        Guid interfaceGuid)
    {
        var channels = new Dictionary<string, WlanBssChannel>(StringComparer.OrdinalIgnoreCase);
        WlanConnectionAttributes connection = null;

        var clientHandle = IntPtr.Zero;

        try
        {
            var ret = WlanOpenHandle(WlanApiVersion2, IntPtr.Zero, out _, out clientHandle);

            if (ret != ErrorSuccess)
            {
                Log.Warn($"WlanOpenHandle failed with error code {ret}.");
                return (null, channels);
            }

            connection = GetConnection(clientHandle, interfaceGuid);

            // The WinRT NetworkAdapterId normally matches the native WLAN interface GUID. If it does
            // not (driver/OS specifics), fall back to enumerating all WLAN interfaces and merging
            // their BSS lists (matching is done by BSSID, so mixing interfaces is harmless).
            if (!TryQueryBssList(clientHandle, interfaceGuid, channels))
                foreach (var info in EnumerateInterfaces(clientHandle, out _))
                    TryQueryBssList(clientHandle, info.InterfaceGuid, channels);
        }
        catch (Exception ex)
        {
            Log.Error("Error while reading the Wi-Fi BSS list via wlanapi.dll.", ex);
        }
        finally
        {
            if (clientHandle != IntPtr.Zero)
                WlanCloseHandle(clientHandle, IntPtr.Zero);
        }

        return (connection, channels);
    }

    /// <summary>
    ///     Returns the connection (BSSID, link speed) of the given Wi-Fi interface.
    /// </summary>
    /// <param name="clientHandle">Open client handle.</param>
    /// <param name="interfaceGuid">GUID of the Wi-Fi interface.</param>
    /// <returns>The connection, or null if the interface is not connected or it could not be read.</returns>
    private static WlanConnectionAttributes GetConnection(IntPtr clientHandle, Guid interfaceGuid)
    {
        try
        {
            // Fails if the interface is not connected
            return QueryConnectionAttributes(clientHandle, interfaceGuid, out _);
        }
        catch (Exception ex)
        {
            // Optional (marks the connected network): the BSS list is still read
            Log.Error("Error while reading the connected Wi-Fi network via wlanapi.dll.", ex);

            return null;
        }
    }

    /// <summary>
    ///     Reads the current connection of the first connected Wi-Fi interface: the connection attributes, the signal
    ///     strength and the channel, without a scan (fast enough to be called every few seconds).
    /// </summary>
    /// <param name="knownBssid">
    ///     BSSID of the previous call: if the interface is still connected to this access point, the BSS list is not
    ///     read again (<see cref="WlanCurrentConnection.PrimaryFrequencyMHz" /> and
    ///     <see cref="WlanCurrentConnection.Channel" /> are 0 / default, the caller keeps its values).
    /// </param>
    /// <param name="knownChannel">
    ///     Channel of the previous call: the BSS list is read again if the access point changed its channel (e.g. a DFS
    ///     radar switch, same BSSID). 0 if unknown.
    /// </param>
    /// <returns>Status and the connection (<c>null</c> if not <see cref="WlanConnectionStatus.Connected" />).</returns>
    public static (WlanConnectionStatus Status, WlanCurrentConnection Connection) GetCurrentConnection(
        string knownBssid = null, int knownChannel = 0)
    {
        var clientHandle = IntPtr.Zero;

        try
        {
            var ret = WlanOpenHandle(WlanApiVersion2, IntPtr.Zero, out _, out clientHandle);

            switch (ret)
            {
                case ErrorSuccess:
                    break;
                // The WLAN AutoConfig service is not running (e.g. a desktop computer without a Wi-Fi adapter)
                case ErrorServiceNotActive:
                    return (WlanConnectionStatus.NoInterface, null);
                case ErrorAccessDenied:
                    return (WlanConnectionStatus.AccessDenied, null);
                default:
                    LogConnectionError($"WlanOpenHandle failed with error code {ret}.");
                    return (WlanConnectionStatus.Error, null);
            }

            var interfaces = EnumerateInterfaces(clientHandle, out var enumerateError);

            // Only "no interface" if the enumeration worked
            switch (enumerateError)
            {
                case ErrorAccessDenied:
                    return (WlanConnectionStatus.AccessDenied, null);
                case not ErrorSuccess:
                    LogConnectionError($"WlanEnumInterfaces failed with error code {enumerateError}.");
                    return (WlanConnectionStatus.Error, null);
            }

            if (interfaces.Count == 0)
                return (WlanConnectionStatus.NoInterface, null);

            var accessDenied = false;
            var failed = false;

            foreach (var info in interfaces.Where(x => x.State == WlanInterfaceStateConnected))
            {
                try
                {
                    var attributes = QueryConnectionAttributes(clientHandle, info.InterfaceGuid, out var error);

                    if (attributes == null)
                    {
                        switch (error)
                        {
                            case ErrorAccessDenied:
                                accessDenied = true;
                                break;
                            // Disconnected meanwhile
                            case ErrorInvalidState:
                                break;
                            // Another error, or the structure is too small (ErrorSuccess): not "not connected"
                            default:
                                failed = true;
                                LogConnectionError($"Reading the connection of the Wi-Fi interface " +
                                                   $"{info.InterfaceGuid} failed with error code {error}.");
                                break;
                        }

                        continue;
                    }

                    var rssi = QueryInt32(clientHandle, info.InterfaceGuid, WlanIntfOpcodeRssi);
                    var channelNumber =
                        QueryInt32(clientHandle, info.InterfaceGuid, WlanIntfOpcodeChannelNumber) ?? 0;

                    var primaryFrequencyMHz = 0;
                    WlanBssChannel channel = default;

                    // Another access point, or the same one on another channel
                    var isBssListRead =
                        !string.Equals(attributes.Bssid, knownBssid, StringComparison.OrdinalIgnoreCase) ||
                        (channelNumber > 0 && knownChannel > 0 && channelNumber != knownChannel);

                    if (isBssListRead)
                        TryGetBssChannel(clientHandle, info.InterfaceGuid, attributes.Bssid, out primaryFrequencyMHz,
                            out channel);

                    _lastConnectionError = null;

                    return (WlanConnectionStatus.Connected,
                        new WlanCurrentConnection(info.InterfaceGuid, info.Description, attributes, rssi,
                            primaryFrequencyMHz, channelNumber, channel, isBssListRead));
                }
                catch (Exception ex)
                {
                    // Another connected interface can still be shown
                    failed = true;
                    LogConnectionError($"Error while reading the connection of the Wi-Fi interface {info.InterfaceGuid}.",
                        ex);
                }
            }

            if (accessDenied)
                return (WlanConnectionStatus.AccessDenied, null);

            if (failed)
                return (WlanConnectionStatus.Error, null);

            return (interfaces.Any(x => x.State is >= WlanInterfaceStateAssociating and <= WlanInterfaceStateAuthenticating)
                ? WlanConnectionStatus.Connecting
                : WlanConnectionStatus.NotConnected, null);
        }
        catch (DllNotFoundException)
        {
            // Windows Server without the Wireless LAN Service feature: no Wi-Fi
            return (WlanConnectionStatus.NoInterface, null);
        }
        catch (Exception ex)
        {
            LogConnectionError("Error while reading the current Wi-Fi connection via wlanapi.dll.", ex);

            return (WlanConnectionStatus.Error, null);
        }
        finally
        {
            if (clientHandle != IntPtr.Zero)
                WlanCloseHandle(clientHandle, IntPtr.Zero);
        }
    }

    /// <summary>
    ///     Last error of <see cref="GetCurrentConnection" /> that was logged (<c>null</c> after a connection was read).
    ///     Best effort without a lock: only the dashboard calls it every few seconds, two calls at the same time (the
    ///     widget stopped and started again during a read) may log an error twice.
    /// </summary>
    private static string _lastConnectionError;

    /// <summary>
    ///     Logs an error of <see cref="GetCurrentConnection" /> once: it is called every few seconds (dashboard), the
    ///     same error again is not logged until a connection was read.
    /// </summary>
    private static void LogConnectionError(string message, Exception ex = null)
    {
        var key = ex == null ? message : $"{message} {ex.GetType().FullName}: {ex.Message}";

        if (key == _lastConnectionError)
            return;

        _lastConnectionError = key;

        if (ex == null)
            Log.Warn(message);
        else
            Log.Error(message, ex);
    }

    /// <summary>
    ///     Queries the <c>WLAN_CONNECTION_ATTRIBUTES</c> of an interface.
    /// </summary>
    /// <param name="clientHandle">Open client handle.</param>
    /// <param name="interfaceGuid">GUID of the Wi-Fi interface.</param>
    /// <param name="error">Error code of the query (e.g. <c>ERROR_INVALID_STATE</c> if not connected).</param>
    /// <returns>The attributes, <c>null</c> if the interface is not connected or they could not be read.</returns>
    private static WlanConnectionAttributes QueryConnectionAttributes(IntPtr clientHandle, Guid interfaceGuid,
        out uint error)
    {
        var dataPtr = IntPtr.Zero;

        try
        {
            var guid = interfaceGuid;

            error = WlanQueryInterface(clientHandle, ref guid, WlanIntfOpcodeCurrentConnection, IntPtr.Zero,
                out var dataSize, out dataPtr, IntPtr.Zero);

            if (error != ErrorSuccess || dataPtr == IntPtr.Zero)
                return null;

            var data = new byte[Math.Min(dataSize, ConnectionAttributesSize)];
            Marshal.Copy(dataPtr, data, 0, data.Length);

            return ParseConnectionAttributes(data);
        }
        finally
        {
            if (dataPtr != IntPtr.Zero)
                WlanFreeMemory(dataPtr);
        }
    }

    /// <summary>
    ///     Queries a 32-bit value of an interface (e.g. the RSSI or the channel number).
    /// </summary>
    /// <returns>The value, <c>null</c> if it could not be read (optional values).</returns>
    private static int? QueryInt32(IntPtr clientHandle, Guid interfaceGuid, uint opCode)
    {
        var dataPtr = IntPtr.Zero;

        try
        {
            var guid = interfaceGuid;

            var ret = WlanQueryInterface(clientHandle, ref guid, opCode, IntPtr.Zero, out var dataSize, out dataPtr,
                IntPtr.Zero);

            if (ret != ErrorSuccess || dataPtr == IntPtr.Zero || dataSize < 4)
                return null;

            return Marshal.ReadInt32(dataPtr);
        }
        finally
        {
            if (dataPtr != IntPtr.Zero)
                WlanFreeMemory(dataPtr);
        }
    }

    /// <summary>
    ///     Parses the native <c>WLAN_CONNECTION_ATTRIBUTES</c> structure.
    /// </summary>
    /// <param name="data">The structure (<see cref="ConnectionAttributesSize" /> bytes).</param>
    /// <returns>The attributes, <c>null</c> if the buffer is too small.</returns>
    public static WlanConnectionAttributes ParseConnectionAttributes(byte[] data)
    {
        if (data == null || data.Length < ConnectionAttributesSize)
            return null;

        // WCHAR[256], terminated by the first null character
        var profileName = Encoding.Unicode.GetString(data, ConnectionAttributesProfileNameOffset, 512);
        var end = profileName.IndexOf('\0');

        if (end >= 0)
            profileName = profileName[..end];

        // DOT11_SSID: length (max. 32) and the bytes (UTF-8 by convention)
        var ssidLength = (int)Math.Min(BitConverter.ToUInt32(data, ConnectionAttributesSsidOffset), 32);
        var ssid = Encoding.UTF8.GetString(data, ConnectionAttributesSsidOffset + 4, ssidLength);

        return new WlanConnectionAttributes(
            profileName,
            ssid,
            FormatBssid(data[ConnectionAttributesBssidOffset..(ConnectionAttributesBssidOffset + 6)]),
            BitConverter.ToUInt32(data, ConnectionAttributesPhyTypeOffset),
            Math.Min(BitConverter.ToUInt32(data, ConnectionAttributesSignalQualityOffset), 100),
            BitConverter.ToUInt32(data, ConnectionAttributesRxRateOffset),
            BitConverter.ToUInt32(data, ConnectionAttributesTxRateOffset),
            BitConverter.ToUInt32(data, ConnectionAttributesAuthAlgorithmOffset));
    }

    /// <summary>
    ///     Converts a native <c>DOT11_AUTH_ALGORITHM</c> to the <see cref="NetworkAuthenticationType" /> of the Windows
    ///     Runtime (same order: shifted by one, the Windows Runtime starts with <c>None</c> and <c>Unknown</c>, and by
    ///     two from WPA3, the Windows Runtime has <c>Ihv</c> after <c>RsnaPsk</c>).
    /// </summary>
    /// <param name="authAlgorithm">Native value, e.g. 7 (<c>DOT11_AUTH_ALGO_RSNA_PSK</c>).</param>
    /// <returns>E.g. <see cref="NetworkAuthenticationType.RsnaPsk" />, <c>Unknown</c> for other values (e.g. IHV).</returns>
    public static NetworkAuthenticationType ToNetworkAuthenticationType(uint authAlgorithm)
    {
        return authAlgorithm switch
        {
            // DOT11_AUTH_ALGO_80211_OPEN (1) ... DOT11_AUTH_ALGO_RSNA_PSK (7)
            >= 1 and <= 7 => (NetworkAuthenticationType)(authAlgorithm + 1),
            // DOT11_AUTH_ALGO_WPA3 (8, WPA3 Enterprise 192-bit) ... DOT11_AUTH_ALGO_WPA3_ENT (11)
            >= 8 and <= 11 => (NetworkAuthenticationType)(authAlgorithm + 2),
            _ => NetworkAuthenticationType.Unknown
        };
    }

    /// <summary>
    ///     Reads the frequency of the primary channel and the channel (width, center) of an access point from the BSS
    ///     list of an interface (the result of the last scan, no new scan).
    /// </summary>
    /// <returns><c>true</c> if the access point is in the list.</returns>
    private static bool TryGetBssChannel(IntPtr clientHandle, Guid interfaceGuid, string bssid,
        out int primaryFrequencyMHz, out WlanBssChannel channel)
    {
        var frequency = 0;
        WlanBssChannel result = default;

        try
        {
            ForEachBssEntry(clientHandle, interfaceGuid, (entryBssid, entryFrequencyMHz, ie) =>
            {
                if (!entryBssid.Equals(bssid, StringComparison.OrdinalIgnoreCase))
                    return;

                frequency = entryFrequencyMHz;
                result = ie == null ? default : GetChannelFromInformationElements(ie, entryFrequencyMHz);
            });
        }
        catch (Exception ex)
        {
            // Optional (band and channel width): the connection is still shown
            Log.Error("Error while reading the channel of the connected Wi-Fi network via wlanapi.dll.", ex);
        }

        primaryFrequencyMHz = frequency;
        channel = result;

        return frequency > 0;
    }

    /// <summary>
    ///     Queries the BSS list for a single WLAN interface and adds the parsed channels to
    ///     <paramref name="result" />. Returns <see langword="true" /> if the query succeeded.
    /// </summary>
    private static bool TryQueryBssList(IntPtr clientHandle, Guid interfaceGuid,
        Dictionary<string, WlanBssChannel> result)
    {
        return ForEachBssEntry(clientHandle, interfaceGuid, (bssid, primaryFrequencyMHz, ie) =>
        {
            if (ie == null)
                return;

            var channel = GetChannelFromInformationElements(ie, primaryFrequencyMHz);

            if (channel.BandwidthMHz > 0)
                result[bssid] = channel;
        });
    }

    /// <summary>
    ///     Queries the BSS list for a single WLAN interface and calls <paramref name="action" /> for each entry with
    ///     its BSSID (lowercase, colon-separated), the frequency of its primary channel in MHz and its information
    ///     elements (<c>null</c> if they are missing or invalid).
    /// </summary>
    /// <returns><see langword="true" /> if the query succeeded.</returns>
    private static bool ForEachBssEntry(IntPtr clientHandle, Guid interfaceGuid, Action<string, int, byte[]> action)
    {
        var bssListPtr = IntPtr.Zero;

        try
        {
            var guid = interfaceGuid;

            var ret = WlanGetNetworkBssList(clientHandle, ref guid, IntPtr.Zero, DOT11_BSS_TYPE.Any, false,
                IntPtr.Zero, out bssListPtr);

            if (ret != ErrorSuccess || bssListPtr == IntPtr.Zero)
            {
                Log.Warn($"WlanGetNetworkBssList failed with error code {ret}.");
                return false;
            }

            // WLAN_BSS_LIST: DWORD dwTotalSize; DWORD dwNumberOfItems; WLAN_BSS_ENTRY[] entries.
            // The entry array starts after the two DWORDs (8-byte aligned).
            var totalSize = (long)(uint)Marshal.ReadInt32(bssListPtr, 0);
            var numberOfItems = Marshal.ReadInt32(bssListPtr, 4);
            var entrySize = Marshal.SizeOf<WLAN_BSS_ENTRY>();

            for (var i = 0; i < numberOfItems; i++)
            {
                var entryByteOffset = 8 + i * entrySize;
                var entry = Marshal.PtrToStructure<WLAN_BSS_ENTRY>(IntPtr.Add(bssListPtr, entryByteOffset));

                if (entry.dot11Bssid is not { Length: 6 })
                    continue;

                // Frequency of the primary channel (kHz)
                var primaryFrequencyMHz = (int)(entry.ulChCenterFrequency / 1000);

                // Guard against reading outside the allocated buffer (defensive: a struct layout mismatch would
                // otherwise risk an invalid read). The documented maximum IE data blob size is 2,324 bytes.
                var ieStart = entryByteOffset + (long)entry.ulIeOffset;
                byte[] ie = null;

                if (entry.ulIeSize is > 0 and <= 2324 && entry.ulIeOffset != 0 &&
                    ieStart + entry.ulIeSize <= totalSize)
                {
                    ie = new byte[(int)entry.ulIeSize]; // safe: guarded to <= 2324 above
                    Marshal.Copy(IntPtr.Add(bssListPtr, (int)ieStart), ie, 0, ie.Length);
                }

                action(FormatBssid(entry.dot11Bssid), primaryFrequencyMHz, ie);
            }

            return true;
        }
        finally
        {
            if (bssListPtr != IntPtr.Zero)
                WlanFreeMemory(bssListPtr);
        }
    }

    /// <summary>
    ///     Returns all WLAN interfaces known to the native Wi-Fi service (GUID, description and state).
    /// </summary>
    /// <param name="clientHandle">Open client handle.</param>
    /// <param name="error">Error code of the enumeration (<c>ERROR_SUCCESS</c> also for an empty list; an unexpected
    ///     exception is logged and returned as <c>ERROR_GEN_FAILURE</c>).</param>
    private static List<(Guid InterfaceGuid, string Description, uint State)> EnumerateInterfaces(IntPtr clientHandle,
        out uint error)
    {
        var interfaces = new List<(Guid InterfaceGuid, string Description, uint State)>();

        var listPtr = IntPtr.Zero;

        try
        {
            error = WlanEnumInterfaces(clientHandle, IntPtr.Zero, out listPtr);

            if (error != ErrorSuccess || listPtr == IntPtr.Zero)
                return interfaces;

            // WLAN_INTERFACE_INFO_LIST: DWORD dwNumberOfItems; DWORD dwIndex; WLAN_INTERFACE_INFO[] entries.
            var numberOfItems = Marshal.ReadInt32(listPtr, 0);
            var infoSize = Marshal.SizeOf<WLAN_INTERFACE_INFO>();
            var arrayPtr = IntPtr.Add(listPtr, 8);

            for (var i = 0; i < numberOfItems; i++)
            {
                var info = Marshal.PtrToStructure<WLAN_INTERFACE_INFO>(IntPtr.Add(arrayPtr, i * infoSize));
                interfaces.Add((info.InterfaceGuid, info.strInterfaceDescription, info.isState));
            }
        }
        catch (Exception ex)
        {
            Log.Error("Error while enumerating Wi-Fi interfaces via wlanapi.dll.", ex);

            error = ErrorGenFailure;
        }
        finally
        {
            if (listPtr != IntPtr.Zero)
                WlanFreeMemory(listPtr);
        }

        return interfaces;
    }

    /// <summary>
    ///     Walks the TLV-encoded 802.11 information elements and returns the widest channel advertised
    ///     by the HT-, VHT-, HE- or EHT-Operation element, with the center frequency of the whole channel.
    ///     Returns <c>default</c> (width 0) if none of these elements are present.
    /// </summary>
    /// <param name="ie">Information elements of a beacon / probe response.</param>
    /// <param name="primaryFrequencyMHz">Frequency of the primary 20 MHz channel in MHz (e.g. 5180).</param>
    public static WlanBssChannel GetChannelFromInformationElements(byte[] ie, int primaryFrequencyMHz)
    {
        WlanBssChannel ht = default;
        byte[] vhtOperation = null;
        int heOffset = -1, heLength = 0;
        int ehtOffset = -1, ehtLength = 0;

        var pos = 0;

        while (pos + 2 <= ie.Length)
        {
            var id = ie[pos];
            int len = ie[pos + 1];
            var data = pos + 2;

            if (data + len > ie.Length)
                break;

            switch (id)
            {
                case EidHtOperation when len >= 2:
                    ht = ParseHtChannel(ie[data + 1], primaryFrequencyMHz);
                    break;
                case EidVhtOperation when len >= 3:
                    vhtOperation = [ie[data], ie[data + 1], ie[data + 2]];
                    break;
                case EidExtension when len >= 1 && ie[data] == ExtEidHeOperation:
                    heOffset = data + 1;
                    heLength = len - 1;
                    break;
                case EidExtension when len >= 1 && ie[data] == ExtEidEhtOperation:
                    ehtOffset = data + 1;
                    ehtLength = len - 1;
                    break;
            }

            pos = data + len;
        }

        // VHT and HE defer to HT for 20 / 40 MHz, so they are parsed after the loop (independent of the order)
        var vht = vhtOperation == null
            ? default
            : ParseVhtChannel(vhtOperation[0], vhtOperation[1], vhtOperation[2], ht, primaryFrequencyMHz);

        var he = heOffset < 0 ? default : ParseHeChannel(ie, heOffset, heLength, ht, primaryFrequencyMHz);

        var eht = ehtOffset < 0 ? default : ParseEhtChannel(ie, ehtOffset, ehtLength, primaryFrequencyMHz);

        // The widest channel; on a tie the newer element (its center is the more precise one)
        return Widest(Widest(Widest(ht, vht), he), eht);
    }

    /// <summary>
    ///     Returns <paramref name="candidate" /> if it is at least as wide as <paramref name="current" />.
    /// </summary>
    private static WlanBssChannel Widest(WlanBssChannel current, WlanBssChannel candidate)
    {
        return candidate.BandwidthMHz > 0 && candidate.BandwidthMHz >= current.BandwidthMHz ? candidate : current;
    }

    /// <summary>
    ///     Parses the HT Operation Information byte 0: bits 0-1 secondary channel offset (1 = above,
    ///     3 = below), bit 2 STA channel width (0 = 20 MHz, 1 = any / 40 MHz).
    /// </summary>
    private static WlanBssChannel ParseHtChannel(byte info, int primaryFrequencyMHz)
    {
        var secondaryChannelOffset = info & 0x03;
        var staChannelWidth = (info >> 2) & 0x01;

        if (staChannelWidth == 1 && secondaryChannelOffset == 1)
            return new WlanBssChannel(40, primaryFrequencyMHz + 10);

        if (staChannelWidth == 1 && secondaryChannelOffset == 3)
            return new WlanBssChannel(40, primaryFrequencyMHz - 10);

        return new WlanBssChannel(20, primaryFrequencyMHz);
    }

    /// <summary>
    ///     Resolves the channel from a VHT-Operation channel-width field plus its two channel center
    ///     frequency segments (CCFS, channel numbers). Falls back to <paramref name="ht" /> when the
    ///     VHT field signals "20/40 MHz".
    /// </summary>
    private static WlanBssChannel ParseVhtChannel(int channelWidth, int segment0, int segment1, WlanBssChannel ht,
        int primaryFrequencyMHz)
    {
        switch (channelWidth)
        {
            case 0: // 20/40 MHz -> defer to HT
                return ht.BandwidthMHz > 0 ? ht : new WlanBssChannel(20, primaryFrequencyMHz);
            case 1: // 80 MHz, unless the segments indicate 160 / 80+80 MHz
                if (segment1 == 0)
                    return new WlanBssChannel(80, ChannelToFrequency(segment0, primaryFrequencyMHz));

                var diff = Math.Abs(segment0 - segment1);

                // 160 MHz: segment 1 is the center of the 160 MHz channel
                if (diff == 8)
                    return new WlanBssChannel(160, ChannelToFrequency(segment1, primaryFrequencyMHz));

                // 80+80 MHz (two separate 80 MHz segments) is shown as 160 MHz around the primary segment
                return diff > 16
                    ? new WlanBssChannel(160, ChannelToFrequency(segment0, primaryFrequencyMHz))
                    : new WlanBssChannel(80, ChannelToFrequency(segment0, primaryFrequencyMHz));
            case 2: // 160 MHz (deprecated encoding): segment 0 is the center of the 160 MHz channel
            case 3: // 80+80 MHz (deprecated encoding) - treated as 160 MHz for display
                return new WlanBssChannel(160, ChannelToFrequency(segment0, primaryFrequencyMHz));
            default:
                return new WlanBssChannel(80, ChannelToFrequency(segment0, primaryFrequencyMHz));
        }
    }

    /// <summary>
    ///     Parses the HE-Operation element (802.11ax). Optional sub-fields (VHT Operation
    ///     Information, 6 GHz Operation Information) are only present when the corresponding bit in
    ///     the HE Operation Parameters is set; their offsets therefore depend on the preceding
    ///     fields. This is a best-effort parse: on any ambiguity <c>default</c> (width 0) is returned so
    ///     the caller can fall back to a heuristic.
    /// </summary>
    /// <param name="ie">The full information element buffer.</param>
    /// <param name="offset">Offset of the HE Operation Parameters (after the extension id byte).</param>
    /// <param name="length">Remaining length of the HE-Operation element after the extension id.</param>
    /// <param name="ht">Channel parsed from the HT-Operation element (used as VHT fallback).</param>
    /// <param name="primaryFrequencyMHz">Frequency of the primary 20 MHz channel in MHz.</param>
    private static WlanBssChannel ParseHeChannel(byte[] ie, int offset, int length, WlanBssChannel ht,
        int primaryFrequencyMHz)
    {
        // HE Operation Parameters (3) + BSS Color (1) + Basic HE-MCS And NSS Set (2) = 6 bytes minimum.
        if (length < 6)
            return default;

        var end = offset + length;

        // HE Operation Parameters bit layout: B14 VHT Operation Information Present,
        // B15 Co-Hosted BSS, B16 ER SU Disable, B17 6 GHz Operation Information Present.
        var heOperationParameters = ie[offset] | (ie[offset + 1] << 8) | (ie[offset + 2] << 16);
        var vhtOperationInformationPresent = ((heOperationParameters >> 14) & 1) == 1;
        var coHostedBss = ((heOperationParameters >> 15) & 1) == 1;
        var sixGhzOperationInformationPresent = ((heOperationParameters >> 17) & 1) == 1;

        var cursor = offset + 3 + 1 + 2; // skip parameters, BSS color, basic HE-MCS
        WlanBssChannel channel = default;

        if (vhtOperationInformationPresent)
        {
            if (cursor + 3 <= end)
                channel = ParseVhtChannel(ie[cursor], ie[cursor + 1], ie[cursor + 2], ht, primaryFrequencyMHz);

            cursor += 3;
        }

        if (coHostedBss)
            cursor += 1;

        if (sixGhzOperationInformationPresent && cursor + 2 <= end)
        {
            // 6 GHz Operation Information: Primary Channel (1), Control (1), CCFS0 (1), CCFS1 (1), ...
            // Control byte bits 0-1 = channel width (0 = 20, 1 = 40, 2 = 80, 3 = 160/80+80 MHz).
            var sixGhzWidth = (ie[cursor + 1] & 0x03) switch
            {
                0 => 20,
                1 => 40,
                2 => 80,
                _ => 160
            };

            // CCFS0 is the center of the channel (of the primary 80 MHz channel for 160 MHz), CCFS1 the center of
            // the 160 MHz channel (0 for narrower channels). For 80+80 MHz (segments more than 8 channels apart),
            // CCFS1 is the center of the second segment: shown as 160 MHz around the primary segment, like VHT.
            var segment0 = cursor + 3 <= end ? ie[cursor + 2] : 0;
            var segment1 = cursor + 4 <= end ? ie[cursor + 3] : 0;
            var centerChannel = sixGhzWidth == 160 && segment1 != 0 && Math.Abs(segment1 - segment0) == 8
                ? segment1
                : segment0;

            channel = Widest(channel,
                new WlanBssChannel(sixGhzWidth, ChannelToFrequency(centerChannel, primaryFrequencyMHz)));
        }

        return channel;
    }

    /// <summary>
    ///     Parses the EHT-Operation element (802.11be): EHT Operation Parameters (1, bit 0 = EHT
    ///     Operation Information present) and Basic EHT-MCS And NSS Set (4), followed by the EHT
    ///     Operation Information: Control (1, bits 0-2 = 20 / 40 / 80 / 160 / 320 MHz), CCFS0 (1),
    ///     CCFS1 (1). Only present if the channel differs from the HT / VHT / HE elements (e.g. 320 MHz).
    /// </summary>
    /// <param name="ie">The full information element buffer.</param>
    /// <param name="offset">Offset of the EHT Operation Parameters (after the extension id byte).</param>
    /// <param name="length">Remaining length of the EHT-Operation element after the extension id.</param>
    /// <param name="primaryFrequencyMHz">Frequency of the primary 20 MHz channel in MHz.</param>
    private static WlanBssChannel ParseEhtChannel(byte[] ie, int offset, int length, int primaryFrequencyMHz)
    {
        if (length < 8 || (ie[offset] & 0x01) == 0)
            return default;

        var cursor = offset + 1 + 4; // skip parameters, basic EHT-MCS

        var width = (ie[cursor] & 0x07) switch
        {
            0 => 20,
            1 => 40,
            2 => 80,
            3 => 160,
            4 => 320,
            _ => 0
        };

        if (width == 0)
            return default;

        // CCFS0 is the center of the channel (of the primary 80 / 160 MHz channel for 160 / 320 MHz), CCFS1 the
        // center of the 160 / 320 MHz channel
        var segment0 = ie[cursor + 1];
        var segment1 = ie[cursor + 2];
        var centerChannel = width >= 160 && segment1 != 0 ? segment1 : segment0;

        return new WlanBssChannel(width, ChannelToFrequency(centerChannel, primaryFrequencyMHz));
    }

    /// <summary>
    ///     Converts a channel number of the band of the primary channel to its frequency in MHz.
    /// </summary>
    /// <param name="channel">Channel number (e.g. 42), 0 if not set.</param>
    /// <param name="primaryFrequencyMHz">Frequency of the primary channel, used for the band and as fallback.</param>
    private static int ChannelToFrequency(int channel, int primaryFrequencyMHz)
    {
        if (channel == 0)
            return primaryFrequencyMHz;

        var radio = WiFi.GetWiFiRadioFromChannelFrequency(primaryFrequencyMHz / 1000.0);

        return radio == WiFiRadio.Unknown ? primaryFrequencyMHz : WiFi.GetFrequencyFromChannel(channel, radio);
    }

    /// <summary>
    ///     Formats a 6-byte BSSID into the lowercase, colon-separated representation used by the
    ///     Windows Runtime API (e.g. <c>aa:bb:cc:dd:ee:ff</c>).
    /// </summary>
    private static string FormatBssid(byte[] mac)
    {
        return $"{mac[0]:x2}:{mac[1]:x2}:{mac[2]:x2}:{mac[3]:x2}:{mac[4]:x2}:{mac[5]:x2}";
    }
}
