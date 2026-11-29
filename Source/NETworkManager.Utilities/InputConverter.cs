using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace NETworkManager.Utilities;

/// <summary>
///     Converts pasted or typed input to the form the inputs accept: multiline text (e.g. a column pasted from Excel) to
///     a ";" separated list, and URLs (e.g. copied from a browser) to their host. Used by the paste
///     behavior of the inputs (NETworkManager.Controls) and by the run command. In NETworkManager.Utilities, not in
///     NETworkManager.Models, since NETworkManager.Models references NETworkManager.Controls.
/// </summary>
public static partial class InputConverter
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

        // IPv6 without brackets and zone ID, a hostname without the trailing dot of a fully qualified name
        var idnHost = uri.HostNameType == UriHostNameType.IPv6
            ? uri.IdnHost.Trim('[', ']').Split('%')[0]
            : uri.IdnHost.TrimEnd('.');

        if (string.IsNullOrEmpty(idnHost))
            return false;

        host = idnHost;

        return true;
    }

    /// <summary>
    ///     Converts every URL of a ";" separated (or multiline) input to its host (see <see cref="TryGetHostFromUrl" />).
    ///     Other entries are kept as they are, line breaks too. A ";" in the path or query of a URL (e.g.
    ///     "https://borntoberoot.net/cart;jsessionid=1") belongs to the URL, unless a new URL follows. A line break ends a
    ///     URL (one entry per line, e.g. pasted from Excel).
    /// </summary>
    /// <param name="input">Input (e.g. "https://borntoberoot.net/docs;10.0.0.1").</param>
    /// <returns>Input with hosts instead of URLs (e.g. "borntoberoot.net;10.0.0.1").</returns>
    public static string ConvertUrlsToHosts(string input)
    {
        if (string.IsNullOrEmpty(input) || !input.Contains("://"))
            return input;

        // Line by line, the line breaks are kept (separators in the result of the split).
        return string.Concat(LineBreakRegex().Split(input)
            .Select(x => x is "\r\n" or "\r" or "\n" ? x : ConvertLine(x)));
    }

    private static string ConvertLine(string line)
    {
        if (!line.Contains("://"))
            return line;

        var entries = new List<string>();

        foreach (var part in line.Split(';'))
        {
            // Part of the path or query of the previous URL (e.g. ";jsessionid=1"): a URL is pasted as one link (e.g.
            // from a browser), not in a list with hosts.
            if (entries.Count > 0 && !part.Contains("://") && HasPathOrQuery(entries[^1]))
                entries[^1] += ";" + part;
            else
                entries.Add(part);
        }

        return string.Join(";", entries.Select(x => TryGetHostFromUrl(x, out var host) ? host : x));
    }

    /// <summary>
    ///     Checks if the entry is a URL with something after the host (path, query or fragment).
    /// </summary>
    private static bool HasPathOrQuery(string entry)
    {
        var index = entry.IndexOf("://", StringComparison.Ordinal);

        return index >= 0 && entry.AsSpan(index + 3).IndexOfAny('/', '?', '#') >= 0;
    }

    [GeneratedRegex(@"(\r\n|\r|\n)")]
    private static partial Regex LineBreakRegex();
}
