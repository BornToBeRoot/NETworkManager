using System;
using System.Collections.Generic;

namespace NETworkManager.Utilities;

/// <summary>
///     Shorter forms of a URL for a title with little space (e.g. a host of the Ping Monitor): the host and the last part
///     of the path are kept, the middle is replaced by "…" ("https://example.com/…/healthz"). Shown by
///     <c>UrlTextTrimmingHelper</c> (NETworkManager.Utilities.WPF), which uses the longest one that fits and trims the
///     full URL at the end if none fits.
/// </summary>
public static class UrlTrimming
{
    /// <summary>
    ///     Text that replaces the middle of the path.
    /// </summary>
    public const string Ellipsis = "…";

    /// <summary>
    ///     Gets the forms of a URL, longest first: the URL, then scheme and host with the last part of the path (and the
    ///     query), e.g. "https://example.com:8006/…/healthz?full=1". The second form only exists if the path has more
    ///     than one part.
    /// </summary>
    /// <param name="url">URL as shown (e.g. "https://example.com/api/v1/healthz").</param>
    /// <returns>Forms of the URL, the URL itself first.</returns>
    public static IReadOnlyList<string> GetCandidates(string url)
    {
        if (string.IsNullOrEmpty(url))
            return [];

        var candidates = new List<string> { url };

        var schemeEnd = url.IndexOf("://", StringComparison.Ordinal);

        if (schemeEnd < 0)
            return candidates;

        // The path starts after the host (with port): a "/" in the query or fragment of a URL without a path is no path
        var pathStart = url.IndexOfAny(['/', '?', '#'], schemeEnd + 3);

        if (pathStart < 0 || url[pathStart] != '/')
            return candidates;

        // Scheme and host (with port), path, query (and fragment)
        var prefix = url[..pathStart];
        var rest = url[pathStart..];
        var queryStart = rest.IndexOfAny(['?', '#']);
        var path = queryStart < 0 ? rest : rest[..queryStart];
        var query = queryStart < 0 ? string.Empty : rest[queryStart..];

        var trailingSlash = path.Length > 1 && path.EndsWith('/');
        var segments = path.Trim('/').Split('/');

        if (segments.Length < 2)
            return candidates;

        candidates.Add($"{prefix}/{Ellipsis}/{segments[^1]}{(trailingSlash ? "/" : string.Empty)}{query}");

        return candidates;
    }
}
