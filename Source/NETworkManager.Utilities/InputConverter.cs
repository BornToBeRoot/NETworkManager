using System;
using System.Linq;

namespace NETworkManager.Utilities;

/// <summary>
///     Converts pasted or typed input to the form the inputs accept: multiline text (e.g. a column pasted from Excel) to
///     a ";" separated list, and URLs (e.g. copied from a browser) to their host. Used by the paste behavior of the
///     inputs and by the run command.
/// </summary>
public static class InputConverter
{
    /// <summary>
    ///     Converts multiline text to a ";" separated list. Empty lines are removed and every line is trimmed.
    /// </summary>
    /// <param name="text">Text (e.g. "10.0.0.1\r\n10.0.0.2\r\n").</param>
    /// <returns>Single line (e.g. "10.0.0.1;10.0.0.2"), or the text if it has only one line.</returns>
    public static string ConvertMultilineToSemicolon(string text)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains('\n') && !text.Contains('\r'))
            return text;

        return string.Join(";", text
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    /// <summary>
    ///     Gets the host of a URL. A URL contains "://" (any scheme, e.g. "https", "ssh", "rdp") and a host, so a host,
    ///     a subnet ("10.0.0.0/24"), "server:3389", a UNC path or "mailto:" are not URLs.
    /// </summary>
    /// <param name="entry">Entry of a host input (e.g. "https://borntoberoot.net/docs").</param>
    /// <param name="host">
    ///     Host of the URL: an IPv6 address without brackets and zone ID, an internationalized domain name in its ASCII
    ///     form ("xn--bcher-kva.de"), which is accepted by the validators.
    /// </param>
    /// <returns>True if the entry is a URL with a host.</returns>
    public static bool TryGetHostFromUrl(string entry, out string host)
    {
        host = null;

        var value = entry?.Trim();

        if (string.IsNullOrEmpty(value) || !value.Contains("://") ||
            !Uri.TryCreate(value, UriKind.Absolute, out var uri))
            return false;

        var idnHost = uri.HostNameType == UriHostNameType.IPv6
            ? uri.IdnHost.Trim('[', ']').Split('%')[0]
            : uri.IdnHost;

        if (string.IsNullOrEmpty(idnHost))
            return false;

        host = idnHost;

        return true;
    }

    /// <summary>
    ///     Converts every URL of a ";" separated input to its host (see <see cref="TryGetHostFromUrl" />). Other entries
    ///     are kept as they are.
    /// </summary>
    /// <param name="input">Input (e.g. "https://borntoberoot.net/docs;10.0.0.1").</param>
    /// <returns>Input with hosts instead of URLs (e.g. "borntoberoot.net;10.0.0.1").</returns>
    public static string ConvertUrlsToHosts(string input)
    {
        if (string.IsNullOrEmpty(input) || !input.Contains("://"))
            return input;

        return string.Join(";", input.Split(';').Select(x => TryGetHostFromUrl(x, out var host) ? host : x));
    }
}
