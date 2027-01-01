using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Unicode;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Reads the information of a neighbor from a captured LLDP (IEEE 802.1AB) or CDP frame.
/// </summary>
/// <remarks>
///     The frames come from the network and are not trusted: lengths are always checked, incomplete or invalid values
///     are skipped and a repeated value is ignored (the first one is used).
/// </remarks>
public static class LLDPCDPParser
{
    private const int EthernetHeaderLength = 14;

    /// <summary>
    ///     Ethernet header (14), LLC / SNAP header (8), CDP version (1), time to live (1) and checksum (2).
    /// </summary>
    private const int CdpHeaderLength = 26;

    /// <summary>
    ///     LLC / SNAP header of a CDP frame: SNAP, organization Cisco (00-00-0C), protocol CDP (0x2000).
    /// </summary>
    private static ReadOnlySpan<byte> CdpSnapHeader => [0xAA, 0xAA, 0x03, 0x00, 0x00, 0x0C, 0x20, 0x00];

    /// <summary>
    ///     Protocol of an IPv6 address in a CDP frame (802.2 format).
    /// </summary>
    private static ReadOnlySpan<byte> CdpProtocolIPv6 => [0xAA, 0xAA, 0x03, 0x00, 0x00, 0x00, 0x86, 0xDD];

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    /// <summary>
    ///     Gets the protocol of a frame.
    /// </summary>
    /// <param name="frame">Ethernet frame, starting with the destination address.</param>
    /// <returns><see cref="LLDPCDPProtocol.Lldp" />, <see cref="LLDPCDPProtocol.Cdp" /> or null for other frames.</returns>
    public static LLDPCDPProtocol? GetProtocol(ReadOnlySpan<byte> frame)
    {
        frame = SkipVlanTags(frame);

        if (frame.Length < EthernetHeaderLength)
            return null;

        if (BinaryPrimitives.ReadUInt16BigEndian(frame[12..]) == 0x88CC)
            return LLDPCDPProtocol.Lldp;

        return frame.Length >= CdpHeaderLength && frame[EthernetHeaderLength..].StartsWith(CdpSnapHeader)
            ? LLDPCDPProtocol.Cdp
            : null;
    }

    /// <summary>
    ///     Reads the information of a frame.
    /// </summary>
    /// <param name="frame">Ethernet frame, starting with the destination address.</param>
    /// <param name="localConnection">Name of the network connection the frame was received on.</param>
    /// <param name="localInterface">Description of the network adapter the frame was received on.</param>
    /// <returns>Information of the neighbor or null if the frame is neither LLDP nor CDP.</returns>
    public static LLDPCDPPackageInfo Parse(ReadOnlySpan<byte> frame, string localConnection = null,
        string localInterface = null)
    {
        frame = SkipVlanTags(frame);

        return GetProtocol(frame) switch
        {
            LLDPCDPProtocol.Lldp => ParseLldp(frame, localConnection, localInterface),
            LLDPCDPProtocol.Cdp => ParseCdp(frame, localConnection, localInterface),
            _ => null
        };
    }

    /// <summary>
    ///     Skips the VLAN tags (802.1Q, 802.1ad), e.g. of a trunk port: everything from the EtherType / length on is at the
    ///     same position as without them. The addresses before it are not valid anymore.
    /// </summary>
    private static ReadOnlySpan<byte> SkipVlanTags(ReadOnlySpan<byte> frame)
    {
        while (frame.Length >= EthernetHeaderLength + 4 &&
               BinaryPrimitives.ReadUInt16BigEndian(frame[12..]) is 0x8100 or 0x88A8)
            frame = frame[4..];

        return frame;
    }

    /// <summary>
    ///     Checks if a frame has a VLAN tag.
    /// </summary>
    public static bool HasVlanTag(ReadOnlySpan<byte> frame)
    {
        return SkipVlanTags(frame).Length != frame.Length;
    }

    /// <summary>
    ///     Gets a frame without its VLAN tags, e.g. to compare it.
    /// </summary>
    public static byte[] RemoveVlanTags(byte[] frame)
    {
        return HasVlanTag(frame) ? [.. frame.AsSpan(0, 12), .. SkipVlanTags(frame)[12..]] : frame;
    }

    private static LLDPCDPPackageInfo ParseLldp(ReadOnlySpan<byte> frame, string localConnection,
        string localInterface)
    {
        string device = null, deviceDescription = null, port = null, portDescription = null, model = null;
        string vlan = null, timeToLive = null, chassisId = null;
        List<string> ipAddresses = [], managements = [];

        var data = frame[EthernetHeaderLength..];

        while (data.Length >= 2)
        {
            // 7 bits type, 9 bits length
            var header = BinaryPrimitives.ReadUInt16BigEndian(data);
            var type = header >> 9;
            var length = header & 0x01FF;

            // End of the LLDP data (the rest is padding) or incomplete
            if (type == 0 || data.Length < 2 + length)
                break;

            var value = data.Slice(2, length);
            data = data[(2 + length)..];

            switch (type)
            {
                case 1:
                    chassisId ??= ReadLldpId(value, 4, 5);
                    break;
                case 2:
                    port ??= ReadLldpId(value, 3, 4);
                    break;
                case 3 when value.Length >= 2:
                    timeToLive ??= BinaryPrimitives.ReadUInt16BigEndian(value).ToString();
                    break;
                case 4:
                    portDescription ??= ReadText(value);
                    break;
                case 5:
                    device ??= ReadText(value);
                    break;
                case 6:
                    deviceDescription ??= ReadText(value);
                    break;
                // Management address: length (of the subtype and the address), subtype, address, interface
                case 8 when value.Length >= 2 && value[0] >= 1 && value.Length > value[0]:
                    var address = value.Slice(2, value[0] - 1);

                    if (ReadIPAddress(value[1], address) is { } ipAddress)
                    {
                        ipAddresses.Add(ipAddress);
                        managements.Add(ipAddress);
                    }
                    else if (value[1] == 6 && address.Length == 6)
                    {
                        managements.Add(ToHex(address));
                    }

                    break;
                // Port VLAN ID (IEEE 802.1), 0 = not reported
                case 127 when value.Length >= 6 && value.StartsWith((ReadOnlySpan<byte>)[0x00, 0x80, 0xC2, 0x01]):
                    vlan ??= ReadVlan(value[4..]);
                    break;
                // Model name (LLDP-MED inventory)
                case 127 when value.StartsWith((ReadOnlySpan<byte>)[0x00, 0x12, 0xBB, 0x0A]):
                    model ??= ReadText(value[4..]);
                    break;
            }
        }

        return new LLDPCDPPackageInfo
        {
            Device = device,
            DeviceDescription = deviceDescription,
            Port = port,
            PortDescription = portDescription,
            Model = model,
            VLAN = vlan,
            IPAddress = Join(ipAddresses),
            Protocol = "LLDP",
            TimeToLive = timeToLive,
            Management = Join(managements),
            ChassisId = chassisId,
            LocalConnection = localConnection,
            LocalInterface = localInterface
        };
    }

    private static LLDPCDPPackageInfo ParseCdp(ReadOnlySpan<byte> frame, string localConnection,
        string localInterface)
    {
        string device = null, deviceDescription = null, port = null, model = null, vlan = null;
        List<string> ipAddresses = [], managements = [];

        // The length in the Ethernet header doesn't include the padding
        var end = Math.Min(EthernetHeaderLength + BinaryPrimitives.ReadUInt16BigEndian(frame[12..]), frame.Length);
        var data = end > CdpHeaderLength ? frame[CdpHeaderLength..end] : [];

        while (data.Length >= 4)
        {
            // The length includes type and length
            var type = BinaryPrimitives.ReadUInt16BigEndian(data);
            var length = BinaryPrimitives.ReadUInt16BigEndian(data[2..]);

            if (length < 4 || data.Length < length)
                break;

            var value = data[4..length];
            data = data[length..];

            switch (type)
            {
                case 0x0001:
                    device ??= ReadText(value);
                    break;
                case 0x0002:
                    ipAddresses.AddRange(ReadCdpAddresses(value));
                    break;
                case 0x0003:
                    port ??= ReadText(value);
                    break;
                case 0x0005:
                    deviceDescription ??= ReadText(value);
                    break;
                case 0x0006:
                    model ??= ReadText(value);
                    break;
                case 0x000A when value.Length >= 2:
                    vlan ??= ReadVlan(value);
                    break;
                case 0x0016:
                    managements.AddRange(ReadCdpAddresses(value));
                    break;
            }
        }

        return new LLDPCDPPackageInfo
        {
            Device = device,
            DeviceDescription = deviceDescription,
            Port = port,
            Model = model,
            VLAN = vlan,
            IPAddress = Join(ipAddresses),
            Protocol = "CDP",
            TimeToLive = frame[23].ToString(),
            Management = Join(managements),
            LocalConnection = localConnection,
            LocalInterface = localInterface
        };
    }

    /// <summary>
    ///     Reads the IPv4 and IPv6 addresses of a CDP address list: number of addresses, then for each one the protocol
    ///     (type, length, value) and the address (length, value).
    /// </summary>
    private static List<string> ReadCdpAddresses(ReadOnlySpan<byte> value)
    {
        List<string> addresses = [];

        if (value.Length < 4)
            return addresses;

        // The number is not trusted, the loop ends with the data
        var count = BinaryPrimitives.ReadUInt32BigEndian(value);
        value = value[4..];

        for (uint i = 0; i < count && value.Length >= 2; i++)
        {
            // 1 = NLPID (IPv4), 2 = 802.2 (IPv6)
            var protocolType = value[0];
            var protocolLength = value[1];

            if (value.Length < 2 + protocolLength + 2)
                break;

            var protocol = value.Slice(2, protocolLength);
            value = value[(2 + protocolLength)..];

            var addressLength = BinaryPrimitives.ReadUInt16BigEndian(value);

            if (value.Length < 2 + addressLength)
                break;

            var address = value.Slice(2, addressLength);
            value = value[(2 + addressLength)..];

            var isIPv4 = protocolType == 1 && protocol is [0xCC] && addressLength == 4;
            var isIPv6 = protocolType == 2 && protocol.SequenceEqual(CdpProtocolIPv6) && addressLength == 16;

            if (isIPv4 || isIPv6)
                addresses.Add(new IPAddress(address).ToString());
        }

        return addresses;
    }

    /// <summary>
    ///     Reads a chassis or port ID of an LLDP frame: subtype, value.
    /// </summary>
    private static string ReadLldpId(ReadOnlySpan<byte> value, byte macAddressSubtype, byte networkAddressSubtype)
    {
        if (value.Length < 2)
            return null;

        var id = value[1..];

        if (value[0] == macAddressSubtype)
            return ToHex(id);

        if (value[0] == networkAddressSubtype)
            return ReadIPAddress(id[0], id[1..]) ?? ToHex(id);

        // Some devices send binary data, e.g. a MAC address
        if (IsBinary(id))
            return ToHex(id);

        var text = ReadText(id);

        // ... or a MAC address as text (60:22:32:8b:da:19)
        if (text is { Length: 17 } && MACAddressHelper.IsMACAddress(text))
            return MACAddressHelper.GetDefaultFormat(text);

        return text;
    }

    /// <summary>
    ///     Checks if an ID isn't a text: it contains control characters (except at the end) or has the length of a MAC
    ///     address and isn't valid UTF-8.
    /// </summary>
    private static bool IsBinary(ReadOnlySpan<byte> id)
    {
        foreach (var value in id.TrimEnd("\0 \t\r\n"u8))
        {
            if (value is < 0x20 or 0x7F)
                return true;
        }

        return id.Length == 6 && !Utf8.IsValid(id);
    }

    /// <summary>
    ///     Reads an IP address with the address family used by LLDP (1 = IPv4, 2 = IPv6).
    /// </summary>
    private static string ReadIPAddress(byte addressFamily, ReadOnlySpan<byte> address)
    {
        return (addressFamily, address.Length) is (1, 4) or (2, 16) ? new IPAddress(address).ToString() : null;
    }

    private static string ReadVlan(ReadOnlySpan<byte> value)
    {
        var vlan = BinaryPrimitives.ReadUInt16BigEndian(value);

        return vlan == 0 ? null : vlan.ToString();
    }

    /// <summary>
    ///     Reads a text: UTF-8, or Latin-1 if it isn't valid UTF-8 (older devices).
    /// </summary>
    private static string ReadText(ReadOnlySpan<byte> value)
    {
        string text;

        try
        {
            text = StrictUtf8.GetString(value);
        }
        catch (DecoderFallbackException)
        {
            text = Encoding.Latin1.GetString(value);
        }

        text = text.Trim('\0', ' ', '\t', '\r', '\n');

        return text.Length == 0 ? null : text;
    }

    private static string ToHex(ReadOnlySpan<byte> value)
    {
        return BitConverter.ToString(value.ToArray()).Replace('-', ':');
    }

    private static string Join(List<string> values)
    {
        return values.Count == 0 ? null : string.Join("; ", values.Distinct());
    }
}
