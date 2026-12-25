using NETworkManager.Models.Firewall;
using Xunit;

namespace NETworkManager.Tests.Firewall;

public class FirewallScriptBuilderTests
{
    private static FirewallRule CreateRule() => new()
    {
        Id = "{1}",
        IsManaged = true,
        IsEnabled = true,
        Name = "Web",
        Protocol = FirewallProtocol.TCP,
        LocalPorts = [new FirewallPortSpecification(80), new FirewallPortSpecification(8080, 8090)],
        NetworkProfiles = [true, true, false]
    };

    [Fact]
    public void AddScript()
    {
        var rule = CreateRule();
        rule.Description = "Bob\u2019s rule";

        var script = FirewallScriptBuilder.BuildAddScript(rule);

        Assert.Contains("DisplayName   = 'NETworkManager_Web'", script);
        Assert.Contains("['LocalPort']  = @('80','8080-8090')", script);
        Assert.Contains("['Description'] = 'Bob\u2019\u2019s rule'", script);
        Assert.Contains("Profile       = 'Domain,Private'", script);
        Assert.DoesNotContain("RemotePort", script);
    }

    [Fact]
    public void AddScriptWithoutPortsForOtherProtocols()
    {
        var rule = CreateRule();
        rule.Protocol = FirewallProtocol.ICMPv4;

        Assert.DoesNotContain("LocalPort", FirewallScriptBuilder.BuildAddScript(rule));
    }

    [Fact]
    public void NoUpdateWithoutChanges()
    {
        Assert.Null(FirewallScriptBuilder.BuildUpdateParamsScript(CreateRule(), CreateRule()));
    }

    [Fact]
    public void OnlyChangedPropertiesAreUpdated()
    {
        var updated = CreateRule();
        updated.LocalPorts = [new FirewallPortSpecification(0, 1023)];

        var script = FirewallScriptBuilder.BuildUpdateParamsScript(CreateRule(), updated);

        Assert.Contains("$params['LocalPort'] = @('0-1023')", script);
        Assert.Equal(2, script.Trim().Split('\n').Length);
    }

    [Fact]
    public void PortsAreResetIfTheProtocolIsChanged()
    {
        var updated = CreateRule();
        updated.Protocol = FirewallProtocol.ICMPv4;

        var script = FirewallScriptBuilder.BuildUpdateParamsScript(CreateRule(), updated);

        Assert.Contains("$params['Protocol'] = 'ICMPv4'", script);
        Assert.Contains("$params['LocalPort'] = 'Any'", script);
        Assert.Contains("$params['RemotePort'] = 'Any'", script);
    }
}
