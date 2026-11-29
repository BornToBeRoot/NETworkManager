using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class PingMonitorStatusTrackerTests
{
    private static PingMonitorStatusChange[] Add(PingMonitorStatusTracker tracker, int successThreshold,
        int failureThreshold, params bool[] results)
    {
        var changes = new PingMonitorStatusChange[results.Length];

        for (var i = 0; i < results.Length; i++)
            changes[i] = tracker.Add(results[i], successThreshold, failureThreshold);

        return changes;
    }

    [Fact]
    public void NewTrackerIsPending()
    {
        var tracker = new PingMonitorStatusTracker();

        Assert.True(tracker.IsPending);
        Assert.False(tracker.IsReachable);
    }

    [Fact]
    public void InitialStateIsEstablishedSilently()
    {
        var tracker = new PingMonitorStatusTracker();

        Assert.Equal([PingMonitorStatusChange.Initial, PingMonitorStatusChange.None],
            Add(tracker, 1, 3, true, true));
        Assert.False(tracker.IsPending);
        Assert.True(tracker.IsReachable);
    }

    [Fact]
    public void InitialDownNeedsTheFailureThreshold()
    {
        var tracker = new PingMonitorStatusTracker();

        Assert.Equal(
            [PingMonitorStatusChange.None, PingMonitorStatusChange.None, PingMonitorStatusChange.Initial],
            Add(tracker, 1, 3, false, false, false));
        Assert.False(tracker.IsReachable);
    }

    [Fact]
    public void StaysPendingUntilAThresholdIsReached()
    {
        var tracker = new PingMonitorStatusTracker();

        Add(tracker, 3, 3, true, true, false, false, true);

        Assert.True(tracker.IsPending);
    }

    [Fact]
    public void DownAndUpAfterTheThresholds()
    {
        var tracker = new PingMonitorStatusTracker();

        Assert.Equal(
        [
            PingMonitorStatusChange.None, PingMonitorStatusChange.Initial, PingMonitorStatusChange.None,
            PingMonitorStatusChange.None, PingMonitorStatusChange.Down, PingMonitorStatusChange.None,
            PingMonitorStatusChange.None, PingMonitorStatusChange.Up
        ], Add(tracker, 2, 3, true, true, false, false, false, false, true, true));
    }

    [Fact]
    public void FlappingBelowTheThresholdDoesNotChange()
    {
        var tracker = new PingMonitorStatusTracker();

        Add(tracker, 1, 3, true);

        Assert.All(Add(tracker, 1, 3, false, false, true, false, false, true),
            x => Assert.Equal(PingMonitorStatusChange.None, x));
        Assert.True(tracker.IsReachable);
    }

    [Fact]
    public void ThresholdOneChangesOnEveryPing()
    {
        var tracker = new PingMonitorStatusTracker();

        Assert.Equal(
        [
            PingMonitorStatusChange.Initial, PingMonitorStatusChange.Down, PingMonitorStatusChange.Up
        ], Add(tracker, 1, 1, true, false, true));
    }

    [Fact]
    public void ResetIsPendingAgain()
    {
        var tracker = new PingMonitorStatusTracker();

        Add(tracker, 1, 1, true);
        tracker.Reset();

        Assert.True(tracker.IsPending);
        Assert.False(tracker.IsReachable);
        Assert.Equal([PingMonitorStatusChange.Initial], Add(tracker, 1, 1, false));
    }
}
