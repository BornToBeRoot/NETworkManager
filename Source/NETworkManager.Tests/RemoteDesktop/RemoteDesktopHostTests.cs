using NETworkManager.Models.RemoteDesktop;
using Xunit;

namespace NETworkManager.Tests.RemoteDesktop;

/// <summary>
///     Host with an optional port of the connect dialog.
/// </summary>
public class RemoteDesktopHostTests
{
    [Theory]
    [InlineData("server-01", "server-01", null)]
    [InlineData("server-01.example.com:3390", "server-01.example.com", 3390)]
    [InlineData("192.168.1.10", "192.168.1.10", null)]
    [InlineData("192.168.1.10:65535", "192.168.1.10", 65535)]
    [InlineData("::1", "::1", null)]
    [InlineData("fd00::10", "fd00::10", null)]
    [InlineData("fe80::1%12", "fe80::1%12", null)]
    [InlineData("[fd00::10]", "fd00::10", null)]
    [InlineData("[fd00::10]:3390", "fd00::10", 3390)]
    public void TryParse_Valid(string value, string expectedHost, int? expectedPort)
    {
        Assert.True(RemoteDesktopHost.TryParse(value, out var host, out var port));
        Assert.Equal(expectedHost, host);
        Assert.Equal(expectedPort, port);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(":3389")]
    [InlineData("server-01:")]
    [InlineData("server-01:0")]
    [InlineData("server-01:65536")]
    [InlineData("server-01:abc")]
    [InlineData("server-01:3389:99")]
    [InlineData("server 01")]
    [InlineData("192.168.1.256")]
    [InlineData("server ::1")]
    [InlineData("[fd00::10")]
    [InlineData("fd00::10]")]
    [InlineData("[fd00::10]:")]
    [InlineData("[fd00::10]:65536")]
    [InlineData("[fd00::10]3390")]
    [InlineData("[server-01]:3389")]
    [InlineData("[]")]
    public void TryParse_Invalid(string value)
    {
        Assert.False(RemoteDesktopHost.TryParse(value, out var host, out var port));
        Assert.Null(host);
        Assert.Null(port);
    }
}
