using System;
using System.Collections.Generic;
using System.Linq;
using NETworkManager.Models.Firewall;
using Xunit;

namespace NETworkManager.Tests.Firewall;

public class FirewallRuleParserTests
{
    /// <summary>
    /// Parses a TCP rule with the given values.
    /// </summary>
    private static FirewallRule Parse(params (string Name, string Value)[] values)
    {
        var rule = new Dictionary<string, string>
        {
            ["Id"] = "{1}", ["DisplayName"] = "NETworkManager_Web", ["Enabled"] = "True", ["SourceType"] = "Local",
            ["Direction"] = "Inbound", ["Action"] = "Allow", ["Protocol"] = "TCP", ["LocalPort"] = "Any",
            ["RemotePort"] = "Any", ["LocalAddress"] = "Any", ["RemoteAddress"] = "Any", ["Profile"] = "Any",
            ["InterfaceType"] = "Any", ["Program"] = "Any", ["Authentication"] = "NotRequired",
            ["Encryption"] = "NotRequired", ["DynamicTarget"] = "Any", ["Platform"] = "", ["HasAllFilters"] = "True"
        };

        foreach (var (name, value) in values)
            rule[name] = value;

        return FirewallRuleParser.Parse(name => rule.GetValueOrDefault(name));
    }

    [Fact]
    public void ParsesARule()
    {
        var rule = Parse(("LocalPort", "80,8080-8090"), ("RemoteAddress", "10.0.0.0/255.0.0.0,LocalSubnet"),
            ("Profile", "Domain, Private"), ("InterfaceType", "Wired"), ("Direction", "Outbound"));

        Assert.Equal("Web", rule.Name);
        Assert.True(rule.IsManaged);
        Assert.True(rule.IsEnabled);
        Assert.Equal(FirewallRuleDirection.Outbound, rule.Direction);
        Assert.Equal(FirewallRuleAction.Allow, rule.Action);
        Assert.Equal("80; 8080-8090", rule.LocalPortsDisplay);
        Assert.Null(rule.RemotePortsDisplay);
        Assert.Null(rule.LocalAddressesDisplay);
        Assert.Equal("10.0.0.0/8; LocalSubnet", rule.RemoteAddressesDisplay);
        Assert.Equal([true, true, false], rule.NetworkProfiles);
        Assert.Equal(FirewallInterfaceType.Wired, rule.InterfaceType);
        Assert.Null(rule.Program);
        Assert.False(rule.HasUnsupportedValues);
        Assert.False(rule.HasHiddenProperties);
    }

    [Fact]
    public void RuleOfAPolicyIsNotManaged()
    {
        var rule = Parse(("SourceType", "GroupPolicy"));

        Assert.False(rule.IsManaged);
        Assert.Equal("NETworkManager_Web", rule.Name);
    }

    [Fact]
    public void PortRangeFromZeroIsShown()
    {
        Assert.Equal("0-1023", Parse(("LocalPort", "0-1023")).LocalPortsDisplay);
    }

    [Theory]
    [InlineData("LocalPort", "RPC")]
    [InlineData("InterfaceType", "Wired, Wireless")]
    [InlineData("Protocol", "2")]
    [InlineData("Program", "System")]
    [InlineData("HasAllFilters", "False")]
    public void UnsupportedValues(string name, string value)
    {
        Assert.True(Parse((name, value)).HasUnsupportedValues);
    }

    [Fact]
    public void PortKeywordOfAnIcmpRuleIsIgnored()
    {
        // As returned by Windows for an ICMP echo request rule
        var rule = Parse(("Protocol", "ICMPv4"), ("LocalPort", "RPC"), ("IcmpType", "8"));

        Assert.False(rule.HasUnsupportedValues);
        Assert.Null(rule.LocalPortsDisplay);
        Assert.Equal(FirewallRuleHiddenProperties.IcmpTypes, rule.HiddenProperties);
    }

    [Theory]
    [InlineData("Service", "Dnscache", FirewallRuleHiddenProperties.Service)]
    [InlineData("PackageFamilyName", "App_1", FirewallRuleHiddenProperties.Package)]
    [InlineData("PolicyAppId", "App", FirewallRuleHiddenProperties.Package)]
    [InlineData("InterfaceAlias", "VPN", FirewallRuleHiddenProperties.InterfaceAlias)]
    [InlineData("Owner", "S-1-5-21-1", FirewallRuleHiddenProperties.Security)]
    [InlineData("Encryption", "Required", FirewallRuleHiddenProperties.Security)]
    [InlineData("RemoteDynamicKeywordAddresses", "{1}", FirewallRuleHiddenProperties.DynamicKeywordAddresses)]
    [InlineData("DynamicTarget", "WifiDirectDisplay", FirewallRuleHiddenProperties.DynamicTarget)]
    [InlineData("Platform", "10.0+", FirewallRuleHiddenProperties.Platform)]
    public void HiddenProperties(string name, string value, FirewallRuleHiddenProperties expected)
    {
        Assert.Equal(expected, Parse((name, value)).HiddenProperties);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("  ", "")]
    [InlineData("80", "80")]
    [InlineData("80; 443;8080 - 8090;", "80; 443; 8080-8090")]
    [InlineData("0-65535", "0-65535")]
    public void PortInput(string value, string expected)
    {
        Assert.True(FirewallRuleParser.AreValidPorts(value));
        Assert.Equal(expected, FirewallRule.PortsToString(FirewallRuleParser.ParsePortInput(value)));
    }

    [Theory]
    [InlineData("80 81")]
    [InlineData("1-2-3")]
    [InlineData("80; abc")]
    [InlineData("90-80")]
    [InlineData("65536")]
    [InlineData("-5")]
    [InlineData("5--3")]
    [InlineData(";")]
    public void InvalidPortInputNeverMeansAllPorts(string value)
    {
        Assert.False(FirewallRuleParser.AreValidPorts(value));
        Assert.Throws<FormatException>(() => FirewallRuleParser.ParsePortInput(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Any")]
    [InlineData("10.0.0.1; 10.0.0.0/8;10.0.0.0/255.0.0.0")]
    [InlineData("10.0.0.9-10.0.0.10")]
    [InlineData("fe80::1; 2001:db8::/32; 2001:db8::1-2001:db8::ff")]
    public void ValidAddresses(string value)
    {
        Assert.True(FirewallRuleParser.AreValidAddresses(value, false));
        Assert.True(FirewallRuleParser.AreValidAddresses(value, true));
    }

    [Theory]
    [InlineData("LocalSubnet")]
    [InlineData("localsubnet4; DNS")]
    public void KeywordsAreOnlyValidForRemoteAddresses(string value)
    {
        Assert.True(FirewallRuleParser.AreValidAddresses(value, false));
        Assert.False(FirewallRuleParser.AreValidAddresses(value, true));
    }

    [Theory]
    [InlineData("10")]
    [InlineData("192.168.1")]
    [InlineData("192.168.1/24")]
    [InlineData("10.0.0.50-10.0.0.1")]
    [InlineData("10.0.0.1-2001:db8::1")]
    [InlineData("Any; 10.0.0.1")]
    [InlineData("Any4")]
    [InlineData("4")]
    [InlineData("10.0.0.0/33")]
    [InlineData("[::1]:80")]
    [InlineData(";")]
    [InlineData("server")]
    public void InvalidAddresses(string value)
    {
        Assert.False(FirewallRuleParser.AreValidAddresses(value, false));
    }

    [Fact]
    public void AddressInput()
    {
        Assert.Empty(FirewallRuleParser.ParseAddressInput(null));
        Assert.Empty(FirewallRuleParser.ParseAddressInput("Any"));
        Assert.Equal(["10.0.0.0/8", "LocalSubnet"], FirewallRuleParser.ParseAddressInput("10.0.0.0/255.0.0.0; LocalSubnet;").ToArray());
    }
}
