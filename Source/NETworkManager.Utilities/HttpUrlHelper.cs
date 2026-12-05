using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace NETworkManager.Utilities;

/// <summary>
///     Helpers for the http(s) URLs of the HTTP check of the Ping Monitor (input, validation, duplicates, conversion
///     from a host). In NETworkManager.Utilities, since the validators use it too.
/// </summary>
public static class HttpUrlHelper
{
    /// <summary>
    ///     Parses an absolute http or https URL with a host (e.g. "https://example.com:8006/test"), without credentials.
    /// </summary>
    /// <param name="entry">Entry of the input.</param>
    /// <param name="url">URL, null if the entry is not an http(s) URL.</param>
    /// <returns>True if the entry is an http(s) URL.</returns>
    public static bool TryParse(string entry, out Uri url)
    {
        url = null;

        var value = entry?.Trim();

        if (string.IsNullOrEmpty(value) || !value.Contains("://") ||
            !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps ||
            string.IsNullOrEmpty(uri.Host) ||
            // No credentials ("https://user:password@host"): not sent by the check, but saved in the history and shown
            !string.IsNullOrEmpty(uri.UserInfo))
            return false;

        url = uri;

        return true;
    }

    /// <summary>
    ///     Splits an input into its entries: separated by ";" or line breaks. A parameter of the path ("key=value"
    ///     without "://", e.g. "https://example.com/cart;jsessionid=1") belongs to the previous URL; anything else (e.g. a
    ///     host after a URL) is an entry of its own, which is not a URL (the input is invalid, not silently joined).
    /// </summary>
    /// <param name="input">Input (e.g. "https://example.com; http://10.0.0.1:8080/health").</param>
    /// <returns>Entries, trimmed, without empty ones.</returns>
    public static List<string> SplitEntries(string input)
    {
        var entries = new List<string>();

        if (string.IsNullOrWhiteSpace(input))
            return entries;

        foreach (var line in input.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var lineStart = entries.Count;

            foreach (var part in line.Split(';'))
            {
                // A trailing ";" (e.g. "https://example.com;") is no part of the URL
                if (string.IsNullOrWhiteSpace(part))
                    continue;

                if (entries.Count > lineStart && !part.Contains("://") && part.Contains('=') &&
                    !char.IsWhiteSpace(part[0]))
                    entries[^1] += ";" + part;
                else
                    entries.Add(part);
            }
        }

        entries = entries.ConvertAll(x => x.Trim());
        entries.RemoveAll(string.IsNullOrEmpty);

        return entries;
    }

    /// <summary>
    ///     Parses an input with one or more http(s) URLs (see <see cref="SplitEntries" />).
    /// </summary>
    /// <param name="input">Input.</param>
    /// <param name="urls">URLs, null if an entry is not an http(s) URL.</param>
    /// <returns>True if there is at least one entry and every entry is an http(s) URL.</returns>
    public static bool TryParseList(string input, out List<Uri> urls)
    {
        urls = null;

        var entries = SplitEntries(input);

        if (entries.Count == 0)
            return false;

        var list = new List<Uri>();

        foreach (var entry in entries)
        {
            if (!TryParse(entry, out var url))
                return false;

            list.Add(url);
        }

        urls = list;

        return true;
    }

    /// <summary>
    ///     Checks if an entry starts with the scheme http or https ("http://", "https://"), also if it is no valid URL
    ///     for the HTTP check (e.g. with credentials): it is refused, not converted to its host.
    /// </summary>
    /// <param name="entry">Entry of the input.</param>
    /// <returns>True if the entry starts with http:// or https://.</returns>
    public static bool HasHttpScheme(string entry)
    {
        var value = entry?.Trim() ?? string.Empty;

        return value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
               value.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Checks if an input contains at least one entry with the scheme http or https (see
    ///     <see cref="HasHttpScheme" />), e.g. to keep it for the HTTP(S) check instead of converting it to its hosts, and
    ///     to refuse hosts mixed with URLs.
    /// </summary>
    /// <param name="input">Input (see <see cref="SplitEntries" />).</param>
    /// <returns>True if an entry starts with http:// or https://.</returns>
    public static bool ContainsHttpUrl(string input)
    {
        return SplitEntries(input).Exists(HasHttpScheme);
    }

    /// <summary>
    ///     Gets the key of a URL to find duplicates: scheme, host and default port are normalized by <see cref="Uri" />
    ///     ("HTTPS://Example.com:443/" = "https://example.com"), the fragment is ignored. The "/" of the root is ignored,
    ///     a trailing "/" of a path is not ("/health" and "/health/" can be different resources). The path and the query
    ///     are case-sensitive.
    /// </summary>
    /// <param name="url">URL.</param>
    /// <returns>Key of the URL.</returns>
    public static string GetKey(Uri url)
    {
        var key = url.GetLeftPart(UriPartial.Query);

        return url.AbsolutePath == "/" && string.IsNullOrEmpty(url.Query) ? key.TrimEnd('/') : key;
    }

    /// <summary>
    ///     Formats a host for a URL: an IPv6 address in brackets ("[2001:db8::1]"), otherwise as it is (trimmed).
    /// </summary>
    /// <param name="host">Hostname or IP address.</param>
    /// <returns>Host for a URL.</returns>
    public static string FormatHost(string host)
    {
        var value = host.Trim();

        return IPAddress.TryParse(value, out var ipAddress) && ipAddress.AddressFamily == AddressFamily.InterNetworkV6
            ? $"[{ipAddress}]"
            : value;
    }

    /// <summary>
    ///     Creates the URL of a host for the HTTP check, e.g. when the protocol is switched from TCP to HTTP(S) or a
    ///     profile inherits its host: https by default, http for port 80, another port is added
    ///     ("https://server-01:8443"). An IPv6 address is put in brackets.
    /// </summary>
    /// <param name="host">Hostname or IP address.</param>
    /// <param name="port">Port of a TCP check, null for none (https).</param>
    /// <returns>URL as text.</returns>
    public static string FromHost(string host, int? port = null)
    {
        var value = FormatHost(host);

        return port switch
        {
            null or 443 => $"https://{value}",
            80 => $"http://{value}",
            _ => $"https://{value}:{port}"
        };
    }
}
