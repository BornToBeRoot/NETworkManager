using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Firewall;

/// <summary>
/// Builds the PowerShell scripts to add and change rules (see <see cref="Firewall"/>).
/// </summary>
public static class FirewallScriptBuilder
{
    /// <summary>
    /// Builds the PowerShell hashtable <c>$params</c> for <c>Set-NetFirewallRule</c> with all properties
    /// that differ between <paramref name="original"/> and <paramref name="updated"/>.
    /// </summary>
    /// <param name="original">The rule as it was loaded.</param>
    /// <param name="updated">The rule with the new properties.</param>
    /// <returns>The script, or <see langword="null"/> if no property was changed.</returns>
    public static string BuildUpdateParamsScript(FirewallRule original, FirewallRule updated)
    {
        var sb = new StringBuilder();

        void Add(string key, string value) => sb.AppendLine($"$params['{key}'] = {value}");

        if (!string.Equals(original.Name, updated.Name, StringComparison.Ordinal))
        {
            var prefix = original.IsManaged ? Firewall.RuleIdentifier : string.Empty;
            Add("NewDisplayName", $"'{prefix}{PowerShellHelper.EscapeSingleQuotes(updated.Name)}'");
        }

        if (original.IsEnabled != updated.IsEnabled)
            Add("Enabled", $"'{(updated.IsEnabled ? "True" : "False")}'");

        if (!string.Equals(original.Description ?? string.Empty, updated.Description ?? string.Empty, StringComparison.Ordinal))
            Add("Description", $"'{PowerShellHelper.EscapeSingleQuotes(updated.Description ?? string.Empty)}'");

        if (original.Direction != updated.Direction)
            Add("Direction", $"'{updated.Direction}'");

        if (original.Action != updated.Action)
            Add("Action", $"'{updated.Action}'");

        var protocolChanged = original.Protocol != updated.Protocol;

        if (protocolChanged)
        {
            Add("Protocol", $"'{GetProtocolString(updated.Protocol)}'");

            // ICMP types (e.g. set in the Windows Firewall management console) are only valid for the ICMP protocol
            // they were set for, so they are reset if the protocol is changed (otherwise the change could be rejected)
            Add("IcmpType", "'Any'");
        }

        // Ports are only allowed for TCP / UDP, so they are reset to "Any" if the protocol is changed to another one
        var portsAllowed = updated.Protocol is FirewallProtocol.TCP or FirewallProtocol.UDP;

        if (protocolChanged || PortsChanged(original.LocalPorts, updated.LocalPorts))
            Add("LocalPort", portsAllowed && updated.LocalPorts.Count > 0
                ? ToPsArray(updated.LocalPorts.Select(p => p.ToString()))
                : "'Any'");

        if (protocolChanged || PortsChanged(original.RemotePorts, updated.RemotePorts))
            Add("RemotePort", portsAllowed && updated.RemotePorts.Count > 0
                ? ToPsArray(updated.RemotePorts.Select(p => p.ToString()))
                : "'Any'");

        if (AddressesChanged(original.LocalAddresses, updated.LocalAddresses))
            Add("LocalAddress", updated.LocalAddresses.Count > 0 ? ToPsArray(updated.LocalAddresses) : "'Any'");

        if (AddressesChanged(original.RemoteAddresses, updated.RemoteAddresses))
            Add("RemoteAddress", updated.RemoteAddresses.Count > 0 ? ToPsArray(updated.RemoteAddresses) : "'Any'");

        if (!string.Equals(original.Program?.Name, updated.Program?.Name, StringComparison.OrdinalIgnoreCase))
            Add("Program", updated.Program != null && !string.IsNullOrWhiteSpace(updated.Program.Name)
                ? $"'{PowerShellHelper.EscapeSingleQuotes(updated.Program.Name)}'"
                : "'Any'");

        if (original.InterfaceType != updated.InterfaceType)
            Add("InterfaceType", $"'{GetInterfaceTypeString(updated.InterfaceType)}'");

        if (!original.NetworkProfiles.SequenceEqual(updated.NetworkProfiles))
            Add("Profile", $"'{GetProfileString(updated.NetworkProfiles)}'");

        if (sb.Length == 0)
            return null;

        return "$params = @{}" + Environment.NewLine + sb;
    }

    /// <summary>
    /// Indicates whether the ports differ (in the given order).
    /// </summary>
    private static bool PortsChanged(List<FirewallPortSpecification> original, List<FirewallPortSpecification> updated) =>
        FirewallRule.PortsToString(original, ',', false) != FirewallRule.PortsToString(updated, ',', false);

    /// <summary>
    /// Indicates whether the addresses differ (in the given order, case-insensitive).
    /// </summary>
    private static bool AddressesChanged(List<string> original, List<string> updated) =>
        !string.Equals(string.Join(",", original), string.Join(",", updated), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Builds the PowerShell script that calls <c>New-NetFirewallRule</c> with all
    /// properties from <paramref name="rule"/>.
    /// </summary>
    /// <param name="rule">
    /// The firewall rule whose properties are used to build the script.
    /// </param>
    public static string BuildAddScript(FirewallRule rule)
    {
        var sb = new StringBuilder();
        sb.AppendLine("$params = @{");
        sb.AppendLine($"    DisplayName   = '{Firewall.RuleIdentifier}{PowerShellHelper.EscapeSingleQuotes(rule.Name)}'");
        sb.AppendLine($"    Enabled       = '{(rule.IsEnabled ? "True" : "False")}'");
        sb.AppendLine($"    Direction     = '{rule.Direction}'");
        sb.AppendLine($"    Action        = '{rule.Action}'");
        sb.AppendLine($"    Protocol      = '{GetProtocolString(rule.Protocol)}'");
        sb.AppendLine($"    InterfaceType = '{GetInterfaceTypeString(rule.InterfaceType)}'");
        sb.AppendLine($"    Profile       = '{GetProfileString(rule.NetworkProfiles)}'");
        sb.AppendLine("}");

        if (!string.IsNullOrWhiteSpace(rule.Description))
            sb.AppendLine($"$params['Description'] = '{PowerShellHelper.EscapeSingleQuotes(rule.Description)}'");

        if (rule.Protocol is FirewallProtocol.TCP or FirewallProtocol.UDP)
        {
            if (rule.LocalPorts.Count > 0)
                sb.AppendLine($"$params['LocalPort']  = {ToPsArray(rule.LocalPorts.Select(p => p.ToString()))}");

            if (rule.RemotePorts.Count > 0)
                sb.AppendLine($"$params['RemotePort'] = {ToPsArray(rule.RemotePorts.Select(p => p.ToString()))}");
        }

        if (rule.LocalAddresses.Count > 0)
            sb.AppendLine($"$params['LocalAddress']  = {ToPsArray(rule.LocalAddresses)}");

        if (rule.RemoteAddresses.Count > 0)
            sb.AppendLine($"$params['RemoteAddress'] = {ToPsArray(rule.RemoteAddresses)}");

        if (rule.Program != null && !string.IsNullOrWhiteSpace(rule.Program.Name))
            sb.AppendLine($"$params['Program'] = '{PowerShellHelper.EscapeSingleQuotes(rule.Program.Name)}'");

        sb.AppendLine("New-NetFirewallRule @params");

        return sb.ToString();
    }

    /// <summary>
    /// Builds a PowerShell array literal (e.g. <c>@('80','443','8080-8090')</c>) from the given values.
    /// New-NetFirewallRule parameters such as -LocalPort and -LocalAddress are typed as
    /// <c>String[]</c>; passing a single comma-joined string would be interpreted as one
    /// element and rejected, so we emit a real array.
    /// </summary>
    /// <param name="values">The values to embed into the array literal.</param>
    public static string ToPsArray(IEnumerable<string> values) =>
        $"@({string.Join(",", values.Select(v => $"'{PowerShellHelper.EscapeSingleQuotes(v)}'"))})";

    /// <summary>
    /// Maps a <see cref="FirewallProtocol"/> value to the string accepted by
    /// <c>New-NetFirewallRule -Protocol</c>.
    /// </summary>
    /// <param name="protocol">The protocol to convert.</param>
    private static string GetProtocolString(FirewallProtocol protocol) => protocol switch
    {
        FirewallProtocol.Any => "Any",
        FirewallProtocol.TCP => "TCP",
        FirewallProtocol.UDP => "UDP",
        FirewallProtocol.ICMPv4 => "ICMPv4",
        FirewallProtocol.ICMPv6 => "ICMPv6",
        // Only TCP, UDP, ICMPv4 and ICMPv6 are documented as names, all other protocols are passed by number
        FirewallProtocol.GRE => "47",
        FirewallProtocol.L2TP => "115",
        _ => ((int)protocol).ToString()
    };

    /// <summary>
    /// Maps a <see cref="FirewallInterfaceType"/> value to the string accepted by
    /// <c>New-NetFirewallRule -InterfaceType</c>.
    /// </summary>
    /// <param name="interfaceType">The interface type to convert.</param>
    private static string GetInterfaceTypeString(FirewallInterfaceType interfaceType) => interfaceType switch
    {
        FirewallInterfaceType.Wired => "Wired",
        FirewallInterfaceType.Wireless => "Wireless",
        FirewallInterfaceType.RemoteAccess => "RemoteAccess",
        _ => "Any"
    };

    /// <summary>
    /// Converts the three-element network-profile boolean array (Domain, Private, Public)
    /// to the comma-separated profile string accepted by <c>New-NetFirewallRule -Profile</c>.
    /// All-false or all-true both map to <c>"Any"</c>.
    /// </summary>
    /// <param name="profiles">Three-element boolean array (Domain=0, Private=1, Public=2).</param>
    private static string GetProfileString(bool[] profiles)
    {
        if (profiles == null || profiles.Length < 3 || profiles.All(p => p) || profiles.All(p => !p))
            return "Any";

        var parts = new List<string>(3);
        if (profiles[0]) parts.Add("Domain");
        if (profiles[1]) parts.Add("Private");
        if (profiles[2]) parts.Add("Public");

        return parts.Count == 0 ? "Any" : string.Join(",", parts);
    }
}
