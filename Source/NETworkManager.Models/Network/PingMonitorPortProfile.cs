using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Port of the TCP checks of the Ping Monitor: a port ("443" or "443/tcp") or the name of a port profile (e.g.
///     "HTTPS"), see <see cref="PingMonitorPortProfileInfo" />. One port per host - the Ping Monitor is not a port
///     scanner, so there are no lists or port ranges.
/// </summary>
public static class PingMonitorPortProfile
{
    /// <summary>
    ///     Suffix of a port of a TCP check, e.g. "443/tcp" (like the tag of a host and the notification lines).
    /// </summary>
    private const string TcpSuffix = "/tcp";

    /// <summary>
    ///     Formats a port of a TCP check, e.g. "443/tcp".
    /// </summary>
    /// <param name="port">Port.</param>
    /// <returns>Port with the protocol.</returns>
    public static string Format(int port)
    {
        return port.ToString(CultureInfo.InvariantCulture) + TcpSuffix;
    }

    /// <summary>
    ///     Parses a port: "443" or "443/tcp" (case-insensitive, leading / trailing spaces are ignored).
    /// </summary>
    /// <param name="text">Text to parse.</param>
    /// <param name="port">Port if the text is a valid port.</param>
    /// <returns>True if the text is a port (1 - 65535).</returns>
    public static bool TryParsePort(string text, out int port)
    {
        port = 0;

        if (string.IsNullOrWhiteSpace(text))
            return false;

        var value = text.Trim();

        if (value.EndsWith(TcpSuffix, StringComparison.OrdinalIgnoreCase))
            value = value[..^TcpSuffix.Length].TrimEnd();

        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out port) &&
               PortRangeHelper.IsValidPort(port);
    }

    /// <summary>
    ///     Finds a port profile by its name (case-insensitive, leading / trailing spaces are ignored).
    /// </summary>
    /// <param name="portProfiles">Port profiles.</param>
    /// <param name="name">Name of the port profile.</param>
    /// <returns>Port profile, or null if there is none with the name.</returns>
    public static PingMonitorPortProfileInfo FindByName(IEnumerable<PingMonitorPortProfileInfo> portProfiles,
        string name)
    {
        return NamedReferenceInput.FindByName(portProfiles, name);
    }

    /// <summary>
    ///     Checks if a name can be used for a port profile: the name is entered instead of a port, so it must not be a
    ///     port (e.g. "443" or "443/tcp").
    /// </summary>
    /// <param name="name">Name to check.</param>
    /// <returns>True if the name can be used.</returns>
    public static bool IsValidName(string name)
    {
        return !string.IsNullOrWhiteSpace(name) && !TryParsePort(name, out _);
    }

    /// <summary>
    ///     Resolves the port input: a port or the name of a port profile.
    /// </summary>
    /// <param name="input">Port input.</param>
    /// <param name="portProfiles">Port profiles.</param>
    /// <param name="port">Port if the input is valid.</param>
    /// <returns>True if the input is a port or the name of a port profile.</returns>
    public static bool TryResolvePort(string input, IEnumerable<PingMonitorPortProfileInfo> portProfiles, out int port)
    {
        if (TryParsePort(input, out port))
            return true;

        // A port profile with an invalid port (e.g. a hand-edited settings file) is no valid input
        var portProfile = FindByName(portProfiles ?? [], input);
        port = portProfile is { } profile && PortRangeHelper.IsValidPort(profile.Port) ? profile.Port : 0;

        return port != 0;
    }

    /// <summary>
    ///     Converts a port input (e.g. of a profile or group) to the values that are saved: the port (a port profile
    ///     replaced by its port, used if the port profile can't be found later, e.g. a profile file from another
    ///     computer) and the reference to the port profile (its ID, so it is also found after a rename), like the ports
    ///     of the Port Scanner (see <see cref="PortProfile.Encode" />).
    /// </summary>
    /// <param name="input">Port input.</param>
    /// <param name="portProfiles">Port profiles.</param>
    /// <returns>Port (0 if the input is not valid) and the reference (null if the input is no port profile).</returns>
    public static (int Port, string PortInput) Encode(string input, IEnumerable<PingMonitorPortProfileInfo> portProfiles)
    {
        var portProfileList = portProfiles?.ToList() ?? [];

        var port = TryResolvePort(input, portProfileList, out var resolvedPort) ? resolvedPort : 0;

        // A port is never a port profile (see IsValidName); a port profile is referenced by its ID
        var portProfile = TryParsePort(input, out _) ? null : FindByName(portProfileList, input);

        return (port, portProfile is { } profile && profile.Id != Guid.Empty ? profile.Id.ToString("B") : null);
    }

    /// <summary>
    ///     Converts the saved values (see <see cref="Encode" />) back to the port input: the port profile with its
    ///     current name (also after a rename), or the saved port if the port profile can't be found.
    /// </summary>
    /// <param name="port">Saved port, 0 if none.</param>
    /// <param name="portInput">Saved reference to a port profile.</param>
    /// <param name="portProfiles">Port profiles.</param>
    /// <param name="portProfileNotFound">True if the port profile can't be found.</param>
    /// <returns>Port input (name of the port profile or the port), null if there is none.</returns>
    public static string Decode(int port, string portInput, IEnumerable<PingMonitorPortProfileInfo> portProfiles,
        out bool portProfileNotFound)
    {
        portProfileNotFound = false;

        var savedPort = PortRangeHelper.IsValidPort(port) ? port.ToString(CultureInfo.InvariantCulture) : null;

        if (string.IsNullOrEmpty(portInput))
            return savedPort;

        if (NamedReferenceInput.TryDecodeReferences(portInput, portProfiles ?? [], out var input))
            return input;

        portProfileNotFound = true;

        return savedPort;
    }

    /// <summary>
    ///     Gets the protocol of a check from its port input, e.g. for the run command (below the input, it can't be
    ///     typed): "icmp" without a port, "tcp" with a port, "tcp (443/tcp)" with a port profile.
    /// </summary>
    /// <param name="portInput">Port input, null or empty for ICMP.</param>
    /// <param name="portProfiles">Port profiles.</param>
    /// <returns>Protocol, with the port of a port profile.</returns>
    public static string GetProtocolText(string portInput, IEnumerable<PingMonitorPortProfileInfo> portProfiles)
    {
        if (string.IsNullOrWhiteSpace(portInput))
            return "icmp";

        // A port is shown as typed, a port profile with its port; an invalid input is shown by the validation
        return !TryParsePort(portInput, out _) && TryResolvePort(portInput, portProfiles, out var port)
            ? $"tcp ({Format(port)})"
            : "tcp";
    }

    /// <summary>
    ///     Gets the default port profiles: common services that are checked with a TCP connection (no UDP services,
    ///     e.g. NTP).
    /// </summary>
    /// <returns>Port profiles, each with a new ID.</returns>
    public static List<PingMonitorPortProfileInfo> GetDefaultList()
    {
        return
        [
            new("DNS", 53),
            new("HTTP", 80),
            new("HTTPS", 443),
            new("SSH", 22),
            new("Telnet", 23),
            new("SMTP", 25),
            new("LDAP", 389),
            new("LDAPS", 636),
            new("SMB", 445),
            new("RDP", 3389),
            new("WinRM", 5985),
            new("WinRM (HTTPS)", 5986)
        ];
    }
}
