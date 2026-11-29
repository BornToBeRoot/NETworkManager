using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class PingMonitorHostFilterTests
{
    private sealed record Host(string Group, bool IsRunning, bool IsPending, bool IsReachable) : IPingMonitorHostStatus;

    private static readonly Host Up = new("a", true, false, true);
    private static readonly Host Down = new("a", true, false, false);
    private static readonly Host Pending = new("a", true, true, false);
    private static readonly Host Paused = new("a", false, false, true);

    [Theory]
    [InlineData(PingMonitorStatusFilter.All, true, true, true, true)]
    [InlineData(PingMonitorStatusFilter.Up, true, false, false, false)]
    [InlineData(PingMonitorStatusFilter.Down, false, true, false, false)]
    [InlineData(PingMonitorStatusFilter.Paused, false, false, false, true)]
    public void StatusFilter(PingMonitorStatusFilter filter, bool up, bool down, bool pending, bool paused)
    {
        Assert.Equal(up, PingMonitorHostFilter.Matches(Up, filter, null));
        Assert.Equal(down, PingMonitorHostFilter.Matches(Down, filter, null));
        Assert.Equal(pending, PingMonitorHostFilter.Matches(Pending, filter, null));
        Assert.Equal(paused, PingMonitorHostFilter.Matches(Paused, filter, null));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("  ", true)]
    [InlineData("SERVER", true)]
    [InlineData(" 10.0.0 ", true)]
    [InlineData("office", true)]
    [InlineData("router", false)]
    public void SearchIsCaseInsensitive(string search, bool expected)
    {
        Assert.Equal(expected,
            PingMonitorHostFilter.Matches(Up, PingMonitorStatusFilter.All, search, "server-01", "10.0.0.1", null,
                "Office"));
    }

    [Fact]
    public void SearchAndStatusMustBothMatch()
    {
        Assert.False(PingMonitorHostFilter.Matches(Up, PingMonitorStatusFilter.Down, "server", "server-01"));
    }
}
