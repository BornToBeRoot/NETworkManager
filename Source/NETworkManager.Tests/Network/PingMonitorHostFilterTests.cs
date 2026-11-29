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
    // showUp, showDown, showPaused -> up, down, pending, paused shown
    [InlineData(true, true, true, true, true, true, true)]
    [InlineData(true, false, false, true, false, true, false)]
    [InlineData(false, true, false, false, true, true, false)]
    [InlineData(false, false, true, false, false, false, true)]
    [InlineData(false, true, true, false, true, true, true)]
    [InlineData(false, false, false, false, false, false, false)]
    public void StatusFilter(bool showUp, bool showDown, bool showPaused, bool up, bool down, bool pending,
        bool paused)
    {
        Assert.Equal(up, PingMonitorHostFilter.Matches(Up, showUp, showDown, showPaused, null));
        Assert.Equal(down, PingMonitorHostFilter.Matches(Down, showUp, showDown, showPaused, null));
        Assert.Equal(pending, PingMonitorHostFilter.Matches(Pending, showUp, showDown, showPaused, null));
        Assert.Equal(paused, PingMonitorHostFilter.Matches(Paused, showUp, showDown, showPaused, null));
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
            PingMonitorHostFilter.Matches(Up, true, true, true, search, "server-01", "10.0.0.1", null, "Office"));
    }

    [Fact]
    public void SearchAndStatusMustBothMatch()
    {
        Assert.False(PingMonitorHostFilter.Matches(Up, false, true, true, "server", "server-01"));
    }
}
