using System;
using System.Collections.Generic;
using System.Linq;

namespace NETworkManager.Models.Network;

/// <summary>
///     Class provides static informations about SNTP servers.
/// </summary>
public static class SNTPServer
{
    /// <summary>
    ///     Default port of an SNTP server entered without a port.
    /// </summary>
    public const int DefaultPort = 123;

    /// <summary>
    ///     Name of the entry for the NTP servers of Windows (see <see cref="WindowsNTPServer" />), can be used like an
    ///     SNTP server profile.
    /// </summary>
    public const string WindowsNTPServerName = "[Windows NTP]";

    /// <summary>
    ///     Checks if an input is only a name from the list: an SNTP server profile or the NTP servers of Windows.
    /// </summary>
    /// <param name="input">SNTP server input.</param>
    /// <param name="profiles">SNTP server profiles.</param>
    /// <returns>True if the input is a single name.</returns>
    public static bool IsSingleName(string input, IEnumerable<ServerConnectionInfoProfile> profiles)
    {
        return IsWindowsNTPServer(input) || FindByName(profiles, input) != null;
    }

    private static bool IsWindowsNTPServer(string entry)
    {
        return string.Equals(entry?.Trim(), WindowsNTPServerName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Finds an SNTP server profile by its name (case-insensitive, leading / trailing spaces are ignored).
    /// </summary>
    /// <param name="profiles">SNTP server profiles.</param>
    /// <param name="name">Name of the SNTP server profile.</param>
    /// <returns>SNTP server profile, or null if there is none with the name.</returns>
    public static ServerConnectionInfoProfile FindByName(IEnumerable<ServerConnectionInfoProfile> profiles, string name)
    {
        var trimmedName = name?.Trim();

        return string.IsNullOrEmpty(trimmedName)
            ? null
            : profiles.FirstOrDefault(x =>
                string.Equals(x.Name?.Trim(), trimmedName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Resolves an SNTP server input into SNTP servers. Every entry (separated by ";") is the name of an SNTP server
    ///     profile, which is replaced by its servers, or an SNTP server (IP address or hostname, optional port), e.g.
    ///     "Cloudflare; 10.0.0.1; ntp.example.com:1123". Every server only once.
    /// </summary>
    /// <param name="input">SNTP server input.</param>
    /// <param name="profiles">SNTP server profiles that can be used by their name.</param>
    /// <param name="servers">SNTP servers (hostnames are not resolved).</param>
    /// <param name="useWindowsNTPServer">
    ///     The input contains <see cref="WindowsNTPServerName" />. Its servers are not part of <paramref name="servers" />,
    ///     since getting them can take some seconds.
    /// </param>
    /// <returns>True if the input is valid: every entry is an SNTP server profile or an SNTP server.</returns>
    public static bool TryResolveServers(string input, IEnumerable<ServerConnectionInfoProfile> profiles,
        out List<ServerConnectionInfo> servers, out bool useWindowsNTPServer)
    {
        servers = [];
        useWindowsNTPServer = false;

        if (string.IsNullOrWhiteSpace(input))
            return false;

        var profileList = profiles.ToList();
        List<ServerConnectionInfo> entries = [];

        foreach (var entry in input.Split(NamedReferenceInput.EntrySeparator))
        {
            if (IsWindowsNTPServer(entry))
                useWindowsNTPServer = true;
            else if (FindByName(profileList, entry) is { } profile)
                entries.AddRange(profile.Servers);
            else if (ServerConnectionInfo.TryParse(entry, out var server, DefaultPort, TransportProtocol.Udp))
                entries.Add(server);
            else
                return false;
        }

        servers = RemoveDuplicates(entries);

        return true;
    }

    /// <summary>
    ///     Removes servers that are in the list more than once (same server and port).
    /// </summary>
    /// <param name="servers">SNTP servers.</param>
    /// <returns>Every server only once.</returns>
    public static List<ServerConnectionInfo> RemoveDuplicates(IEnumerable<ServerConnectionInfo> servers)
    {
        return [.. servers.DistinctBy(x => (x.Server.Trim().ToLowerInvariant(), x.Port))];
    }

    /// <summary>
    ///     Method will return a default list of common SNTP servers.
    /// </summary>
    /// <returns>List of common SNTP servers.</returns>
    public static List<ServerConnectionInfoProfile> GetDefaultList()
    {
        return new List<ServerConnectionInfoProfile>
        {
            new("Cloudflare", new List<ServerConnectionInfo>
            {
                new("time.cloudflare.com", 123)
            }),
            new("Google Public NTP", new List<ServerConnectionInfo>
            {
                new("time.google.com", 123),
                new("time1.google.com", 123),
                new("time2.google.com", 123),
                new("time3.google.com", 123),
                new("time4.google.com", 123)
            }),
            new("Microsoft", new List<ServerConnectionInfo>
            {
                new("time.windows.com", 123)
            }),
            new("pool.ntp.org", new List<ServerConnectionInfo>
            {
                new("0.pool.ntp.org", 123),
                new("1.pool.ntp.org", 123),
                new("2.pool.ntp.org", 123),
                new("3.pool.ntp.org", 123)
            })
        };
    }
}