using NETworkManager.Models.Network;
using NETworkManager.Profiles;
using NETworkManager.Settings;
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

    [Fact]
    public void HttpOptions_SettingsWithoutOverride()
    {
        var settings = new SettingsInfo { PingMonitor_HTTPStatusCodes = "200", PingMonitor_HTTPMethod = HttpCheckMethod.HEAD };

        var options = PingMonitorProfile.GetHttpOptions(new ProfileInfo(), new GroupInfo("Group"), settings);

        Assert.Equal("200", options.StatusCodes);
        Assert.Equal(HttpCheckMethod.HEAD, options.Method);
    }

    [Fact]
    public void HttpOptions_GroupOverridesTheSettings()
    {
        var group = new GroupInfo("Group")
        {
            PingMonitor_OverrideHttpOptions = true, PingMonitor_HttpStatusCodes = "200-299; 401",
            PingMonitor_HttpIgnoreCertificateErrors = true, PingMonitor_HttpContent = "OK"
        };

        var options = PingMonitorProfile.GetHttpOptions(new ProfileInfo(), group, new SettingsInfo());

        Assert.Equal("200-299; 401", options.StatusCodes);
        Assert.True(options.IgnoreCertificateErrors);
        Assert.Equal("OK", options.Content);
    }

    [Fact]
    public void HttpOptions_ProfileOverridesTheGroupAsAWhole()
    {
        var profile = new ProfileInfo { PingMonitor_OverrideHttpOptions = true, PingMonitor_HttpFollowRedirects = false };
        var group = new GroupInfo("Group") { PingMonitor_OverrideHttpOptions = true, PingMonitor_HttpContent = "OK" };
        var settings = new SettingsInfo { PingMonitor_HTTPContent = "Maintenance" };

        var options = PingMonitorProfile.GetHttpOptions(profile, group, settings);

        // No merge: the empty text of the profile means no content check
        Assert.False(options.FollowRedirects);
        Assert.False(options.HasContentCheck);
        Assert.Equal("200-399", options.StatusCodes);
    }

    [Theory]
    // A URL without placeholder is used as it is
    [InlineData("https://example.com:8006/test", "server-01", "https://example.com:8006/test")]
    // {{Host}} (case-insensitive) is the host of the profile, also with port and path; empty = https://{{Host}}
    [InlineData("https://{{Host}}:8006/api/health", "server-01", "https://server-01:8006/api/health")]
    [InlineData("http://{{host}}", "server-01", "http://server-01")]
    [InlineData(null, "server-01", "https://server-01")]
    [InlineData("", "10.0.0.1; 2001:db8::1", "https://10.0.0.1; https://[2001:db8::1]")]
    [InlineData("https://{{Host}}", null, null)]
    // A range or subnet can't be a URL: kept, the validation shows the error
    [InlineData(null, "10.0.0.0/24; server-01", "10.0.0.0/24; https://server-01")]
    public void Url(string url, string host, string expected)
    {
        var profile = new ProfileInfo { PingMonitor_Url = url, PingMonitor_Host = host };

        Assert.Equal(expected, PingMonitorProfile.GetUrl(profile));
    }

    [Fact]
    public void CheckTextOfHttp()
    {
        // Without host / URL: the method
        var profile = new ProfileInfo { PingMonitor_OverrideMethod = true, PingMonitor_Method = HostMonitorMethod.HTTP };

        Assert.Equal("http(s)", PingMonitorProfile.GetCheckText(profile, null, [Https]));

        // The scheme of the URL, with the overridden options of the profile or the group
        profile.PingMonitor_Url = "http://10.0.0.1:8080/health";

        Assert.Equal("http", PingMonitorProfile.GetCheckText(profile, null, [Https]));

        var group = new GroupInfo("Group")
            { PingMonitor_OverrideHttpOptions = true, PingMonitor_HttpStatusCodes = "200-299" };

        Assert.Equal("http · GET · 200-299", PingMonitorProfile.GetCheckText(profile, group, [Https]));
    }
}
