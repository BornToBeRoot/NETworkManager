using NETworkManager.Models.Network;
using NETworkManager.Profiles;
using Xunit;
using PingMonitorProfile = NETworkManager.Profiles.Application.PingMonitor;

namespace NETworkManager.Tests.Profiles;

/// <summary>
///     Protocol and port of a profile in the Ping Monitor: profile, then group, otherwise the input; port profiles of
///     the Ping Monitor referenced by their ID like the ports of the Port Scanner.
/// </summary>
public class PingMonitorProfileTests
{
    private static readonly PingMonitorPortProfileInfo Https = new("HTTPS", 443);

    [Fact]
    public void NoOverrideKeepsTheInput()
    {
        var result = PingMonitorProfile.GetMethodAndPort(new ProfileInfo(), new GroupInfo("Group"), [Https],
            out var notFound);

        Assert.Equal((null, null), result);
        Assert.False(notFound);
    }

    [Fact]
    public void ProfileWithoutGroupKeepsTheInput()
    {
        Assert.Equal((null, null), PingMonitorProfile.GetMethodAndPort(new ProfileInfo(), null, [Https], out _));
    }

    [Fact]
    public void GroupOverride()
    {
        var group = new GroupInfo("Group")
            { PingMonitor_OverrideMethod = true, PingMonitor_Method = HostMonitorMethod.TCP, PingMonitor_Port = 22 };

        Assert.Equal((HostMonitorMethod.TCP, "22"),
            PingMonitorProfile.GetMethodAndPort(new ProfileInfo(), group, [Https], out _));
    }

    [Fact]
    public void ProfileOverridesTheGroup()
    {
        var profile = new ProfileInfo { PingMonitor_OverrideMethod = true, PingMonitor_Method = HostMonitorMethod.ICMP };
        var group = new GroupInfo("Group")
            { PingMonitor_OverrideMethod = true, PingMonitor_Method = HostMonitorMethod.TCP, PingMonitor_Port = 22 };

        // ICMP has no port
        Assert.Equal((HostMonitorMethod.ICMP, null),
            PingMonitorProfile.GetMethodAndPort(profile, group, [Https], out _));
    }

    [Fact]
    public void PortProfileIsFoundAfterARename()
    {
        var profile = CreateTcpProfile("HTTPS");
        var renamed = new PingMonitorPortProfileInfo { Id = Https.Id, Name = "Web (TLS)", Port = 443 };

        var (_, port) = PingMonitorProfile.GetMethodAndPort(profile, null, [renamed], out var notFound);

        Assert.Equal("Web (TLS)", port);
        Assert.False(notFound);
    }

    [Fact]
    public void PortProfileNotFoundUsesTheSavedPort()
    {
        // E.g. a profile file from another computer: the port profiles are saved in the settings
        var profile = CreateTcpProfile("HTTPS");

        var (method, port) = PingMonitorProfile.GetMethodAndPort(profile, null, [], out var notFound);

        Assert.Equal(HostMonitorMethod.TCP, method);
        Assert.Equal("443", port);
        Assert.True(notFound);
    }

    [Fact]
    public void CheckText()
    {
        var group = new GroupInfo("Group")
            { PingMonitor_OverrideMethod = true, PingMonitor_Method = HostMonitorMethod.TCP, PingMonitor_Port = 22 };
        var icmp = new ProfileInfo { PingMonitor_OverrideMethod = true, PingMonitor_Method = HostMonitorMethod.ICMP };

        Assert.Null(PingMonitorProfile.GetCheckText(new ProfileInfo(), null, [Https]));
        Assert.Equal("22/tcp", PingMonitorProfile.GetCheckText(new ProfileInfo(), group, [Https]));
        Assert.Equal("icmp", PingMonitorProfile.GetCheckText(icmp, group, [Https]));
        Assert.Equal("HTTPS · 443/tcp", PingMonitorProfile.GetCheckText(CreateTcpProfile("HTTPS"), group, [Https]));

        // TCP whose port profile is missing and without a saved port: still shown as TCP
        var noPort = new ProfileInfo
        {
            PingMonitor_OverrideMethod = true, PingMonitor_Method = HostMonitorMethod.TCP, PingMonitor_Port = 0,
            PingMonitor_PortInput = System.Guid.NewGuid().ToString("B")
        };
        Assert.Equal("tcp", PingMonitorProfile.GetCheckText(noPort, null, [Https]));
    }

    private static ProfileInfo CreateTcpProfile(string portInput)
    {
        var (port, input) = PingMonitorPortProfile.Encode(portInput, [Https]);

        return new ProfileInfo
        {
            PingMonitor_OverrideMethod = true, PingMonitor_Method = HostMonitorMethod.TCP, PingMonitor_Port = port,
            PingMonitor_PortInput = input
        };
    }
}
