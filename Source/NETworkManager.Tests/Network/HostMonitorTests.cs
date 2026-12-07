using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class HostMonitorTests
{
    private static readonly IPAddress Address = IPAddress.Parse("10.0.0.1");

    /// <summary>
    ///     Probe that runs the given steps one after another, then waits until it is canceled.
    /// </summary>
    private sealed class FakeProbe(params Func<CancellationToken, Task<PingInfo>>[] steps) : IHostMonitorProbe
    {
        private int _calls;

        public int DisposeCount { get; private set; }

        public string Name => "Fake";

        public void Dispose()
        {
            DisposeCount++;
        }

        public Task<PingInfo> ProbeAsync(CancellationToken cancellationToken)
        {
            var call = _calls++;

            return call < steps.Length ? steps[call](cancellationToken) : WaitUntilCanceled(cancellationToken);
        }

        private static async Task<PingInfo> WaitUntilCanceled(CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);

            return null;
        }
    }

    private static Task<PingInfo> Success(CancellationToken _)
    {
        // Another IP address instance: the monitor sets its own
        return Task.FromResult(new PingInfo(DateTime.Now, IPAddress.Parse("10.0.0.1"), 0, 5, IPStatus.Success));
    }

    [Fact]
    public async Task FailedCheckIsReportedAndTheMonitorKeepsChecking()
    {
        var probe = new FakeProbe(_ => throw new InvalidOperationException("No network"), Success);
        var monitor = new HostMonitor(Address, "server", probe) { WaitTime = 1 };

        using var cts = new CancellationTokenSource();
        var received = new List<PingReceivedArgs>();
        var stopped = 0;
        var hostnameResolved = false;

        monitor.PingReceived += (_, e) =>
        {
            received.Add(e);

            if (received.Count == 2)
                cts.Cancel();
        };
        monitor.Stopped += (_, _) => stopped++;
        monitor.HostnameResolved += (_, _) => hostnameResolved = true;

        await monitor.RunAsync(cts.Token).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(2, received.Count);

        Assert.Equal(IPStatus.Unknown, received[0].Args.Status);
        Assert.Equal("No network", received[0].ErrorMessage);

        Assert.Equal(IPStatus.Success, received[1].Args.Status);
        Assert.Null(received[1].ErrorMessage);

        // IP address and hostname of the monitor (a known hostname: no PTR lookup)
        Assert.All(received, x => Assert.Same(Address, x.Args.IPAddress));
        Assert.All(received, x => Assert.Equal("server", x.Args.Hostname));
        Assert.False(hostnameResolved);

        Assert.Equal(1, stopped);
        Assert.Null(monitor.StopErrorMessage);

        // The exception of the failed check is passed on (e.g. for a localized message)
        Assert.IsType<InvalidOperationException>(received[0].Error);
        Assert.Null(received[1].Error);

        Assert.Equal(1, probe.DisposeCount);
    }

    [Fact]
    public async Task ProbeIsDisposedOnceBeforeStopped()
    {
        var probe = new FakeProbe(Success);
        var monitor = new HostMonitor(Address, "server", probe) { WaitTime = 1 };

        using var cts = new CancellationTokenSource();
        var disposedBeforeStopped = false;

        monitor.PingReceived += (_, _) => cts.Cancel();
        monitor.Stopped += (_, _) => disposedBeforeStopped = probe.DisposeCount == 1;

        await monitor.RunAsync(cts.Token).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.True(disposedBeforeStopped);
        Assert.Equal(1, probe.DisposeCount);
    }

    [Fact]
    public async Task ProbeIsDisposedOnAnUnexpectedError()
    {
        var probe = new FakeProbe(Success);
        var monitor = new HostMonitor(Address, "server", probe) { WaitTime = 1 };

        // An exception of an event handler stops the monitor (unexpected error)
        monitor.PingReceived += (_, _) => throw new InvalidOperationException("Handler failed");

        await monitor.RunAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal("Handler failed", monitor.StopErrorMessage);
        Assert.Equal(1, probe.DisposeCount);
    }

    [Fact]
    public async Task CancelWhileCheckingStopsOnce()
    {
        var monitor = new HostMonitor(Address, "server", new FakeProbe()) { WaitTime = 1 };

        using var cts = new CancellationTokenSource();
        var received = 0;
        var stopped = 0;

        monitor.PingReceived += (_, _) => received++;
        monitor.Stopped += (_, _) => stopped++;

        var run = monitor.RunAsync(cts.Token);

        await Task.Delay(50);
        await cts.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(0, received);
        Assert.Equal(1, stopped);
        Assert.Null(monitor.StopErrorMessage);
    }

    [Fact]
    public async Task CanceledBeforeTheStartStopsOnce()
    {
        var monitor = new HostMonitor(Address, "server", new FakeProbe(Success)) { WaitTime = 1 };

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var stopped = 0;
        monitor.Stopped += (_, _) => stopped++;

        await monitor.RunAsync(cts.Token).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(1, stopped);
    }
}
