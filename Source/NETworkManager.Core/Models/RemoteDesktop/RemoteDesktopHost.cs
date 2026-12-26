using System.Globalization;
using System.Text.RegularExpressions;
using NETworkManager.Utilities;

namespace NETworkManager.Models.RemoteDesktop;

/// <summary>
///     Host of a remote desktop session as entered by the user, with an optional port (e.g. "server-01:3390").
/// </summary>
public static class RemoteDesktopHost
{
    /// <summary>
    ///     Parse a hostname or IPv4 address with an optional port.
    /// </summary>
    /// <param name="value">Text to parse.</param>
    /// <param name="host">Hostname or IPv4 address.</param>
    /// <param name="port">Port, or null if there is none.</param>
    /// <returns>True if the text is valid.</returns>
    public static bool TryParse(string value, out string host, out int? port)
    {
        host = null;
        port = null;

        var values = (value ?? string.Empty).Split(':');

        if (values.Length > 2 || !IsHost(values[0]))
            return false;

        if (values.Length == 2)
        {
            if (!Regex.IsMatch(values[1], RegexHelper.PortRegex))
                return false;

            port = int.Parse(values[1], CultureInfo.InvariantCulture);
        }

        host = values[0];

        return true;
    }

    /// <summary>
    ///     Checks if the value is an IPv4 address or a hostname (a hostname must contain a letter, so IPv4 addresses are
    ///     checked separately).
    /// </summary>
    private static bool IsHost(string value)
    {
        return RegexHelper.IPv4AddressRegex().IsMatch(value) || RegexHelper.HostnameOrDomainRegex().IsMatch(value);
    }
}
