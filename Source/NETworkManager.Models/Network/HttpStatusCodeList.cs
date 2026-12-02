using System;
using System.Collections.Generic;
using System.Globalization;

namespace NETworkManager.Models.Network;

/// <summary>
///     List of HTTP status codes of the HTTP check (Ping Monitor) that count as success: codes and ranges separated by
///     ";" (e.g. "200-299; 301; 401").
/// </summary>
public static class HttpStatusCodeList
{
    /// <summary>
    ///     Lowest valid status code.
    /// </summary>
    public const int MinStatusCode = 100;

    /// <summary>
    ///     Highest valid status code.
    /// </summary>
    public const int MaxStatusCode = 599;

    /// <summary>
    ///     Parses a list of status codes and ranges.
    /// </summary>
    /// <param name="input">List (e.g. "200-299; 301"), at least one entry.</param>
    /// <param name="ranges">Ranges of the list (a single code is a range with the same start and end).</param>
    /// <returns>True if every entry is a valid code or range (100 - 599, start &lt;= end).</returns>
    public static bool TryParse(string input, out IReadOnlyList<(int Start, int End)> ranges)
    {
        ranges = null;

        if (string.IsNullOrWhiteSpace(input))
            return false;

        var list = new List<(int Start, int End)>();

        foreach (var entry in input.Split(';', StringSplitOptions.TrimEntries))
        {
            // "200; " (trailing separator) is fine, an empty entry in the middle too
            if (entry.Length == 0)
                continue;

            var parts = entry.Split('-', StringSplitOptions.TrimEntries);

            if (parts.Length is < 1 or > 2 || !TryParseCode(parts[0], out var start))
                return false;

            var end = start;

            if (parts.Length == 2 && (!TryParseCode(parts[1], out end) || end < start))
                return false;

            list.Add((start, end));
        }

        if (list.Count == 0)
            return false;

        ranges = list;

        return true;
    }

    /// <summary>
    ///     Checks if a status code is in the list.
    /// </summary>
    /// <param name="ranges">Ranges of <see cref="TryParse" />.</param>
    /// <param name="statusCode">Status code of the response.</param>
    /// <returns>True if the code is in one of the ranges.</returns>
    public static bool Contains(IReadOnlyList<(int Start, int End)> ranges, int statusCode)
    {
        foreach (var (start, end) in ranges)
            if (statusCode >= start && statusCode <= end)
                return true;

        return false;
    }

    private static bool TryParseCode(string value, out int code)
    {
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out code) &&
               code is >= MinStatusCode and <= MaxStatusCode;
    }
}
