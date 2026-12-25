using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using NETworkManager.Utilities;

namespace NETworkManager.Models.HostsFileEditor;

/// <summary>
/// Content of the hosts file: encoding, parsing and changes of the lines (without file access, see
/// <see cref="HostsFileEditor"/>).
/// </summary>
public static class HostsFileContent
{
    /// <summary>
    /// UTF-8 without a byte order mark (Windows doesn't expect one in the hosts file). Invalid bytes throw.
    /// </summary>
    private static readonly UTF8Encoding Utf8 = new(false, true);

    /// <summary>
    /// Example values in the hosts file of Windows that should be ignored.
    /// </summary>
    private static readonly HashSet<(string IPAddress, string Hostname)> ExampleValuesToIgnore =
    [
        ("102.54.94.97", "rhino.acme.com"),
        ("38.25.63.10", "x.acme.com")
    ];

    #region Encoding

    /// <summary>
    /// Decodes the hosts file: UTF-8 (or the encoding of the byte order mark), otherwise ANSI.
    /// </summary>
    /// <param name="bytes">Content of the file.</param>
    /// <param name="ansiEncoding">ANSI encoding, <see langword="null"/> for the ANSI code page of Windows.</param>
    /// <returns>Text and the encoding to write it back (see <see cref="Encode"/>).</returns>
    public static (string Text, Encoding Encoding) Decode(byte[] bytes, Encoding ansiEncoding = null)
    {
        // Remove the byte order mark of UTF-8, otherwise the reader would replace invalid bytes instead of throwing
        if (bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble))
            bytes = bytes[Encoding.UTF8.Preamble.Length..];

        try
        {
            using var reader = new StreamReader(new MemoryStream(bytes), Utf8);

            return (reader.ReadToEnd(), Utf8);
        }
        catch (DecoderFallbackException)
        {
            ansiEncoding ??= CodePagesEncodingProvider.Instance.GetEncoding(0) ?? Encoding.Latin1;

            var text = ansiEncoding.GetString(bytes);

            // Latin1 keeps every byte, if the code page doesn't
            return ansiEncoding.GetBytes(text).AsSpan().SequenceEqual(bytes)
                ? (text, ansiEncoding)
                : (Encoding.Latin1.GetString(bytes), Encoding.Latin1);
        }
    }

    /// <summary>
    /// Encodes the hosts file. UTF-8 is used if the text has characters that don't exist in the encoding (e.g. a
    /// Cyrillic comment in an ANSI file).
    /// </summary>
    /// <param name="text">Text of the file.</param>
    /// <param name="encoding">Encoding of the file (see <see cref="Decode"/>).</param>
    /// <returns>Content of the file.</returns>
    public static byte[] Encode(string text, Encoding encoding)
    {
        if (encoding.CodePage != Utf8.CodePage)
        {
            var bytes = encoding.GetBytes(text);

            if (encoding.GetString(bytes) == text)
                return bytes;
        }

        return Utf8.GetBytes(text);
    }

    /// <summary>
    /// Splits the text into lines.
    /// </summary>
    public static List<string> SplitLines(string text)
    {
        var lines = new List<string>();

        using var reader = new StringReader(text);

        while (reader.ReadLine() is { } line)
            lines.Add(line);

        return lines;
    }

    #endregion

    #region Parsing

    /// <summary>
    /// Parses the entries of the hosts file.
    /// </summary>
    /// <param name="lines">Lines of the hosts file.</param>
    /// <returns>Entries (enabled and disabled ones) without the examples of Windows.</returns>
    public static List<HostsFileEntry> Parse(IReadOnlyList<string> lines)
    {
        var entries = new List<HostsFileEntry>();

        for (var i = 0; i < lines.Count; i++)
        {
            var entry = ParseLine(lines[i], i);

            if (entry != null)
                entries.Add(entry);
        }

        return entries;
    }

    private static HostsFileEntry ParseLine(string line, int lineNumber)
    {
        var match = RegexHelper.HostsFileEntryRegex().Match(line.Trim());

        if (!match.Success || !(IsIPAddress(match.Groups[2].Value) || HasIPv4Format(match.Groups[2].Value)))
            return null;

        var isEnabled = !match.Groups[1].Success;
        var ipAddress = match.Groups[2].Value;
        var hostname = NormalizeHostnames(match.Groups[3].Value);
        var comment = match.Groups[4].Value;

        // A normal comment that starts with an IP address (e.g. "# 10.0.0.1 - gateway") or an example is not an entry.
        // Not stricter, otherwise an entry with an unusual hostname (e.g. "server.1") would disappear when it is disabled
        if (!isEnabled && (SplitHostnames(hostname).Any(x => !x.Any(char.IsLetterOrDigit)) ||
                           ExampleValuesToIgnore.Contains((ipAddress, hostname))))
            return null;

        return new HostsFileEntry(isEnabled, ipAddress, hostname,
            comment.Length > 0 ? comment[1..].Trim() : string.Empty, line, lineNumber);
    }

    /// <summary>
    /// Checks if the value is an IP address that can be used in the hosts file: IPv4 with 4 parts or IPv6 (also with a
    /// scope id or an embedded IPv4 address), not a short form like "10".
    /// </summary>
    public static bool IsIPAddress(string value)
    {
        return !string.IsNullOrEmpty(value) &&
               RegexHelper.HostsFileIPAddressRegex().IsMatch(value) &&
               (value.Contains(':') || value.Count(x => x == '.') == 3) &&
               IPAddress.TryParse(value, out _);
    }

    /// <summary>
    /// Checks if the value has 4 parts with 1 - 3 digits. Also if it is not valid (e.g. "192.168.008.009", which is read as
    /// octal), so an existing entry is listed and can be corrected.
    /// </summary>
    private static bool HasIPv4Format(string value)
    {
        var parts = value.Split('.');

        return parts.Length == 4 && parts.All(x => x.Length is > 0 and <= 3 && x.All(char.IsAsciiDigit));
    }

    /// <summary>
    /// Checks if the value is one or more hostnames separated by whitespace. "_" is allowed, unlike in DNS hostnames.
    /// </summary>
    public static bool AreHostnames(string value)
    {
        var hostnames = SplitHostnames(value);

        return hostnames.Length > 0 && hostnames.All(x => RegexHelper.HostsFileHostnameRegex().IsMatch(x));
    }

    /// <summary>
    /// Separates the hostnames by a single space.
    /// </summary>
    public static string NormalizeHostnames(string value) => string.Join(' ', SplitHostnames(value));

    private static string[] SplitHostnames(string value) =>
        (value ?? string.Empty).Split((char[])null, StringSplitOptions.RemoveEmptyEntries);

    #endregion

    #region Change lines

    /// <summary>
    /// Replaces entries. Entries that are already in the target state are left untouched (keeps their formatting).
    /// </summary>
    /// <param name="lines">Lines of the hosts file.</param>
    /// <param name="entries">Entries to modify.</param>
    /// <param name="transform">Function that returns the modified entry.</param>
    /// <returns>New lines, <see langword="null"/> if an entry was not found (all or nothing).</returns>
    public static List<string> Modify(IReadOnlyList<string> lines, IReadOnlyList<HostsFileEntry> entries,
        Func<HostsFileEntry, HostsFileEntry> transform)
    {
        var lineNumbers = FindLines(lines, entries);

        if (lineNumbers == null)
            return null;

        List<string> newLines = [.. lines];

        for (var i = 0; i < entries.Count; i++)
        {
            var newEntry = transform(entries[i]);

            if (!IsSameEntry(entries[i], newEntry))
                newLines[lineNumbers[i]] = newEntry.Line;
        }

        return newLines;
    }

    /// <summary>
    /// Deletes entries.
    /// </summary>
    /// <param name="lines">Lines of the hosts file.</param>
    /// <param name="entries">Entries to delete.</param>
    /// <returns>New lines, <see langword="null"/> if an entry was not found (all or nothing).</returns>
    public static List<string> Delete(IReadOnlyList<string> lines, IReadOnlyList<HostsFileEntry> entries)
    {
        var lineNumbers = FindLines(lines, entries)?.ToHashSet();

        return lineNumbers == null ? null : [.. lines.Where((_, i) => !lineNumbers.Contains(i))];
    }

    /// <summary>
    /// Adds an entry.
    /// </summary>
    /// <param name="lines">Lines of the hosts file.</param>
    /// <param name="entry">Entry to add.</param>
    /// <param name="insertAfter">Entry after which the new entry is inserted. If <see langword="null"/> or not found,
    /// the entry is added at the end.</param>
    /// <returns>New lines.</returns>
    public static List<string> Add(IReadOnlyList<string> lines, HostsFileEntry entry, HostsFileEntry insertAfter = null)
    {
        var lineNumbers = insertAfter == null ? null : FindLines(lines, [insertAfter]);

        List<string> newLines = [.. lines];

        newLines.Insert(lineNumbers == null ? lines.Count : lineNumbers[0] + 1, entry.Line);

        return newLines;
    }

    /// <summary>
    /// Finds the lines of the entries: the line number of the entry if it still has the same text, otherwise (lines were
    /// added or removed above) the first other line with the text.
    /// </summary>
    /// <returns>Line number of each entry, <see langword="null"/> if an entry was not found.</returns>
    private static int[] FindLines(IReadOnlyList<string> lines, IReadOnlyList<HostsFileEntry> entries)
    {
        var lineNumbers = new int[entries.Count];
        var used = new HashSet<int>();
        var moved = new List<int>();

        for (var i = 0; i < entries.Count; i++)
        {
            var lineNumber = entries[i].LineNumber;

            if (lineNumber >= 0 && lineNumber < lines.Count && lines[lineNumber] == entries[i].Line &&
                used.Add(lineNumber))
                lineNumbers[i] = lineNumber;
            else
                moved.Add(i);
        }

        if (moved.Count == 0)
            return lineNumbers;

        var unused = Enumerable.Range(0, lines.Count).Where(i => !used.Contains(i))
            .GroupBy(i => lines[i]).ToDictionary(x => x.Key, x => new Queue<int>(x));

        foreach (var i in moved)
        {
            if (!unused.TryGetValue(entries[i].Line, out var matches) || !matches.TryDequeue(out lineNumbers[i]))
                return null;
        }

        return lineNumbers;
    }

    /// <summary>
    /// Checks if two entries are equal (ignoring the formatting of the line).
    /// </summary>
    private static bool IsSameEntry(HostsFileEntry entry, HostsFileEntry other)
    {
        return entry.IsEnabled == other.IsEnabled &&
               entry.IPAddress == other.IPAddress &&
               entry.Hostname == other.Hostname &&
               (entry.Comment ?? string.Empty) == (other.Comment ?? string.Empty);
    }

    #endregion

    /// <summary>
    /// Finds entries (IP address, hostname and comment) in the reloaded entries, e.g. to select them again. If there are
    /// several with the same values, the one with the same text is preferred (in the same line if possible), then the one
    /// in the same line.
    /// </summary>
    /// <param name="entries">Reloaded entries.</param>
    /// <param name="entriesToFind">Entries to find.</param>
    /// <returns>Entries that were found.</returns>
    public static List<HostsFileEntry> Find(IReadOnlyList<HostsFileEntry> entries,
        IReadOnlyList<HostsFileEntry> entriesToFind)
    {
        if (entriesToFind.Count == 0)
            return [];

        var lookup = entries.ToLookup(x => (x.IPAddress, x.Hostname, x.Comment ?? string.Empty));

        return
        [
            .. entriesToFind
                .Select(entry => lookup[(entry.IPAddress, entry.Hostname, entry.Comment ?? string.Empty)]
                    .OrderByDescending(x => x.Line == entry.Line)
                    .ThenByDescending(x => x.LineNumber == entry.LineNumber)
                    .FirstOrDefault())
                .Where(x => x != null)
                .Distinct()
        ];
    }

    /// <summary>
    /// Gets the daily backups to delete: all except the newest ones. Other files (e.g. renamed by the user) are kept.
    /// </summary>
    /// <param name="filePaths">Files in the folder.</param>
    /// <param name="backupIdentifier">Name of a backup without the date.</param>
    /// <param name="backupsToKeep">Number of backups to keep.</param>
    public static List<string> GetBackupsToDelete(IEnumerable<string> filePaths, string backupIdentifier,
        int backupsToKeep)
    {
        var regex = new Regex($@"^{Regex.Escape(backupIdentifier)}_\d{{8}}$");

        return [.. filePaths.Where(x => regex.IsMatch(Path.GetFileName(x))).OrderDescending().Skip(backupsToKeep)];
    }
}
