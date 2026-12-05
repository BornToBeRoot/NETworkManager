using System;
using System.Collections.Generic;
using System.Linq;

namespace NETworkManager.Models.RunCommand;

/// <summary>
///     Command of the run command dialog (e.g. "dnslookup" with the alias "dns"), which opens an application or the
///     settings.
/// </summary>
public sealed class RunCommandDefinition
{
    /// <summary>
    ///     Whether the command opens an application or the settings.
    /// </summary>
    public RunCommandType Type { get; init; }

    /// <summary>
    ///     Application to open (<see cref="ApplicationName.None" /> for the settings).
    /// </summary>
    public ApplicationName Application { get; init; }

    /// <summary>
    ///     Command (lowercase, e.g. "dnslookup").
    /// </summary>
    public string Command { get; init; }

    /// <summary>
    ///     Short forms of the command (lowercase, e.g. "dns", "nslookup").
    /// </summary>
    public IReadOnlyList<string> Aliases { get; init; } = [];

    /// <summary>
    ///     The command accepts a target (e.g. host, IP range, query).
    /// </summary>
    public bool SupportsTarget { get; init; }

    /// <summary>
    ///     The target is a host (or a list / range of hosts): a URL is converted to its host (e.g. "trace
    ///     https://borntoberoot.net/docs" traces "borntoberoot.net"), like a URL pasted into the host input.
    /// </summary>
    public bool TargetIsHost { get; init; }

    /// <summary>
    ///     The target is kept as typed (not converted to its hosts, see <see cref="TargetIsHost" />): the application
    ///     resolves it with the type, e.g. the Ping Monitor checks "ping https://borntoberoot.net/health" with HTTP(S)
    ///     and "ping https://borntoberoot.net/health icmp" the host with ICMP (see
    ///     <see cref="NETworkManager.Models.Network.PingMonitorTarget" />).
    /// </summary>
    public bool TargetKeepsHttpUrls { get; init; }

    /// <summary>
    ///     The command accepts a profile ("@name") instead of a target.
    /// </summary>
    public bool SupportsProfile { get; init; }

    /// <summary>
    ///     Second argument after the target (e.g. ports or DNS server).
    /// </summary>
    public RunCommandArgument Argument { get; init; }

    /// <summary>
    ///     Type keywords that can follow the target (lowercase, e.g. "a", "aaaa" for the DNS lookup).
    /// </summary>
    public IReadOnlyList<string> Types { get; init; } = [];

    /// <summary>
    ///     Type keywords after which another type keyword is the second argument (lowercase): the type is already set, so
    ///     the word can only be the argument, e.g. "tcp" of the Ping Monitor: "ping 10.0.0.1 tcp https" checks the port
    ///     profile "HTTPS" with TCP ("ping 10.0.0.1 https" is the protocol HTTPS).
    /// </summary>
    public IReadOnlyList<string> TypesWithKeywordArgument { get; init; } = [];

    /// <summary>
    ///     The type keyword is required and is the first word after the command (e.g. "lookup port 22"). The rest of the
    ///     input is the target, so it can contain spaces (e.g. "lookup oui Cisco Systems").
    /// </summary>
    public bool TypeBeforeTarget { get; init; }

    /// <summary>
    ///     Parts of the syntax of the arguments for the hint (e.g. "&lt;Hosts&gt;", "[DNS server]", "[Type]",
    ///     "@&lt;Profile&gt;"), empty if there are none.
    /// </summary>
    public IReadOnlyList<RunCommandSyntaxPart> SyntaxParts { get; init; } = [];

    /// <summary>
    ///     Syntax of the arguments (e.g. "&lt;Hosts&gt; [DNS server] [Type] | @&lt;Profile&gt;", or
    ///     "[@&lt;Profile&gt;]" without a target), empty if there are none.
    /// </summary>
    public string Syntax => string.Join(" ",
        SyntaxParts.Select(x => x.Kind == RunCommandSyntaxPartKind.Profile && SupportsTarget ? $"| {x.Text}" : x.Text));

    /// <summary>
    ///     Checks if the text is the command or one of its aliases (case-insensitive).
    /// </summary>
    /// <param name="text">Command text.</param>
    /// <returns>True if the text matches.</returns>
    public bool Matches(string text)
    {
        return string.Equals(Command, text, StringComparison.OrdinalIgnoreCase) ||
               Aliases.Any(x => string.Equals(x, text, StringComparison.OrdinalIgnoreCase));
    }
}
