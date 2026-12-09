using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class TracerouteHopSchedulerTests
{
    private static Task Run(int maximumHops, Func<int, CancellationToken, Task<int>> probeAsync,
        Func<int, int, bool> onHop, CancellationToken cancellationToken = default, int maxConcurrentHops = 10,
        Action<int, int> onProbed = null)
    {
        return TracerouteHopScheduler.ProbeInOrderAsync(maximumHops, probeAsync, onHop, cancellationToken,
            maxConcurrentHops, TimeSpan.Zero, onProbed);
    }

    [Fact]
    public async Task HopsAreHandledInHopOrder()
    {
        // Later hops answer first (e.g. hop 1 times out)
        var handled = new List<int>();

        await Run(5, async (hop, token) =>
        {
            await Task.Delay((6 - hop) * 20, token);
            return hop;
        }, (hop, result) =>
        {
            Assert.Equal(hop, result);
            handled.Add(hop);
            return false;
        });

        Assert.Equal([1, 2, 3, 4, 5], handled);
    }

    [Fact]
    public async Task NoHopAfterTheEndAndTheRestIsCanceled()
    {
        var handled = new List<int>();
        var canceled = 0;

        await Run(30, async (hop, token) =>
        {
            // The route ends while the following hops are still waiting for their reply (not before they started)
            if (hop <= 3)
            {
                await Task.Delay(50, token);
                return hop;
            }

            try
            {
                await Task.Delay(Timeout.Infinite, token);
            }
            catch (OperationCanceledException)
            {
                Interlocked.Increment(ref canceled);
                throw;
            }

            return hop;
        }, (hop, _) =>
        {
            handled.Add(hop);
            return hop == 3;
        });

        Assert.Equal([1, 2, 3], handled);
        Assert.True(canceled > 0);
    }

    [Fact]
    public async Task AtMostTheMaximumOfHopsAtTheSameTime()
    {
        var running = 0;
        var maximum = 0;

        await Run(20, async (hop, token) =>
        {
            var now = Interlocked.Increment(ref running);
            InterlockedMax(ref maximum, now);

            await Task.Delay(10, token);

            Interlocked.Decrement(ref running);
            return hop;
        }, (_, _) => false, maxConcurrentHops: 4);

        Assert.InRange(maximum, 1, 4);
    }

    [Fact]
    public async Task HopsStartAfterEachOther()
    {
        var starts = new long[4];
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        await TracerouteHopScheduler.ProbeInOrderAsync(4, (hop, _) =>
        {
            starts[hop - 1] = stopwatch.ElapsedMilliseconds;
            return Task.FromResult(hop);
        }, (_, _) => false, CancellationToken.None, 10, TimeSpan.FromMilliseconds(40));

        // In hop order, apart by (most of, timer resolution) the interval
        for (var i = 1; i < starts.Length; i++)
            Assert.True(starts[i] - starts[i - 1] >= 30, string.Join(", ", starts));
    }

    [Fact]
    public async Task CanceledByTheUserThrows()
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        var handled = new List<int>();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(10, async (hop, token) =>
        {
            if (hop == 1)
            {
                await cancellationTokenSource.CancelAsync();
                token.ThrowIfCancellationRequested();
            }

            await Task.Delay(Timeout.Infinite, token);
            return hop;
        }, (hop, _) =>
        {
            handled.Add(hop);
            return false;
        }, cancellationTokenSource.Token));

        Assert.Empty(handled);
    }

    [Fact]
    public async Task OnProbedGetsAHopBeforeTheHopsBeforeItAreDone()
    {
        var probed = new List<int>();
        var handled = new List<int>();

        await Run(4, async (hop, token) =>
        {
            // Hop 1 answers last
            await Task.Delay(hop == 1 ? 100 : 0, token);
            return hop;
        }, (hop, _) =>
        {
            handled.Add(hop);
            return false;
        }, onProbed: (hop, _) => probed.Add(hop));

        Assert.Equal(1, probed[^1]);
        Assert.Equal([1, 2, 3, 4], probed.Order());
        Assert.Equal([1, 2, 3, 4], handled);
    }

    [Fact]
    public async Task OnProbedNotAfterTheEnd()
    {
        var probed = new List<int>();

        await Run(10, async (hop, token) =>
        {
            // Hop 2 ends the route, the hops after it answer later
            await Task.Delay(hop > 2 ? 100 : 0, token);
            return hop;
        }, (hop, _) => hop == 2, onProbed: (hop, _) => probed.Add(hop));

        Assert.Equal([1, 2], probed.Order());
    }

    [Fact]
    public async Task ErrorOfAProbeIsThrown()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Run(5, (hop, _) =>
            hop == 2 ? Task.FromException<int>(new InvalidOperationException()) : Task.FromResult(hop),
            (_, _) => false));
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int current;

        while ((current = Volatile.Read(ref target)) < value &&
               Interlocked.CompareExchange(ref target, value, current) != current)
        {
        }
    }

    [Fact]
    public async Task OneHop()
    {
        var handled = new List<int>();

        await Run(1, (hop, _) => Task.FromResult(hop), (hop, _) =>
        {
            handled.Add(hop);
            return false;
        });

        Assert.Equal([1], handled);
    }

    [Fact]
    public async Task MoreSlotsThanHops()
    {
        var handled = new List<int>();

        await Run(3, (hop, _) => Task.FromResult(hop), (hop, _) =>
        {
            handled.Add(hop);
            return false;
        }, maxConcurrentHops: 10);

        Assert.Equal([1, 2, 3], handled);
    }

    [Fact]
    public async Task RouteEndsAtTheFirstHop()
    {
        var handled = new List<int>();
        var probed = new List<int>();

        // Hop 1 answers last (e.g. the destination in the local network): the other hops are not shown
        await Run(5, async (hop, token) =>
        {
            if (hop == 1)
            {
                await Task.Delay(50, token);
                return hop;
            }

            await Task.Delay(Timeout.Infinite, token);
            return hop;
        }, (hop, _) =>
        {
            handled.Add(hop);
            return true;
        }, onProbed: (hop, _) =>
        {
            lock (probed)
                probed.Add(hop);
        });

        Assert.Equal([1], handled);
        Assert.Equal([1], probed);
    }

    [Fact]
    public async Task CanceledByTheUserInOnProbedThrows()
    {
        using var cancellationTokenSource = new CancellationTokenSource();

        var run = Run(10, async (hop, token) =>
        {
            await Task.Delay(hop * 10, token);
            return hop;
        }, (_, _) => false, cancellationTokenSource.Token, onProbed: (hop, _) =>
        {
            if (hop == 2)
                cancellationTokenSource.Cancel();
        });

        // Not a deadlock (onProbed runs under the lock of the scheduler)
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
    }
}
