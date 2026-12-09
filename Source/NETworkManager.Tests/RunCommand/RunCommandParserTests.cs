using NETworkManager.Models;
using NETworkManager.Models.RunCommand;
using Xunit;

namespace NETworkManager.Tests.RunCommand;

public class RunCommandParserTests
{
    private static readonly RunCommandDefinition[] Commands =
    [
        new()
        {
            Type = RunCommandType.Application, Application = ApplicationName.PingMonitor, Command = "pingmonitor",
            Aliases = ["ping"], SupportsTarget = true, TargetIsHost = true, TargetKeepsHttpUrls = true,
            SupportsProfile = true, Argument = RunCommandArgument.Port, Types = ["icmp", "tcp", "http", "https"],
            TypesWithKeywordArgument = ["tcp"],
            SyntaxParts =
            [
                RunCommandSyntaxPart.Required(RunCommandSyntaxPartKind.Target, "Hosts"),
                RunCommandSyntaxPart.Optional(RunCommandSyntaxPartKind.Argument, "Port | Port profile"),
                RunCommandSyntaxPart.Profile("Profile")
            ]
        },
        new()
        {
            Type = RunCommandType.Application, Application = ApplicationName.RemoteDesktop, Command = "remotedesktop",
            Aliases = ["rdp"], SupportsTarget = true, SupportsProfile = true
        },
        new()
        {
            Type = RunCommandType.Application, Application = ApplicationName.DNSLookup, Command = "dnslookup",
            Aliases = ["dns", "nslookup"], SupportsTarget = true, TargetIsHost = true, SupportsProfile = true,
            Argument = RunCommandArgument.DNSServer, Types = ["a", "aaaa", "cname", "ptr"],
            SyntaxParts =
            [
                RunCommandSyntaxPart.Required(RunCommandSyntaxPartKind.Target, "Hosts"),
                RunCommandSyntaxPart.Optional(RunCommandSyntaxPartKind.Argument, "DNS server"),
                RunCommandSyntaxPart.Optional(RunCommandSyntaxPartKind.Type, "Type"),
                RunCommandSyntaxPart.Profile("Profile")
            ]
        },
        new()
        {
            Type = RunCommandType.Application, Application = ApplicationName.PortScanner, Command = "portscanner",
            Aliases = ["portscan"], SupportsTarget = true, SupportsProfile = true, Argument = RunCommandArgument.Ports
        },
        new()
        {
            Type = RunCommandType.Application, Application = ApplicationName.SubnetCalculator,
            Command = "subnetcalculator", Aliases = ["subnet"], SupportsTarget = true,
            Argument = RunCommandArgument.Subnet
        },
        new()
        {
            Type = RunCommandType.Application, Application = ApplicationName.Lookup, Command = "lookup",
            SupportsTarget = true, Types = ["oui", "port"], TypeBeforeTarget = true
        },
        // Mode keyword (see RunCommandManager)
        new()
        {
            Type = RunCommandType.Application, Application = ApplicationName.Traceroute, Command = "traceroute",
            Aliases = ["trace", "tracert"], SupportsTarget = true, TargetIsHost = true, SupportsProfile = true,
            Types = ["trace", "continuous"]
        },
        new() { Type = RunCommandType.Application, Application = ApplicationName.Firewall, Command = "firewall" },
        // No target, but a profile (optional)
        new()
        {
            Type = RunCommandType.Application, Application = ApplicationName.NetworkInterface,
            Command = "networkinterface", SupportsProfile = true,
            SyntaxParts = [RunCommandSyntaxPart.OptionalProfile("Profile")]
        },
        new() { Type = RunCommandType.Setting, Command = "settings" }
    ];

    private static RunCommandParseResult Parse(string input)
    {
        return RunCommandParser.Parse(input, Commands);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Empty(string input)
    {
        var result = Parse(input);

        Assert.Equal(RunCommandParseError.Empty, result.Error);
        Assert.Equal(RunCommandPosition.Command, result.Position);
    }

    [Theory]
    [InlineData("ping", "pingmonitor")]
    [InlineData("PING", "pingmonitor")]
    [InlineData("nslookup", "dnslookup")]
    [InlineData("dnslookup", "dnslookup")]
    public void CommandAndAliases(string input, string command)
    {
        var result = Parse(input);

        Assert.Equal(command, result.Command.Command);
        Assert.Equal(RunCommandParseError.None, result.Error);
        Assert.Equal(RunCommandPosition.Command, result.Position);
        Assert.Equal(input, result.CurrentWord);
    }

    [Fact]
    public void UnknownCommand()
    {
        var result = Parse("pin 10.0.0.1");

        Assert.Null(result.Command);
        Assert.Equal(RunCommandParseError.UnknownCommand, result.Error);
        Assert.Equal("pin", result.ErrorValue);
    }

    [Fact]
    public void CommandWithoutTarget()
    {
        var result = Parse("ping ");

        Assert.Equal(RunCommandParseError.None, result.Error);
        Assert.Null(result.Target);
        Assert.Equal(RunCommandPosition.Target, result.Position);
        Assert.Equal("ping ", result.InputBeforeCurrentWord);
    }

    [Fact]
    public void Target()
    {
        var result = Parse("ping 10.0.0.1");

        Assert.Equal("10.0.0.1", result.Target);
        Assert.Equal(RunCommandPosition.Target, result.Position);
        Assert.Equal("10.0.0.1", result.CurrentWord);
        Assert.Equal("ping ", result.InputBeforeCurrentWord);
    }

    [Theory]
    [InlineData("ping 10.0.0.1; 10.0.0.2")]
    [InlineData("ping 10.0.0.1 ;10.0.0.2")]
    [InlineData("ping 10.0.0.1 ; 10.0.0.2")]
    public void ListWithWhitespace(string input)
    {
        var result = Parse(input);

        Assert.Equal("10.0.0.1;10.0.0.2", result.Target);
        Assert.Equal(RunCommandParseError.None, result.Error);
    }

    [Theory]
    [InlineData("dns borntoberoot.net 1.1.1.1 cname")]
    [InlineData("dns borntoberoot.net CNAME 1.1.1.1")]
    public void DNSServerAndTypeInAnyOrder(string input)
    {
        var result = Parse(input);

        Assert.Equal("borntoberoot.net", result.Target);
        Assert.Equal("1.1.1.1", result.Argument);
        Assert.Equal("cname", result.Type);
        Assert.Equal(RunCommandParseError.None, result.Error);
    }

    // A configured DNS server (by name) after the type, e.g. for a reverse lookup
    [Fact]
    public void DNSServerNameAfterType()
    {
        var result = Parse("dns 1.1.1.1 PTR Cloudflare");

        Assert.Equal("1.1.1.1", result.Target);
        Assert.Equal("ptr", result.Type);
        Assert.Equal("Cloudflare", result.Argument);
        Assert.Equal(RunCommandParseError.None, result.Error);
    }

    [Theory]
    [InlineData("dns borntoberoot.net \"Google Public DNS\" aaaa")]
    [InlineData("dns borntoberoot.net aaaa \"Google Public DNS\"")]
    public void QuotedArgument(string input)
    {
        var result = Parse(input);

        Assert.Equal("Google Public DNS", result.Argument);
        Assert.Equal("aaaa", result.Type);
        Assert.Equal(RunCommandParseError.None, result.Error);
    }

    [Fact]
    public void OpenQuoteIsTheWordThatIsBeingTyped()
    {
        // Whitespace in an open quote doesn't start a new word.
        var result = Parse("dns borntoberoot.net \"Google ");

        Assert.Equal(RunCommandPosition.Argument, result.Position);
        Assert.Equal("Google ", result.CurrentWord);
        Assert.Equal("dns borntoberoot.net ", result.InputBeforeCurrentWord);
    }

    [Fact]
    public void CompletionKeepsQuotes()
    {
        var result = Parse("dns borntoberoot.net \"Google Public DNS\" aa");

        Assert.Equal("aa", result.CurrentWord);
        Assert.Equal("dns borntoberoot.net \"Google Public DNS\" ", result.InputBeforeCurrentWord);
    }

    [Theory]
    [InlineData("rdp @\"Web Server 01\"")]
    [InlineData("rdp \"@Web Server 01\"")]
    public void QuotedProfileName(string input)
    {
        var result = Parse(input);

        Assert.Equal("Web Server 01", result.ProfileName);
    }

    [Fact]
    public void TextAfterAQuotedProfileName()
    {
        var result = Parse("rdp @\"Web Server\" x");

        Assert.Equal("Web Server", result.ProfileName);
        Assert.Equal(RunCommandParseError.UnknownArgument, result.Error);
        Assert.Equal("x", result.ErrorValue);
    }

    [Fact]
    public void ListThatIsBeingTyped()
    {
        // "; " is the separator of a list that is still being typed, not the end of the target.
        var result = Parse("ping 10.0.0.1; ");

        Assert.Equal(RunCommandPosition.Target, result.Position);
        Assert.Equal("10.0.0.1;", result.Target);
        Assert.Equal("ping ", result.InputBeforeCurrentWord);
    }

    [Fact]
    public void SemicolonInQuotesIsKept()
    {
        var result = Parse("dns borntoberoot.net \"DNS ; Server\"");

        Assert.Equal("DNS ; Server", result.Argument);
    }

    [Fact]
    public void HostsAndType()
    {
        var result = Parse("dns 1.1.1.1; 1.0.0.1 ptr");

        Assert.Equal("1.1.1.1;1.0.0.1", result.Target);
        Assert.Equal("ptr", result.Type);
        Assert.Null(result.Argument);
    }

    [Fact]
    public void PortsWithWhitespace()
    {
        var result = Parse("portscan 10.0.0.1; 10.0.0.2 22; 80; 443");

        Assert.Equal("10.0.0.1;10.0.0.2", result.Target);
        Assert.Equal("22;80;443", result.Argument);
        Assert.Equal(RunCommandParseError.None, result.Error);
    }

    [Theory]
    [InlineData("portscan 10.8.0.1 \"DNS (via TCP)\";Webs")]
    [InlineData("portscan 10.8.0.1 \"DNS (via TCP)\" ; Webs")]
    public void ListWithAQuotedEntry(string input)
    {
        // A value in quotes is an entry of the list, not a word on its own
        var result = Parse(input);

        Assert.Equal("DNS (via TCP);Webs", result.Argument);
        Assert.Equal("DNS (via TCP);Webs", result.CurrentWord);
        Assert.Equal("\"DNS (via TCP)\";Webs", result.CurrentToken);
        Assert.Equal("portscan 10.8.0.1 ", result.InputBeforeCurrentWord);
        Assert.Equal(RunCommandParseError.None, result.Error);
    }

    [Fact]
    public void ListWithAQuotedEntryAndType()
    {
        var result = Parse("dns borntoberoot.net \"Google Public DNS\";1.1.1.1 aaaa");

        Assert.Equal("Google Public DNS;1.1.1.1", result.Argument);
        Assert.Equal("aaaa", result.Type);
    }

    [Theory]
    [InlineData("dns borntoberoot.net \"Google Public DNS\";cloudflare;9.9.9.9 aaaa")]
    [InlineData("dns borntoberoot.net \"Google Public DNS\"; cloudflare; 9.9.9.9 aaaa")]
    [InlineData("dns borntoberoot.net aaaa \"Google Public DNS\" ; cloudflare;9.9.9.9")]
    public void DNSServerListWithNamesAndType(string input)
    {
        // Several DNS servers: names (one in quotes) and an IP address, the type before or after them
        var result = Parse(input);

        Assert.Equal("borntoberoot.net", result.Target);
        Assert.Equal("Google Public DNS;cloudflare;9.9.9.9", result.Argument);
        Assert.Equal("aaaa", result.Type);
        Assert.Equal(RunCommandParseError.None, result.Error);
    }

    [Fact]
    public void DNSServerListThatIsBeingTyped()
    {
        // Completion of the entry after the last ";", the entries before as typed
        var result = Parse("dns borntoberoot.net \"Google Public DNS\";clo");

        Assert.Equal(RunCommandPosition.Argument, result.Position);
        Assert.Equal("Google Public DNS;clo", result.CurrentWord);
        Assert.Equal("\"Google Public DNS\";clo", result.CurrentToken);
        Assert.Equal("dns borntoberoot.net ", result.InputBeforeCurrentWord);
    }

    [Fact]
    public void ListInAnOpenQuote()
    {
        var result = Parse("portscan 10.8.0.1 \"DNS (via TCP); Webs");

        Assert.Equal("DNS (via TCP); Webs", result.CurrentWord);
        Assert.Equal("\"DNS (via TCP); Webs", result.CurrentToken);
    }

    [Fact]
    public void TargetThatLooksLikeAType()
    {
        // The second word is always the target.
        var result = Parse("dns a");

        Assert.Equal("a", result.Target);
        Assert.Null(result.Type);
    }

    [Theory]
    [InlineData("ping 10.0.0.1", "10.0.0.1", null)]
    [InlineData("ping 10.0.0.1 443", "10.0.0.1", "443")]
    [InlineData("ping 10.0.0.1 443/tcp", "10.0.0.1", "443/tcp")]
    [InlineData("ping 10.0.0.1; 10.0.0.2 ssh", "10.0.0.1;10.0.0.2", "ssh")]
    [InlineData("ping 10.0.0.1 \"WinRM (HTTPS)\"", "10.0.0.1", "WinRM (HTTPS)")]
    public void PingWithPort(string input, string target, string port)
    {
        // Ping Monitor: a port or port profile after the hosts (TCP); optional (ICMP)
        var result = Parse(input);

        Assert.Equal(RunCommandParseError.None, result.Error);
        Assert.Equal(target, result.Target);
        Assert.Equal(port, result.Argument);
    }

    [Theory]
    [InlineData("rdp 10.0.0.1 foo", "foo")]
    [InlineData("dns borntoberoot.net 1.1.1.1 8.8.8.8", "8.8.8.8")]
    [InlineData("dns borntoberoot.net a aaaa 1.1.1.1", "aaaa")]
    public void UnknownArgument(string input, string unknown)
    {
        var result = Parse(input);

        Assert.Equal(RunCommandParseError.UnknownArgument, result.Error);
        Assert.Equal(unknown, result.ErrorValue);
    }

    [Theory]
    [InlineData("firewall 10.0.0.1")]
    [InlineData("settings general")]
    public void NoArguments(string input)
    {
        var result = Parse(input);

        Assert.Equal(RunCommandParseError.NoArguments, result.Error);
    }

    [Fact]
    public void NoArgumentsCurrentWordIsTheLastWord()
    {
        var result = Parse("settings foo ba");

        Assert.Equal("ba", result.CurrentWord);
        Assert.Equal("settings foo ", result.InputBeforeCurrentWord);
    }

    [Theory]
    [InlineData("ping @dns-01", "dns-01")]
    [InlineData("ping @Web Server 01", "Web Server 01")]
    [InlineData("ping   @Web Server 01  ", "Web Server 01")]
    [InlineData("ping @a;b", "a;b")]
    public void Profile(string input, string profileName)
    {
        var result = Parse(input);

        Assert.Equal(profileName, result.ProfileName);
        Assert.Null(result.Target);
        Assert.Equal(RunCommandParseError.None, result.Error);
        Assert.Equal(RunCommandPosition.Target, result.Position);
    }

    [Fact]
    public void ProfileWithoutName()
    {
        var result = Parse("ping @");

        Assert.Equal(string.Empty, result.ProfileName);
        Assert.Equal(RunCommandParseError.MissingProfileName, result.Error);
        Assert.Equal("@", result.CurrentWord);
    }

    [Fact]
    public void ProfileNotSupported()
    {
        var result = Parse("settings @dns-01");

        Assert.Equal(RunCommandParseError.NoProfiles, result.Error);
    }

    [Fact]
    public void HostWithAtSign()
    {
        // "@" is only a profile at the start of the target (e.g. "ssh admin@server01").
        var result = Parse("ping admin@server01");

        Assert.Equal("admin@server01", result.Target);
        Assert.Null(result.ProfileName);
    }

    [Theory]
    [InlineData("dns borntoberoot.net ", RunCommandPosition.Argument, "", "dns borntoberoot.net ")]
    [InlineData("dns borntoberoot.net aa", RunCommandPosition.Argument, "aa", "dns borntoberoot.net ")]
    [InlineData("dns borntoberoot.net 1.1.1.1 cn", RunCommandPosition.Argument, "cn", "dns borntoberoot.net 1.1.1.1 ")]
    [InlineData("dns border", RunCommandPosition.Target, "border", "dns ")]
    public void PositionForSuggestions(string input, RunCommandPosition position, string currentWord, string before)
    {
        var result = Parse(input);

        Assert.Equal(position, result.Position);
        Assert.Equal(currentWord, result.CurrentWord);
        Assert.Equal(before, result.InputBeforeCurrentWord);
    }

    [Theory]
    [InlineData("subnet 10.0.0.0/24", "10.0.0.0/24", null)]
    [InlineData("subnet 10.0.0.0/16 /24", "10.0.0.0/16", "/24")]
    [InlineData("subnet 10.0.0.0/24 10.0.1.0/24", "10.0.0.0/24", "10.0.1.0/24")]
    public void SubnetWithNewSubnetmaskOrSubnet2(string input, string target, string argument)
    {
        var result = Parse(input);

        Assert.Equal(RunCommandParseError.None, result.Error);
        Assert.Equal(target, result.Target);
        Assert.Equal(argument, result.Argument);
    }

    [Theory]
    [InlineData("lookup port 22", "port", "22")]
    [InlineData("lookup PORT 22; 80; ssh", "port", "22;80;ssh")]
    [InlineData("lookup oui 00:11:22", "oui", "00:11:22")]
    [InlineData("lookup oui Cisco Systems", "oui", "Cisco Systems")]
    [InlineData("lookup oui \"Cisco Systems\"", "oui", "Cisco Systems")]
    [InlineData("lookup port", "port", null)]
    public void TypeBeforeTarget(string input, string type, string target)
    {
        var result = Parse(input);

        Assert.Equal(RunCommandParseError.None, result.Error);
        Assert.Equal(type, result.Type);
        Assert.Equal(target, result.Target);
    }

    [Theory]
    [InlineData("lookup po", "po")]
    [InlineData("lookup foo 22", "foo")]
    public void TypeBeforeTargetUnknownType(string input, string unknown)
    {
        var result = Parse(input);

        Assert.Null(result.Type);
        Assert.Equal(RunCommandParseError.UnknownArgument, result.Error);
        Assert.Equal(unknown, result.ErrorValue);
    }

    [Fact]
    public void TypeBeforeTargetNoProfiles()
    {
        var result = Parse("lookup @server");

        Assert.Equal(RunCommandParseError.NoProfiles, result.Error);
    }

    [Theory]
    [InlineData("lookup ", RunCommandPosition.Type, "", "lookup ")]
    [InlineData("lookup po", RunCommandPosition.Type, "po", "lookup ")]
    [InlineData("lookup port ", RunCommandPosition.Target, "", "lookup port ")]
    [InlineData("lookup port 2", RunCommandPosition.Target, "2", "lookup port ")]
    [InlineData("lookup oui Cisco Sys", RunCommandPosition.Target, "Cisco Sys", "lookup oui ")]
    public void TypeBeforeTargetPositionForSuggestions(string input, RunCommandPosition position, string currentWord,
        string before)
    {
        var result = Parse(input);

        Assert.Equal(position, result.Position);
        Assert.Equal(currentWord, result.CurrentWord);
        Assert.Equal(before, result.InputBeforeCurrentWord);
    }

    [Fact]
    public void Syntax()
    {
        var result = Parse("dns ");

        Assert.Equal("<Hosts> [DNS server] [Type] | @<Profile>", result.Command.Syntax);
    }

    [Fact]
    public void SyntaxProfileWithoutTarget()
    {
        Assert.Equal("[@<Profile>]", Parse("networkinterface ").Command.Syntax);
    }

    [Theory]
    [InlineData("networkinterface @home", "home")]
    [InlineData("networkinterface @Home Office", "Home Office")]
    public void ProfileWithoutTarget(string input, string profileName)
    {
        var result = Parse(input);

        Assert.Equal(RunCommandParseError.None, result.Error);
        Assert.Equal(profileName, result.ProfileName);
        Assert.Null(result.Target);
    }

    [Theory]
    [InlineData("networkinterface home")]
    [InlineData("networkinterface 10.0.0.1 ")]
    public void ProfileWithoutTargetNeedsAt(string input)
    {
        var result = Parse(input);

        Assert.Equal(RunCommandParseError.OnlyProfile, result.Error);
        Assert.Equal("networkinterface", result.ErrorValue);
    }

    [Fact]
    public void ProfileWithoutTargetNotSupported()
    {
        Assert.Equal(RunCommandParseError.NoProfiles, Parse("firewall @home").Error);
    }

    [Theory]
    [InlineData("dns", null)]
    [InlineData("dns ", RunCommandSyntaxPartKind.Target)]
    [InlineData("dns border", RunCommandSyntaxPartKind.Target)]
    [InlineData("dns @web", RunCommandSyntaxPartKind.Profile)]
    [InlineData("dns borntoberoot.net ", RunCommandSyntaxPartKind.Argument)]
    [InlineData("dns borntoberoot.net 1.1", RunCommandSyntaxPartKind.Argument)]
    // The DNS server comes before the type, unless a complete type is typed.
    [InlineData("dns borntoberoot.net aa", RunCommandSyntaxPartKind.Argument)]
    [InlineData("dns borntoberoot.net c", RunCommandSyntaxPartKind.Argument)]
    [InlineData("dns borntoberoot.net aaaa", RunCommandSyntaxPartKind.Type)]
    [InlineData("dns borntoberoot.net 1.1.1.1 c", RunCommandSyntaxPartKind.Type)]
    [InlineData("dns borntoberoot.net 1.1.1.1 ", RunCommandSyntaxPartKind.Type)]
    [InlineData("dns borntoberoot.net aaaa ", RunCommandSyntaxPartKind.Argument)]
    [InlineData("dns borntoberoot.net 1.1.1.1 aaaa ", null)]
    [InlineData("lookup ", RunCommandSyntaxPartKind.Type)]
    [InlineData("lookup port 2", RunCommandSyntaxPartKind.Target)]
    [InlineData("portscan 10.0.0.1 ", RunCommandSyntaxPartKind.Argument)]
    [InlineData("networkinterface ", RunCommandSyntaxPartKind.Profile)]
    [InlineData("networkinterface @ho", RunCommandSyntaxPartKind.Profile)]
    public void CurrentSyntaxPart(string input, RunCommandSyntaxPartKind? part)
    {
        Assert.Equal(part, Parse(input).CurrentSyntaxPart);
    }

    [Theory]
    [InlineData("dns https://borntoberoot.net/docs", "borntoberoot.net")]
    [InlineData("dns https://borntoberoot.net;10.0.0.1 aaaa", "borntoberoot.net;10.0.0.1")]
    // A ";" in the path of a URL belongs to the URL.
    [InlineData("dns https://borntoberoot.net/cart;jsessionid=1", "borntoberoot.net")]
    // What follows a URL with a path belongs to it (a link is one entry).
    [InlineData("dns https://borntoberoot.net/docs;10.0.0.1", "borntoberoot.net")]
    [InlineData("dns borntoberoot.net", "borntoberoot.net")]
    // Not a host command: the URL is kept (validated by the application).
    [InlineData("subnet https://borntoberoot.net", "https://borntoberoot.net")]
    public void UrlTargetOfHostCommand(string input, string target)
    {
        Assert.Equal(target, Parse(input).Target);
    }

    [Theory]
    // The Ping Monitor keeps the target as typed: it is resolved with the type (PingMonitorTarget)
    [InlineData("ping https://borntoberoot.net/health", "https://borntoberoot.net/health")]
    [InlineData("ping https://example.com:8006/test;http://10.0.0.1:8080", "https://example.com:8006/test;http://10.0.0.1:8080")]
    [InlineData("ping https://google.com;1.1.1.1", "https://google.com;1.1.1.1")]
    [InlineData("ping github.com;https://github.com", "github.com;https://github.com")]
    [InlineData("ping ssh://server-01", "ssh://server-01")]
    [InlineData("ping 10.0.0.1", "10.0.0.1")]
    public void HttpUrlTargetOfPingMonitor(string input, string target)
    {
        Assert.Equal(target, Parse(input).Target);
    }

    [Theory]
    // The protocol as type (case-insensitive), before or after the port; a type is matched before a port profile
    [InlineData("ping proxmox-01.internal https 8006", "proxmox-01.internal", "8006", "https")]
    [InlineData("ping proxmox-01.internal 8006 HTTPS", "proxmox-01.internal", "8006", "https")]
    [InlineData("ping 10.0.0.1 https", "10.0.0.1", null, "https")]
    [InlineData("ping https://borntoberoot.net/docs icmp", "https://borntoberoot.net/docs", null, "icmp")]
    [InlineData("ping server-01 tcp 22", "server-01", "22", "tcp")]
    [InlineData("ping server-01 22", "server-01", "22", null)]
    public void ProtocolTypeOfPingMonitor(string input, string target, string argument, string type)
    {
        var result = Parse(input);

        Assert.Equal(target, result.Target);
        Assert.Equal(argument, result.Argument);
        Assert.Equal(type, result.Type);
        Assert.Equal(RunCommandParseError.None, result.Error);
    }

    [Theory]
    // After tcp, a protocol word is the port (profile): "tcp https" = the port profile HTTPS, also as typed
    [InlineData("ping server-01 tcp https", "https")]
    [InlineData("ping server-01 TCP HTTPS", "HTTPS")]
    [InlineData("ping server-01 tcp http", "http")]
    public void ProtocolTypeOfPingMonitor_KeywordAfterTcpIsThePort(string input, string argument)
    {
        var result = Parse(input);

        Assert.Equal(RunCommandParseError.None, result.Error);
        Assert.Equal("tcp", result.Type);
        Assert.Equal(argument, result.Argument);
    }

    [Theory]
    // Two protocols (the first is not tcp), or a third word after "tcp https"
    [InlineData("ping server-01 https tcp", "tcp")]
    [InlineData("ping server-01 http https", "https")]
    [InlineData("ping server-01 icmp tcp", "tcp")]
    [InlineData("ping server-01 tcp https http", "http")]
    [InlineData("ping server-01 tcp 22 https", "https")]
    public void ProtocolTypeOfPingMonitor_TwoTypesIsAnUnknownArgument(string input, string unknown)
    {
        var result = Parse(input);

        Assert.Equal(RunCommandParseError.UnknownArgument, result.Error);
        Assert.Equal(unknown, result.ErrorValue);
    }

    [Theory]
    [InlineData("trace 1.1.1.1 continuous", "continuous")]
    [InlineData("tracert 1.1.1.1 CONTINUOUS", "continuous")]
    [InlineData("trace 1.1.1.1 trace", "trace")]
    [InlineData("trace 1.1.1.1", null)]
    public void ModeOfTraceroute(string input, string mode)
    {
        var result = Parse(input);

        Assert.Equal(RunCommandParseError.None, result.Error);
        Assert.Equal("1.1.1.1", result.Target);
        Assert.Equal(mode, result.Type);
    }

    [Fact]
    public void ModeOfTracerouteWithoutHostIsTheHost()
    {
        // The mode follows the host: a single word is the host (a host can be named like a mode)
        var result = Parse("trace continuous");

        Assert.Equal("continuous", result.Target);
        Assert.Null(result.Type);
    }

    [Fact]
    public void TwoModesOfTracerouteIsAnUnknownArgument()
    {
        var result = Parse("trace 1.1.1.1 continuous trace");

        Assert.Equal(RunCommandParseError.UnknownArgument, result.Error);
        Assert.Equal("trace", result.ErrorValue);
    }

    [Fact]
    public void TypeKeywordAfterTypeOfOtherCommandsIsAnUnknownArgument()
    {
        // Only the commands that allow it (the Ping Monitor after tcp)
        var result = Parse("dns example.com a aaaa");

        Assert.Equal(RunCommandParseError.UnknownArgument, result.Error);
        Assert.Equal("aaaa", result.ErrorValue);
    }
}
