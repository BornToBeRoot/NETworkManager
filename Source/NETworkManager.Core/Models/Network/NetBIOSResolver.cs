using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Models.Lookup;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     NetBIOS resolver written in C# based on the following sources:
///     https://web.archive.org/web/20100409111218/http://msdn.microsoft.com/en-us/library/system.net.sockets.socket.aspx
///     https://github.com/angryip/ipscan (GPLv2)
/// </summary>
public static class NetBIOSResolver
{
    private const int NetBIOSUdpPort = 137;

    private const int ResponseTypePos = 47;
    private const byte ResponseTypeNbstat = 33;

    private const int ResponseBaseLen = 57;
    private const int ResponseNameLen = 15;
    private const int ResponseBlockLen = 18;
    private const int MacAddressLen = 6;

    private const int GroupNameFlag = 128;

    private const int NameTypeDomain = 0x00;
    private const int NameTypeMessenger = 0x03;

    private static readonly byte[] RequestData =
    {
        0x80, 0x94, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00,
        0x00, 0x00, 0x00, 0x00, 0x20, 0x43, 0x4b, 0x41,
        0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41,
        0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41,
        0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41, 0x41,
        0x41, 0x41, 0x41, 0x41, 0x41, 0x00, 0x00, 0x21,
        0x00, 0x01
    };

    public static async Task<NetBIOSInfo> ResolveAsync(IPAddress ipAddress, int timeout,
        CancellationToken cancellationToken)
    {
        try
        {
            // Name status response: 57 bytes header + 255 names x 18 bytes + statistics (max. 8192 bytes)
            var response = await UdpRequest.SendAsync(ipAddress, NetBIOSUdpPort, RequestData, timeout,
                cancellationToken).ConfigureAwait(false);

            // No answer (timeout), port unreachable, etc.
            if (response == null)
                return new NetBIOSInfo(ipAddress);

            if (response.Length < ResponseBaseLen || response[ResponseTypePos] != ResponseTypeNbstat)
                return new NetBIOSInfo(ipAddress); // response was too short

            var count = response[ResponseBaseLen - 1] & 0xFF;

            if (response.Length < ResponseBaseLen + ResponseBlockLen * count)
                return new NetBIOSInfo(ipAddress); // data was truncated or something is wrong

            var result = ExtractNames(response, count);

            var vendor = string.Empty;

            // ReSharper disable once InvertIf - readability
            if (!string.IsNullOrEmpty(result.MacAddress))
            {
                // ReSharper disable once MethodHasAsyncOverload - Parent method is async
                var info = OUILookup.LookupByMacAddress(result.MacAddress).FirstOrDefault();

                if (info != null)
                    vendor = info.Vendor;
            }

            return new NetBIOSInfo(
                ipAddress,
                result.ComputerName,
                result.UserName,
                result.GroupName,
                string.IsNullOrEmpty(result.MacAddress)
                    ? string.Empty
                    : MACAddressHelper.GetDefaultFormat(result.MacAddress),
                vendor
            );
        }
        catch (Exception)
        {
            return new NetBIOSInfo(ipAddress);
        }
    }

    private static (string ComputerName, string UserName, string GroupName, string MacAddress) ExtractNames(
        byte[] response, int count)
    {
        // Computer name
        var computerName = count > 0 ? Decode(response, 0) : string.Empty;

        // Group or domain name
        var groupName = string.Empty;

        for (var i = 1; i < count; i++)
        {
            if (GetType(response, i) != NameTypeDomain || (GetFlag(response, i) & GroupNameFlag) <= 0)
                continue;

            groupName = Decode(response, i);

            break;
        }

        // User name
        var userName = string.Empty;

        for (var i = count - 1; i > 0; i--)
        {
            if (GetType(response, i) != NameTypeMessenger)
                continue;

            userName = Decode(response, i);

            break;
        }

        return (computerName, userName, groupName, GetMACAddress(response, count));
    }

    /// <summary>
    ///     Gets the MAC address of a response (first 6 bytes after the names).
    /// </summary>
    /// <param name="response">Response of the host.</param>
    /// <param name="count">Number of names in the response.</param>
    /// <returns>
    ///     MAC address (e.g. "001122AABBCC"), empty if the response doesn't contain one or only zeros (e.g. Samba).
    /// </returns>
    public static string GetMACAddress(byte[] response, int count)
    {
        var start = ResponseBaseLen + ResponseBlockLen * count;

        if (response.Length < start + MacAddressLen)
            return string.Empty;

        var macAddress = response.AsSpan(start, MacAddressLen);

        return macAddress.ContainsAnyExcept((byte)0) ? Convert.ToHexString(macAddress) : string.Empty;
    }

    private static string Decode(byte[] response, int i)
    {
        return Encoding.ASCII.GetString(response, ResponseBaseLen + ResponseBlockLen * i, ResponseNameLen).Trim();
    }

    private static int GetFlag(IReadOnlyList<byte> response, int i)
    {
        return response[ResponseBaseLen + ResponseBlockLen * i + ResponseNameLen + 1] & (0xFF +
            (response[ResponseBaseLen + ResponseBlockLen * i + ResponseNameLen + 2] & 0xFF) * 0xFF);
    }

    private static int GetType(IReadOnlyList<byte> response, int i)
    {
        return response[ResponseBaseLen + ResponseBlockLen * i + ResponseNameLen] & 0xFF;
    }
}