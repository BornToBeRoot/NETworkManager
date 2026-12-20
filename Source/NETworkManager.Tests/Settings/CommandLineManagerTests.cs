using NETworkManager.Models;
using NETworkManager.Settings;
using Xunit;

namespace NETworkManager.Tests.Settings;

public class CommandLineManagerTests
{
    [Fact]
    public void ParsesNoParameters()
    {
        var info = CommandLineManager.Parse([]);

        Assert.False(info.Help);
        Assert.Equal(ApplicationName.None, info.Application);
        Assert.Equal(-1, info.RestartPid);
        Assert.Null(info.WrongParameter);
    }

    [Fact]
    public void ParsesAllParameters()
    {
        var info = CommandLineManager.Parse(["--autostart", "--reset-settings", "--restart-pid:35674",
            "--application:PingMonitor", "--screenshot"]);

        Assert.True(info.Autostart);
        Assert.True(info.ResetSettings);
        Assert.Equal(35674, info.RestartPid);
        Assert.Equal(ApplicationName.PingMonitor, info.Application);
        Assert.True(info.Screenshot);
        Assert.False(info.Help);
    }

    [Theory]
    [InlineData("--HELP")]
    [InlineData("--Reset-Settings")]
    [InlineData("--application:pingmonitor")]
    public void IgnoresCase(string parameter)
    {
        var info = CommandLineManager.Parse([parameter]);

        Assert.Null(info.WrongParameter);
    }

    [Theory]
    [InlineData("--application")]
    [InlineData("--application:")]
    [InlineData("--application:None")]
    [InlineData("--application:5")]
    [InlineData("--application:ARPTable")]
    [InlineData("--application:Unknown")]
    [InlineData("--restart-pid")]
    [InlineData("--restart-pid:abc")]
    [InlineData("--unknown")]
    [InlineData("help")]
    public void ShowsTheHelpForAWrongParameter(string parameter)
    {
        var info = CommandLineManager.Parse(["--autostart", parameter]);

        Assert.True(info.Help);
        Assert.Equal($"--autostart {parameter}", info.WrongParameter);
        Assert.Equal(ApplicationName.None, info.Application);
    }
}
