using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class PingMonitorHistoryTests
{
    private static readonly DateTime Now = new(2026, 11, 29, 12, 0, 0);

    private static List<PingInfo> History(params int[] minutesAgo) =>
        minutesAgo.Select(x => new PingInfo(Now.AddMinutes(-x), IPAddress.Loopback, IPStatus.Success)).ToList();

    [Fact]
    public void EmptyHistoryIsKept()
    {
        var history = new List<PingInfo>();

        Assert.Equal(0, PingMonitorHistory.Trim(history, Now, TimeSpan.FromHours(1)));
    }

    [Fact]
    public void PingsWithinTheLimitAreKept()
    {
        var history = History(59, 30, 0);

        Assert.Equal(0, PingMonitorHistory.Trim(history, Now, TimeSpan.FromHours(1)));
        Assert.Equal(3, history.Count);
    }

    [Fact]
    public void SlightlyOutdatedPingsAreRemovedLater()
    {
        // 1 % of an hour = 36 seconds - the list isn't copied for every ping
        var history = History(60, 30, 0);
        history[0].Timestamp = Now.AddHours(-1).AddSeconds(-20);

        Assert.Equal(0, PingMonitorHistory.Trim(history, Now, TimeSpan.FromHours(1)));
        Assert.Equal(3, history.Count);
    }

    [Fact]
    public void AllOutdatedPingsAreRemovedInOrder()
    {
        var history = History(120, 90, 61, 59, 0);

        Assert.Equal(3, PingMonitorHistory.Trim(history, Now, TimeSpan.FromHours(1)));
        Assert.Equal([Now.AddMinutes(-59), Now], history.Select(x => x.Timestamp));
    }

    [Fact]
    public void AllPingsCanBeRemoved()
    {
        var history = History(180, 120);

        Assert.Equal(2, PingMonitorHistory.Trim(history, Now, TimeSpan.FromHours(1)));
        Assert.Empty(history);
    }
}
