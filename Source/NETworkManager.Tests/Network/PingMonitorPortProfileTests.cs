using System.Linq;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

/// <summary>
///     Port of the TCP checks of the Ping Monitor: one port ("443" or "443/tcp") or the name of a port profile.
/// </summary>
public class PingMonitorPortProfileTests
{
    private static readonly PingMonitorPortProfileInfo Https = new("HTTPS", 443);
    private static readonly PingMonitorPortProfileInfo Ssh = new("SSH", 22);

    [Theory]
    [InlineData("443", 443)]
    [InlineData("443/tcp", 443)]
    [InlineData(" 22/TCP ", 22)]
    [InlineData("443 /tcp", 443)]
    [InlineData("65535", 65535)]
    public void TryParsePort_Valid(string text, int expected)
    {
        Assert.True(PingMonitorPortProfile.TryParsePort(text, out var port));
        Assert.Equal(expected, port);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("65536")]
    [InlineData("443/udp")]
    [InlineData("22; 443")]
    [InlineData("1-1024")]
    [InlineData("HTTPS")]
    public void TryParsePort_Invalid(string text)
    {
        Assert.False(PingMonitorPortProfile.TryParsePort(text, out _));
    }

    [Fact]
    public void Format_PortWithProtocol()
    {
        Assert.Equal("443/tcp", PingMonitorPortProfile.Format(443));
    }

    [Theory]
    [InlineData("HTTPS", true)]
    [InlineData("WinRM (HTTPS)", true)]
    [InlineData("443", false)]
    [InlineData("443/tcp", false)]
    [InlineData(" ", false)]
    public void IsValidName(string name, bool expected)
    {
        // A name is entered instead of a port, so it must not be one
        Assert.Equal(expected, PingMonitorPortProfile.IsValidName(name));
    }

    [Theory]
    [InlineData("443", 443)]
    [InlineData("3389/tcp", 3389)]
    [InlineData("https", 443)]
    [InlineData(" SSH ", 22)]
    public void TryResolvePort_PortOrName(string input, int expected)
    {
        Assert.True(PingMonitorPortProfile.TryResolvePort(input, [Https, Ssh], out var port));
        Assert.Equal(expected, port);
    }

    [Theory]
    [InlineData("Webserver")]
    [InlineData("80; 443")]
    [InlineData("")]
    public void TryResolvePort_Invalid(string input)
    {
        Assert.False(PingMonitorPortProfile.TryResolvePort(input, [Https, Ssh], out _));
    }

    [Fact]
    public void TryResolvePort_PortProfileWithInvalidPort()
    {
        // E.g. a hand-edited settings file: the port profile is no valid input (a TCP probe needs 1 - 65535)
        Assert.False(PingMonitorPortProfile.TryResolvePort("broken", [new PingMonitorPortProfileInfo("broken", 0)], out _));
        Assert.False(PingMonitorPortProfile.TryResolvePort("big", [new PingMonitorPortProfileInfo("big", 70000)], out _));
    }

    [Theory]
    [InlineData("+80")]
    [InlineData("-1")]
    [InlineData("8 0")]
    public void TryParsePort_RejectsSignsAndSpacesInTheNumber(string text)
    {
        // The dialog validates and reads the port with this parser
        Assert.False(PingMonitorPortProfile.TryParsePort(text, out _));
    }

    [Fact]
    public void Encode_PortProfileIsReferencedByItsId()
    {
        var (port, portInput) = PingMonitorPortProfile.Encode("https", [Https]);

        Assert.Equal(443, port);
        Assert.Equal(Https.Id.ToString("B"), portInput);
    }

    [Fact]
    public void Encode_PortHasNoReference()
    {
        Assert.Equal((8443, null), PingMonitorPortProfile.Encode("8443/tcp", [Https]));
    }

    [Fact]
    public void Decode_CurrentNameOrSavedPort()
    {
        var (port, portInput) = PingMonitorPortProfile.Encode("HTTPS", [Https]);
        var renamed = new PingMonitorPortProfileInfo { Id = Https.Id, Name = "Web (TLS)", Port = 443 };

        Assert.Equal("Web (TLS)", PingMonitorPortProfile.Decode(port, portInput, [renamed], out var notFound));
        Assert.False(notFound);

        Assert.Equal("443", PingMonitorPortProfile.Decode(port, portInput, [], out notFound));
        Assert.True(notFound);

        Assert.Null(PingMonitorPortProfile.Decode(0, null, [], out _));
    }

    [Theory]
    [InlineData(null, "icmp")]
    [InlineData("", "icmp")]
    [InlineData("443", "tcp")]
    [InlineData("443/tcp", "tcp")]
    [InlineData("https", "tcp (443/tcp)")]
    [InlineData("unknown", "tcp")]
    public void GetProtocolText(string portInput, string expected)
    {
        // Run command: the protocol below the input (ping 1.1.1.1 -> icmp, ping 1.1.1.1 443 -> tcp)
        Assert.Equal(expected, PingMonitorPortProfile.GetProtocolText(portInput, [Https]));
    }

    [Fact]
    public void DefaultList_UniqueValidNamesAndPorts()
    {
        var list = PingMonitorPortProfile.GetDefaultList();

        Assert.All(list, x => Assert.True(PingMonitorPortProfile.IsValidName(x.Name)));
        Assert.Equal(list.Count, list.Select(x => x.Name.ToLowerInvariant()).Distinct().Count());
        Assert.Equal(list.Count, list.Select(x => x.Port).Distinct().Count());
        Assert.Contains(list, x => x is { Name: "HTTPS", Port: 443 });
    }
}
