using System.Diagnostics;
using System.Linq;
using System.Text;
using NETworkManager.Models;
using NETworkManager.Models.HostsFileEditor;
using Xunit;

namespace NETworkManager.Tests.HostsFileEditor;

public class HostsFileContentTests
{
    private static HostsFileEntry ParseSingle(string line) => Assert.Single(HostsFileContent.Parse([line]));

    [Theory]
    [InlineData("10.0.0.1 a.local", true, "10.0.0.1", "a.local", "")]
    [InlineData("  10.0.0.1\ta.local\tb.local   c.local # Test", true, "10.0.0.1", "a.local b.local c.local", "Test")]
    [InlineData("# 10.0.0.1 a.local #Test", false, "10.0.0.1", "a.local", "Test")]
    [InlineData("#10.0.0.1 my_host", false, "10.0.0.1", "my_host", "")]
    [InlineData("10.0.0.1 a # #1 server", true, "10.0.0.1", "a", "#1 server")]
    [InlineData(":: ads.com", true, "::", "ads.com", "")]
    [InlineData("192.168.008.009 a", true, "192.168.008.009", "a", "")]
    [InlineData("::1 localhost", true, "::1", "localhost", "")]
    [InlineData("fe80::1%12 a", true, "fe80::1%12", "a", "")]
    [InlineData("::ffff:10.0.0.1 a", true, "::ffff:10.0.0.1", "a", "")]
    [InlineData("2001:db8:: a", true, "2001:db8::", "a", "")]
    public void ParsesEntry(string line, bool isEnabled, string ipAddress, string hostname, string comment)
    {
        var entry = ParseSingle(line);

        Assert.Equal((isEnabled, ipAddress, hostname, comment, line, 0),
            (entry.IsEnabled, entry.IPAddress, entry.Hostname, entry.Comment, entry.Line, entry.LineNumber));
    }

    [Theory]
    [InlineData("")]
    [InlineData("# Comment")]
    [InlineData("# 10 things to do")]
    [InlineData("# dead beef cafe")]
    [InlineData("# 10.0.0.1 - gateway")]
    [InlineData("## 10.0.0.1 a")]
    [InlineData("10.0.0.1")]
    [InlineData("1.2.3 a")]
    [InlineData("1.2.3.4444 a")]
    [InlineData("#      102.54.94.97     rhino.acme.com          # source server")]
    [InlineData("#       38.25.63.10     x.acme.com              # x client host")]
    public void IgnoresOtherLines(string line)
    {
        Assert.Empty(HostsFileContent.Parse([line]));
    }

    [Theory]
    [InlineData(":")]
    [InlineData("a:")]
    [InlineData("1.")]
    public void ParseDoesNotBacktrack(string value)
    {
        var stopwatch = Stopwatch.StartNew();

        Assert.Empty(HostsFileContent.Parse(["# " + string.Concat(Enumerable.Repeat(value, 5000)),
            "10.0.0.1 " + string.Concat(Enumerable.Repeat("a ", 5000)) + "!",
            "# 10.0.0.1 " + new string('a', 5000) + "!"]));

        Assert.True(stopwatch.ElapsedMilliseconds < 2000);
    }

    [Theory]
    [InlineData("10.0.0.1", true)]
    [InlineData("::", true)]
    [InlineData("fe80::1%12", true)]
    [InlineData("::ffff:10.0.0.1", true)]
    [InlineData("10", false)]
    [InlineData("127.1", false)]
    [InlineData("0x0a.0.0.1", false)]
    [InlineData("[::1]", false)]
    [InlineData("[::1]:80", false)]
    [InlineData("10.0.0.256", false)]
    [InlineData("192.168.008.009", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsIPAddress(string value, bool expected)
    {
        Assert.Equal(expected, HostsFileContent.IsIPAddress(value));
    }

    [Theory]
    [InlineData("a", true)]
    [InlineData("a.local  b.local\tmy_host ", true)]
    [InlineData("münchen.de", true)]
    [InlineData("a.local.", true)]
    [InlineData("-a", false)]
    [InlineData("a..b", false)]
    [InlineData("a;b", false)]
    [InlineData("10.0.0.1", false)]
    [InlineData(" ", false)]
    [InlineData(null, false)]
    public void AreHostnames(string value, bool expected)
    {
        Assert.Equal(expected, HostsFileContent.AreHostnames(value));
    }

    [Theory]
    [InlineData("10.0.0.1", "a.local  b.local", "Test")]
    [InlineData("::", "a", "#1 server")]
    [InlineData("fe80::1%12", "my_host", " ")]
    public void NewEntryIsReadBack(string ipAddress, string hostname, string comment)
    {
        var entry = new HostsFileEntry(false, ipAddress, hostname, comment);
        var parsed = ParseSingle(entry.Line);

        Assert.Equal((false, ipAddress, entry.Hostname, comment.Trim()),
            (parsed.IsEnabled, parsed.IPAddress, parsed.Hostname, parsed.Comment));
    }

    [Fact]
    public void ModifyKeepsOtherLinesAndUnchangedEntries()
    {
        string[] lines = ["# Header", "10.0.0.1\ta", "#  10.0.0.2\tb", "", "10.0.0.3 c"];

        var newLines = HostsFileContent.Modify(lines, HostsFileContent.Parse(lines),
            e => new HostsFileEntry(false, e.IPAddress, e.Hostname, e.Comment));

        Assert.Equal(["# Header", "# 10.0.0.1    a", "#  10.0.0.2\tb", "", "# 10.0.0.3    c"], newLines);
    }

    [Fact]
    public void ChangesTheSelectedOneOfIdenticalLines()
    {
        string[] lines = ["10.0.0.1 a", "10.0.0.2 b", "10.0.0.1 a"];
        var last = HostsFileContent.Parse(lines)[2];

        Assert.Equal(["10.0.0.1 a", "10.0.0.2 b"], HostsFileContent.Delete(lines, [last]));
        Assert.Equal(["10.0.0.1 a", "10.0.0.2 b", "10.0.0.1    c"],
            HostsFileContent.Modify(lines, [last], _ => new HostsFileEntry(true, "10.0.0.1", "c", "")));
        Assert.Equal(["10.0.0.1 a", "10.0.0.2 b", "10.0.0.1 a", "10.0.0.3    d"],
            HostsFileContent.Add(lines, new HostsFileEntry(true, "10.0.0.3", "d", ""), last));
    }

    [Fact]
    public void FindsMovedLines()
    {
        var entries = HostsFileContent.Parse(["10.0.0.1 a", "10.0.0.2 b", "10.0.0.2 b"]);

        Assert.Equal(["# New"], HostsFileContent.Delete(["# New", "10.0.0.1 a", "10.0.0.2 b", "10.0.0.2 b"], entries));
    }

    [Fact]
    public void NothingIsChangedIfAnEntryIsMissing()
    {
        var entries = HostsFileContent.Parse(["10.0.0.1 a", "10.0.0.2 b"]);

        Assert.Null(HostsFileContent.Delete(["10.0.0.1 a"], entries));
        Assert.Null(HostsFileContent.Modify(["10.0.0.1 a"], entries, e => e));
        // Two identical entries need two lines
        Assert.Null(HostsFileContent.Delete(["10.0.0.1 a"], [entries[0], entries[0]]));
    }

    [Fact]
    public void AddsAtTheEndIfTheSourceIsMissing()
    {
        var entry = new HostsFileEntry(true, "10.0.0.1", "a", "");

        Assert.Equal(["# Header", "10.0.0.1    a"], HostsFileContent.Add(["# Header"], entry));
        Assert.Equal(["# Header", "10.0.0.1    a"],
            HostsFileContent.Add(["# Header"], entry, new HostsFileEntry(true, "10.0.0.2", "b", "")));
    }

    [Fact]
    public void KeepsAnsiFile()
    {
        var bytes = Encoding.Latin1.GetBytes("10.0.0.1 a # Büro");

        var (text, encoding) = HostsFileContent.Decode(bytes, Encoding.Latin1);

        Assert.Equal("10.0.0.1 a # Büro", text);
        Assert.Equal(bytes, HostsFileContent.Encode(text, encoding));
    }

    [Fact]
    public void AnsiFileWithOtherCharactersBecomesUtf8WithoutByteOrderMark()
    {
        var (text, encoding) = HostsFileContent.Decode(Encoding.Latin1.GetBytes("# Büro"), Encoding.Latin1);

        Assert.Equal(Encoding.UTF8.GetBytes("# Büro €"), HostsFileContent.Encode(text + " €", encoding));
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    public void FileWithByteOrderMarkBecomesUtf8WithoutIt(string name)
    {
        var source = Encoding.GetEncoding(name);

        var (text, encoding) = HostsFileContent.Decode([.. source.GetPreamble(), .. source.GetBytes("# Büro €")]);

        Assert.Equal("# Büro €", text);
        Assert.Equal(Encoding.UTF8.GetBytes("# Büro €"), HostsFileContent.Encode(text, encoding));
    }

    [Theory]
    [InlineData("server.1")]
    [InlineData("123")]
    [InlineData("-a")]
    [InlineData("host-")]
    [InlineData("a..b")]
    public void EntryWithUnusualHostnameIsStillListedWhenDisabled(string hostname)
    {
        string[] lines = [$"10.0.0.1 {hostname}"];

        var newLines = HostsFileContent.Modify(lines, HostsFileContent.Parse(lines),
            e => new HostsFileEntry(false, e.IPAddress, e.Hostname, e.Comment));

        var entry = Assert.Single(HostsFileContent.Parse(newLines));

        Assert.Equal((false, hostname), (entry.IsEnabled, entry.Hostname));
    }

    [Fact]
    public void KeepsAnsiTextInFileWithUtf8ByteOrderMark()
    {
        var ansi = Encoding.Latin1.GetBytes("# Büro");

        var (text, encoding) = HostsFileContent.Decode([.. Encoding.UTF8.GetPreamble(), .. ansi], Encoding.Latin1);

        Assert.Equal("# Büro", text);
        Assert.Equal(ansi, HostsFileContent.Encode(text, encoding));
    }

    [Fact]
    public void FindPrefersTheSameTextThenTheSameLine()
    {
        var entries = HostsFileContent.Parse(["10.0.0.1 a", "10.0.0.2 b", "10.0.0.1    a", "# 10.0.0.1 a"]);

        // Enabled or disabled by another program (line number of the entry)
        Assert.Same(entries[3], Find(new HostsFileEntry(false, "10.0.0.1", "a", "") { LineNumber = 3 }));
        // Added (without line number, no comment entered)
        Assert.Same(entries[2], Find(new HostsFileEntry(true, "10.0.0.1", "a", null)));
        // Other text and line
        Assert.Same(entries[0], Find(new HostsFileEntry(false, "10.0.0.1", "a", "")));

        HostsFileEntry Find(HostsFileEntry entry) => Assert.Single(HostsFileContent.Find(entries, [entry]));
    }

    [Fact]
    public void FindsMovedEntry()
    {
        var selected = HostsFileContent.Parse(["# 10.0.0.1 a", "10.0.0.1 a"])[1];
        var entries = HostsFileContent.Parse(["# New", "# 10.0.0.1 a", "10.0.0.1 a"]);

        Assert.Same(entries[1], Assert.Single(HostsFileContent.Find(entries, [selected])));
    }

    [Fact]
    public void FindsTheChangedOneOfIdenticalLines()
    {
        var entries = HostsFileContent.Parse(["# 10.0.0.1    a", "# 10.0.0.1    a"]);
        var changed = new HostsFileEntry(false, "10.0.0.1", "a", "") { LineNumber = 1 };

        Assert.Same(entries[1], Assert.Single(HostsFileContent.Find(entries, [changed])));
    }

    [Fact]
    public void FindsNoEntryWithAnotherComment()
    {
        // The first line was removed by another program, so the other entry is in the same line now
        var removed = HostsFileContent.Parse(["10.0.0.1 a # test", "10.0.0.1 a # prod"])[0];

        Assert.Empty(HostsFileContent.Find(HostsFileContent.Parse(["10.0.0.1 a # prod"]), [removed]));
    }

    [Fact]
    public void FindsAllEntriesThatStillExist()
    {
        var oldEntries = HostsFileContent.Parse(["10.0.0.1 a", "10.0.0.1 a", "10.0.0.2 b", "10.0.0.3 c"]);
        var entries = HostsFileContent.Parse(["# 10.0.0.1 a", "# 10.0.0.1 a", "10.0.0.2 changed", "# 10.0.0.3 c"]);

        Assert.Equal([entries[0], entries[1], entries[3]], HostsFileContent.Find(entries, oldEntries));
        Assert.Empty(HostsFileContent.Find(entries, []));
    }

    [Fact]
    public void KeepsTheNewestBackupsAndOtherFiles()
    {
        string[] files = ["hosts", "hosts_b_20261224", "hosts_b_20261222", "hosts_b_20261223", "hosts_b_old", "hosts_b_20261224_1"];

        Assert.Equal(["hosts_b_20261222"], HostsFileContent.GetBackupsToDelete(files, "hosts_b", 2));
    }

    [Fact]
    public void OpenInUsesTheFirstHostname()
    {
        var target = new HostsFileEntry(true, "10.0.0.1", "a.local b.local", "").OpenInTarget;

        Assert.Equal("a.local", target.GetValue(ApplicationName.PingMonitor, OpenInValue.Host));
        Assert.Equal("10.0.0.1", target.GetValue(ApplicationName.DNSLookup, OpenInValue.IPAddress));
        Assert.Contains("a.local", target.GetValue(ApplicationName.WebConsole, OpenInValue.Host));
    }

    [Fact]
    public void IPAddressesAreComparedByValue()
    {
        var low = new HostsFileEntry(true, "10.0.0.2", "a", "");
        var high = new HostsFileEntry(true, "10.0.0.10", "a", "");

        Assert.True(HostsFileEntry.CompareIPAddresses(low, high) < 0);
        Assert.Equal(0, HostsFileEntry.CompareIPAddresses(low, low));

        var invalid = new HostsFileEntry(true, "192.168.008.009", "a", "");

        Assert.True(HostsFileEntry.CompareIPAddresses(invalid, low) < 0);
        Assert.True(HostsFileEntry.CompareIPAddresses(low, invalid) > 0);
        Assert.Equal(0, HostsFileEntry.CompareIPAddresses(invalid, invalid));
    }
}
