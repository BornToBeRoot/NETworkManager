using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using NETworkManager.Utilities;

namespace NETworkManager.Models.RemoteDesktop;

/// <summary>
///     Host of a remote desktop session as entered by the user, with an optional port (e.g. "server-01:3390").
/// </summary>
public static class RemoteDesktopHost
{
    /// <summary>
    ///     Parse a hostname or IP address with an optional port. An IPv6 address needs brackets if it has a port (e.g.
    ///     "[fd00::10]:3390").
    /// </summary>
    /// <param name="value">Text to parse.</param>
    /// <param name="host">Hostname or IP address (without brackets).</param>
    /// <param name="port">Port, or null if there is none.</param>
    /// <returns>True if the text is valid.</returns>
    public static bool TryParse(string value, out string host, out int? port)
    {
        host = null;
        port = null;

        value ??= string.Empty;

        // IPv6 address without a port
        if (IsIPv6Address(value))
        {
            host = value;

            return true;
        }

        // The port is separated by the last colon, a host with more colons is only valid in brackets
        var hasPort = value.Contains(':') && !value.EndsWith(']');
        var hostPart = hasPort ? value[..value.LastIndexOf(':')] : value;

        if (hostPart.StartsWith('[') && hostPart.EndsWith(']'))
        {
            hostPart = hostPart[1..^1];

            if (!IsIPv6Address(hostPart))
                return false;
        }
        else if (!RegexHelper.IPv4AddressRegex().IsMatch(hostPart) &&
                 !RegexHelper.HostnameOrDomainRegex().IsMatch(hostPart))
        {
            // A hostname must contain a letter, so IPv4 addresses are checked separately
            return false;
        }

        if (hasPort)
        {
            var portPart = value[(value.LastIndexOf(':') + 1)..];

            if (!Regex.IsMatch(portPart, RegexHelper.PortRegex))
                return false;

            port = int.Parse(portPart, CultureInfo.InvariantCulture);
        }

        host = hostPart;

        return true;
    }

    /// <summary>
    ///     Checks if the value is an IPv6 address. The regex also matches an address in a text with spaces.
    /// </summary>
    private static bool IsIPv6Address(string value)
    {
        return !value.Any(char.IsWhiteSpace) && Regex.IsMatch(value, RegexHelper.IPv6AddressRegex);
    }
}
