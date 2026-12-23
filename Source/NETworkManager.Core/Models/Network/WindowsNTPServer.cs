using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace NETworkManager.Models.Network;

/// <summary>
///     Gets the NTP servers the Windows Time service is configured to use.
/// </summary>
public static class WindowsNTPServer
{
    private const string ParametersKey = @"SYSTEM\CurrentControlSet\Services\W32Time\Parameters";

    // Group policy "Configure Windows NTP Client"
    private const string PolicyParametersKey = @"SOFTWARE\Policies\Microsoft\W32time\Parameters";

    /// <summary>
    ///     Gets the NTP servers of Windows (group policy, otherwise the local configuration). Can take some seconds in a
    ///     domain (search for a domain controller).
    /// </summary>
    /// <returns>NTP servers, empty if none is configured or no domain controller was found.</returns>
    public static List<ServerConnectionInfo> GetServers()
    {
        return GetServers(ReadValue("Type"), ReadValue("NtpServer"), GetDomainController);
    }

    /// <summary>
    ///     Gets the NTP servers of a configuration of the Windows Time service.
    /// </summary>
    /// <param name="type">
    ///     Source of the time: "NTP" (the configured servers), "NT5DS" (domain controller, default in a domain), "AllSync"
    ///     (both) or "NoSync" (none).
    /// </param>
    /// <param name="ntpServer">Configured servers with flags, separated by spaces (e.g. "time.windows.com,0x9").</param>
    /// <param name="getDomainController">Gets the hostname of a domain controller, null if there is none.</param>
    /// <returns>NTP servers.</returns>
    public static List<ServerConnectionInfo> GetServers(string type, string ntpServer,
        Func<string> getDomainController)
    {
        bool IsType(string value) => string.Equals(type?.Trim(), value, StringComparison.OrdinalIgnoreCase);

        List<string> hosts = [];

        if (IsType("NT5DS") || IsType("AllSync"))
            hosts.Add(getDomainController());

        if (!IsType("NT5DS") && !IsType("NoSync"))
            hosts.AddRange((ntpServer ?? string.Empty)
                .Split((char[])null, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Split(',')[0]));

        return
        [
            .. hosts.Where(x => !string.IsNullOrEmpty(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(x => new ServerConnectionInfo(x, SNTPServer.DefaultPort, TransportProtocol.Udp))
        ];
    }

    private static string ReadValue(string name)
    {
        return ReadValue(PolicyParametersKey, name) ?? ReadValue(ParametersKey, name);
    }

    private static string ReadValue(string keyName, string name)
    {
        using var key = Registry.LocalMachine.OpenSubKey(keyName);

        return key?.GetValue(name) as string;
    }

    /// <summary>
    ///     Gets the hostname of a domain controller that is a time server, null if there is none (e.g. not in a domain).
    /// </summary>
    private static string GetDomainController()
    {
        if (DsGetDcName(null, null, IntPtr.Zero, null, DsTimeServerRequired | DsAvoidSelf | DsReturnDnsName,
                out var buffer) != 0)
            return null;

        try
        {
            // First field of DOMAIN_CONTROLLER_INFO: name with leading backslashes (e.g. "\\\\dc01.example.com")
            return Marshal.PtrToStringUni(Marshal.ReadIntPtr(buffer))?.TrimStart('\\').TrimEnd('.');
        }
        finally
        {
            NetApiBufferFree(buffer);
        }
    }

    private const uint DsTimeServerRequired = 0x00000800;

    // On a domain controller: not the computer itself
    private const uint DsAvoidSelf = 0x00004000;
    private const uint DsReturnDnsName = 0x40000000;

    [DllImport("netapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "DsGetDcNameW")]
    private static extern int DsGetDcName(string computerName, string domainName, IntPtr domainGuid, string siteName,
        uint flags, out IntPtr domainControllerInfo);

    [DllImport("netapi32.dll")]
    private static extern int NetApiBufferFree(IntPtr buffer);
}
