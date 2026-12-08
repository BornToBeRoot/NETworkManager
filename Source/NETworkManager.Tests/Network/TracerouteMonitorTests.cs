using System.Collections.Concurrent;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class TracerouteMonitorTests
{
    [Fact]
    public async Task MonitorCompleteIsRaisedWhenCanceledBeforeTheStart()
    {
        var monitor = new TracerouteMonitor(new TracerouteOptions(4000, 32, 30, true, false, false));
        var completed = new TaskCompletionSource<TracerouteCompleteArgs>();
        var discovered = false;

        monitor.HopsDiscovered += (_, _) => discovered = true;
        monitor.MonitorComplete += (_, e) => completed.TrySetResult(e);

        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        monitor.Start(IPAddress.Loopback, cancellationTokenSource.Token);

        var args = await completed.Task.WaitAsync(TestContext.Current.CancellationToken);

        Assert.True(args.IsCanceled);
        Assert.Null(args.Exception);
        Assert.False(discovered);
    }

    [Fact]
    public async Task MonitorsTheLoopbackUntilCanceled()
    {
        // The loopback address answers the ping with TTL 1: one hop
        var monitor = new TracerouteMonitor(new TracerouteOptions(1000, 32, 5, true, false, false)) { WaitTime = 50 };
        var samples = new ConcurrentQueue<TracerouteSampleReceivedArgs>();
        var discovered = new TaskCompletionSource<TracerouteHopsDiscoveredArgs>();
        var completed = new TaskCompletionSource<TracerouteCompleteArgs>();
        var eventsAfterComplete = 0;

        monitor.HopsDiscovered += (_, e) => discovered.TrySetResult(e);
        monitor.SampleReceived += (_, e) =>
        {
            if (completed.Task.IsCompleted)
                Interlocked.Increment(ref eventsAfterComplete);

            samples.Enqueue(e);
        };
        monitor.MonitorComplete += (_, e) => completed.TrySetResult(e);

        using var cancellationTokenSource = new CancellationTokenSource();

        monitor.Start(IPAddress.Loopback, cancellationTokenSource.Token);

        // Fails instead of waiting forever if the monitor ended without hops (e.g. pings are not allowed)
        await Task.WhenAny(discovered.Task, completed.Task).WaitAsync(TestContext.Current.CancellationToken);

        if (!discovered.Task.IsCompleted)
        {
            var endArgs = await completed.Task;

            Assert.Fail(
                $"Ended without hops: {endArgs.Exception?.Message ?? $"maximum hops {endArgs.MaximumHopsReached}"}");
        }

        var discoveredArgs = await discovered.Task;

        Assert.Equal(1, discoveredArgs.DiscoveryResult.HopCount);
        Assert.True(discoveredArgs.DiscoveryResult.IsDestinationReached);
        Assert.Single(discoveredArgs.Hops);
        Assert.Equal(IPAddress.Loopback, discoveredArgs.Hops[0].IPAddress);
        Assert.NotNull(discoveredArgs.Hops[0].Statistics);

        // The ping of the discovery and at least two more
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(10000);

        while (samples.Count < 3)
            await Task.Delay(20, timeout.Token);

        await cancellationTokenSource.CancelAsync();

        var args = await completed.Task.WaitAsync(TestContext.Current.CancellationToken);

        Assert.True(args.IsCanceled);
        Assert.All(samples, x => Assert.Equal(1, x.Hop));

        await Task.Delay(200, TestContext.Current.CancellationToken);

        Assert.Equal(0, eventsAfterComplete);
    }
}
