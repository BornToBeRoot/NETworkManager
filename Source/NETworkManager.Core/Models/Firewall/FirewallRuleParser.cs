using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using NETworkManager.Models.Network;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Firewall;

/// <summary>
/// Parses the rules returned by PowerShell (see <see cref="Firewall"/>) and the ports / addresses entered by the user.
/// </summary>
public static class FirewallRuleParser
{
    /// <summary>
    /// Address keywords of the Windows Firewall.
    /// </summary>
    private static readonly string[] AddressKeywords =
    [
        "Any", "LocalSubnet", "DNS", "DHCP", "WINS", "DefaultGateway",
        "Internet", "Intranet", "IntranetRemoteAccess", "PlayToDevice", "CaptivePortal"
    ];

    /// <summary>
    /// Creates a <see cref="FirewallRule"/> from the values returned by PowerShell.
    /// </summary>
    /// <param name="get">Gets a value of the rule by its name, <see langword="null"/> if there is none.</param>
    public static FirewallRule Parse(Func<string, string> get)
    {
        var displayName = get("DisplayName") ?? string.Empty;
        var source = ParseSource(get("SourceType"));

        // Rules from a policy can't be changed locally, even if they have the NETworkManager prefix
        var isManaged = source == FirewallRuleSource.Local &&
                        displayName.StartsWith(Firewall.RuleIdentifier, StringComparison.Ordinal);

        // Windows returns port keywords for other protocols too (e.g. "RPC" for ICMP echo requests)
        var protocol = ParseProtocol(get("Protocol"));
        var hasPorts = protocol is FirewallProtocol.TCP or FirewallProtocol.UDP;

        var program = get("Program");

        return new FirewallRule
        {
            Id = get("Id") ?? string.Empty,
            IsEnabled = string.Equals(get("Enabled"), "True", StringComparison.OrdinalIgnoreCase),
            IsManaged = isManaged,
            Source = source,
            Name = isManaged ? displayName[Firewall.RuleIdentifier.Length..] : displayName,
            Description = get("Description") ?? string.Empty,
            Direction = ParseDirection(get("Direction")),
            Action = ParseAction(get("Action")),
            Protocol = protocol,
            LocalPorts = ParsePorts(hasPorts ? get("LocalPort") : null, ',', out var localPortKeywords),
            LocalPortKeywords = localPortKeywords,
            RemotePorts = ParsePorts(hasPorts ? get("RemotePort") : null, ',', out var remotePortKeywords),
            RemotePortKeywords = remotePortKeywords,
            LocalAddresses = ParseAddresses(get("LocalAddress")),
            RemoteAddresses = ParseAddresses(get("RemoteAddress")),
            NetworkProfiles = ParseProfile(get("Profile")),
            InterfaceType = ParseInterfaceType(get("InterfaceType"), out var interfaceTypeRaw),
            InterfaceTypeRaw = interfaceTypeRaw,
            HiddenProperties = ParseHiddenProperties(get),
            IsIncomplete = !string.Equals(get("HasAllFilters"), "True", StringComparison.OrdinalIgnoreCase),
            Program = string.IsNullOrWhiteSpace(program) || program.Equals("Any", StringComparison.OrdinalIgnoreCase)
                ? null
                : new FirewallRuleProgram(program)
        };
    }

    /// <summary>
    /// Parses a PowerShell direction string (e.g. <c>"Outbound"</c>) to a
    /// <see cref="FirewallRuleDirection"/> value. Defaults to <see cref="FirewallRuleDirection.Inbound"/>.
    /// </summary>
    /// <param name="value">
    /// The raw string value returned by PowerShell.
    /// </param>
    private static FirewallRuleDirection ParseDirection(string value)
    {
        return value switch
        {
            "Outbound" => FirewallRuleDirection.Outbound,
            _ => FirewallRuleDirection.Inbound,
        };
    }

    /// <summary>
    /// Parses a PowerShell action string (e.g. <c>"Allow"</c>) to a
    /// <see cref="FirewallRuleAction"/> value. Defaults to <see cref="FirewallRuleAction.Block"/>.
    /// </summary>
    /// <param name="value">
    /// The raw string value returned by PowerShell.
    /// </param>
    private static FirewallRuleAction ParseAction(string value)
    {
        return value switch
        {
            "Allow" => FirewallRuleAction.Allow,
            _ => FirewallRuleAction.Block,
        };
    }

    /// <summary>
    /// Parses a PowerShell protocol string (e.g. <c>"TCP"</c>, <c>"Any"</c>) to a
    /// <see cref="FirewallProtocol"/> value. Numeric protocol numbers are also accepted.
    /// Defaults to <see cref="FirewallProtocol.Any"/> for unrecognized values.
    /// </summary>
    /// <param name="value">
    /// The raw string value returned by PowerShell.
    /// </param>
    private static FirewallProtocol ParseProtocol(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Equals("Any", StringComparison.OrdinalIgnoreCase))
            return FirewallProtocol.Any;

        return value.ToUpperInvariant() switch
        {
            "TCP" => FirewallProtocol.TCP,
            "UDP" => FirewallProtocol.UDP,
            "ICMPV4" => FirewallProtocol.ICMPv4,
            "ICMPV6" => FirewallProtocol.ICMPv6,
            "GRE" => FirewallProtocol.GRE,
            "L2TP" => FirewallProtocol.L2TP,
            _ => int.TryParse(value, out var proto) ? (FirewallProtocol)proto : FirewallProtocol.Any,
        };
    }

    /// <summary>
    /// Parses a separated port string (e.g. <c>"80,443,8080-8090"</c>) to a list of
    /// <see cref="FirewallPortSpecification"/> objects.
    /// Returns an empty list when the value is blank or <c>"Any"</c>.
    /// Entries that are not a port or port range are never skipped, because an empty list means all ports:
    /// Port keywords (e.g. <c>"RPC"</c>, <c>"RPCEPMap"</c>, <c>"IPHTTPSIn"</c>), which are used by
    /// Windows built-in rules but are not supported by NETworkManager, are returned in <paramref name="keywords"/>.
    /// </summary>
    /// <param name="value">
    /// The port string returned by PowerShell or entered by the user.
    /// </param>
    /// <param name="separator">Separator of the entries.</param>
    /// <param name="keywords">
    /// The port keywords found in <paramref name="value"/>.
    /// </param>
    public static List<FirewallPortSpecification> ParsePorts(string value, char separator, out List<string> keywords)
    {
        var list = new List<FirewallPortSpecification>();
        keywords = [];

        if (string.IsNullOrWhiteSpace(value) || value.Equals("Any", StringComparison.OrdinalIgnoreCase))
            return list;

        foreach (var token in value.Split(separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var range = token.Split('-');

            if (range.Length == 2 && TryParsePort(range[0], out var start) && TryParsePort(range[1], out var end) &&
                start <= end)
                list.Add(new FirewallPortSpecification(start, end));
            else if (TryParsePort(token, out var port))
                list.Add(new FirewallPortSpecification(port));
            else
                keywords.Add(token);
        }

        return list;
    }

    /// <summary>
    /// Parses a port. Windows also accepts port 0 (e.g. <c>0-1023</c>).
    /// </summary>
    private static bool TryParsePort(string value, out int port) =>
        int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port) && port <= 65535;

    /// <summary>
    /// Parses ports entered by the user (e.g. <c>"80; 443; 8080-8090"</c>), see <see cref="AreValidPorts"/>.
    /// </summary>
    /// <param name="value">Ports entered by the user, separated by <c>;</c>.</param>
    /// <exception cref="FormatException">Thrown if an entry is not a port or port range.</exception>
    public static List<FirewallPortSpecification> ParsePortInput(string value)
    {
        var ports = ParsePorts(value, ';', out var invalidEntries);

        // Never skip an entry: no ports means all ports
        if (!AreValidPorts(value))
            throw new FormatException($"Invalid port: {string.Join("; ", invalidEntries)}");

        return ports;
    }

    /// <summary>
    /// Checks ports entered by the user, separated by <c>;</c>: ports or port ranges (e.g. <c>"80; 443; 8080-8090"</c>).
    /// Empty means all ports.
    /// </summary>
    /// <param name="value">Ports entered by the user.</param>
    public static bool AreValidPorts(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return true;

        return ParsePorts(value, ';', out var invalidEntries).Count > 0 && invalidEntries.Count == 0;
    }

    /// <summary>
    /// Parses addresses entered by the user (e.g. <c>"192.168.1.0/24; LocalSubnet"</c>), see
    /// <see cref="AreValidAddresses"/>. Returns an empty list for <c>"Any"</c>.
    /// </summary>
    /// <param name="value">Addresses entered by the user, separated by <c>;</c>.</param>
    public static List<string> ParseAddressInput(string value) => ParseAddresses(value?.Replace(';', ','));

    /// <summary>
    /// Parses a PowerShell profile string (e.g. <c>"Domain, Private"</c>) to a
    /// three-element boolean array in the order Domain, Private, Public.
    /// <c>"Any"</c> and <c>"All"</c> set all three entries to <see langword="true"/>.
    /// </summary>
    /// <param name="value">
    /// The raw profile string returned by PowerShell.
    /// </param>
    private static bool[] ParseProfile(string value)
    {
        var profiles = new bool[3];

        if (string.IsNullOrWhiteSpace(value))
            return profiles;

        if (value.Equals("Any", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            profiles[0] = profiles[1] = profiles[2] = true;
            return profiles;
        }

        foreach (var token in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (token)
            {
                case "Domain": profiles[0] = true; break;
                case "Private": profiles[1] = true; break;
                case "Public": profiles[2] = true; break;
            }
        }

        return profiles;
    }

    /// <summary>
    /// Parses a comma-separated address string (e.g. <c>"192.168.1.0/24,LocalSubnet"</c>) to a
    /// list of address strings. PowerShell returns IPv4 subnets in subnet-mask notation
    /// (e.g. <c>10.8.0.0/255.255.0.0</c>); these are normalized back to CIDR. IPv6 subnets
    /// are already returned in CIDR notation by PowerShell and are passed through unchanged.
    /// Returns an empty list when the value is blank or <c>"Any"</c>.
    /// </summary>
    /// <param name="value">
    /// The raw comma-separated address string returned by PowerShell.
    /// </param>
    public static List<string> ParseAddresses(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Equals("Any", StringComparison.OrdinalIgnoreCase))
            return [];

        var addresses = new List<string>();

        foreach (var token in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var slashIndex = token.IndexOf('/');

            if (slashIndex > 0)
            {
                var maskPart = token[(slashIndex + 1)..];

                if (RegexHelper.SubnetmaskRegex().IsMatch(maskPart) && IPAddress.TryParse(maskPart, out var mask))
                {
                    addresses.Add($"{token[..slashIndex]}/{Subnetmask.ConvertSubnetmaskToCidr(mask)}");
                    continue;
                }
            }

            addresses.Add(token);
        }

        return addresses;
    }

    /// <summary>
    /// Determines the <see cref="FirewallRuleHiddenProperties"/> of a rule. A restriction is set if its value
    /// is not empty and not <c>"Any"</c> (authentication / encryption: not <c>"NotRequired"</c>).
    /// </summary>
    /// <param name="get">Gets a value of the rule returned by PowerShell.</param>
    private static FirewallRuleHiddenProperties ParseHiddenProperties(Func<string, string> get)
    {
        static bool IsSet(string value) =>
            !string.IsNullOrWhiteSpace(value) && !value.Equals("Any", StringComparison.OrdinalIgnoreCase);

        static bool IsRequired(string value) =>
            !string.IsNullOrWhiteSpace(value) && !value.Equals("NotRequired", StringComparison.OrdinalIgnoreCase);

        var properties = FirewallRuleHiddenProperties.None;

        if (IsSet(get("IcmpType")))
            properties |= FirewallRuleHiddenProperties.IcmpTypes;

        if (IsSet(get("Service")))
            properties |= FirewallRuleHiddenProperties.Service;

        if (IsSet(get("Package")) || IsSet(get("PackageFamilyName")) || IsSet(get("PolicyAppId")))
            properties |= FirewallRuleHiddenProperties.Package;

        if (IsSet(get("InterfaceAlias")))
            properties |= FirewallRuleHiddenProperties.InterfaceAlias;

        if (IsSet(get("LocalUser")) || IsSet(get("RemoteUser")) || IsSet(get("RemoteMachine")) ||
            IsSet(get("Owner")) ||
            IsRequired(get("Authentication")) || IsRequired(get("Encryption")))
            properties |= FirewallRuleHiddenProperties.Security;

        if (IsSet(get("RemoteDynamicKeywordAddresses")))
            properties |= FirewallRuleHiddenProperties.DynamicKeywordAddresses;

        if (IsSet(get("DynamicTarget")))
            properties |= FirewallRuleHiddenProperties.DynamicTarget;

        if (IsSet(get("Platform")))
            properties |= FirewallRuleHiddenProperties.Platform;

        return properties;
    }

    /// <summary>
    /// Parses a PowerShell policy store source type string (e.g. <c>"Local"</c>, <c>"GroupPolicy"</c>) to a
    /// <see cref="FirewallRuleSource"/> value. Defaults to <see cref="FirewallRuleSource.Local"/> if empty
    /// and to <see cref="FirewallRuleSource.Other"/> for other sources (e.g. <c>"Dynamic"</c>, <c>"Hardcoded"</c>).
    /// </summary>
    /// <param name="value">
    /// The raw string value returned by PowerShell.
    /// </param>
    private static FirewallRuleSource ParseSource(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return FirewallRuleSource.Local;

        return value switch
        {
            "Local" => FirewallRuleSource.Local,
            "GroupPolicy" => FirewallRuleSource.GroupPolicy,
            "MDM" => FirewallRuleSource.MDM,
            _ => FirewallRuleSource.Other,
        };
    }

    /// <summary>
    /// Parses a PowerShell interface-type string (e.g. <c>"Wired"</c>) to a
    /// <see cref="FirewallInterfaceType"/> value. Defaults to <see cref="FirewallInterfaceType.Any"/>.
    /// A combination of interface types (e.g. <c>"Wired, Wireless"</c>) is not supported by NETworkManager;
    /// in this case <see cref="FirewallInterfaceType.Any"/> is returned and the raw value is returned in
    /// <paramref name="raw"/>. A combination of all interface types is the same as <c>"Any"</c>.
    /// </summary>
    /// <param name="value">
    /// The raw string value returned by PowerShell.
    /// </param>
    /// <param name="raw">
    /// The raw value if it is an unsupported combination of interface types; otherwise, <see langword="null"/>.
    /// </param>
    private static FirewallInterfaceType ParseInterfaceType(string value, out string raw)
    {
        raw = null;

        if (value != null && value.Contains(','))
        {
            var types = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            if (!(types.Contains("Wired") && types.Contains("Wireless") && types.Contains("RemoteAccess")))
                raw = value;

            return FirewallInterfaceType.Any;
        }

        return value switch
        {
            "Wired" => FirewallInterfaceType.Wired,
            "Wireless" => FirewallInterfaceType.Wireless,
            "RemoteAccess" => FirewallInterfaceType.RemoteAccess,
            _ => FirewallInterfaceType.Any,
        };
    }

    /// <summary>
    /// Checks addresses entered by the user, separated by <c>;</c>: IPv4 / IPv6 addresses, subnets (e.g.
    /// <c>10.0.0.0/8</c> or <c>10.0.0.0/255.0.0.0</c>), ranges (e.g. <c>10.0.0.1-10.0.0.10</c>) and keywords (e.g.
    /// <c>LocalSubnet</c>, except <c>Any</c> also for IPv4 / IPv6 only, e.g. <c>LocalSubnet4</c>). <c>Any</c> is only valid
    /// alone, empty means any address.
    /// </summary>
    /// <param name="value">Addresses entered by the user.</param>
    /// <param name="isLocalAddress">Local addresses: Windows only accepts the keyword <c>Any</c>.</param>
    public static bool AreValidAddresses(string value, bool isLocalAddress)
    {
        if (string.IsNullOrWhiteSpace(value))
            return true;

        var entries = value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (entries.Any(IsAny))
            return entries.Length == 1;

        return entries.Length > 0 && entries.All(entry => (!isLocalAddress && IsAddressKeyword(entry)) || IsAddressSubnetOrRange(entry));
    }

    private static bool IsAny(string value) => value.Equals("Any", StringComparison.OrdinalIgnoreCase);

    private static bool IsAddressKeyword(string value) =>
        AddressKeywords.Contains(value, StringComparer.OrdinalIgnoreCase) ||
        (value[^1] is '4' or '6' && !IsAny(value[..^1]) &&
         AddressKeywords.Contains(value[..^1], StringComparer.OrdinalIgnoreCase));

    private static bool IsAddressSubnetOrRange(string value)
    {
        var subnet = value.Split('/');

        if (subnet.Length == 2)
        {
            if (!TryParseAddress(subnet[0], out var address))
                return false;

            var isIPv4 = address.AddressFamily == AddressFamily.InterNetwork;

            return (isIPv4 && RegexHelper.SubnetmaskRegex().IsMatch(subnet[1])) ||
                   (int.TryParse(subnet[1], out var prefix) && prefix >= 0 && prefix <= (isIPv4 ? 32 : 128));
        }

        var range = value.Split('-');

        if (range.Length == 2)
            return TryParseAddress(range[0], out var start) && TryParseAddress(range[1], out var end) &&
                   start.AddressFamily == end.AddressFamily && IPAddressHelper.CompareIPAddresses(start, end) <= 0;

        return TryParseAddress(value, out _);
    }

    /// <summary>
    /// Parses an IP address. <see cref="IPAddress.TryParse(string, out IPAddress)"/> also accepts short forms (e.g. <c>10</c>
    /// or <c>192.168.1</c>) and IPv6 addresses with a port.
    /// </summary>
    private static bool TryParseAddress(string value, out IPAddress address) =>
        IPAddress.TryParse(value, out address) &&
        (address.AddressFamily == AddressFamily.InterNetwork
            ? RegexHelper.IPv4AddressRegex().IsMatch(value)
            : !value.Contains('['));
}
