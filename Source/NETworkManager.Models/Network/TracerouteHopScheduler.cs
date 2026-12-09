using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NETworkManager.Models.Network;

/// <summary>
///     Probes the hops of a route in parallel without a burst: at most <see cref="MaxConcurrentHops" /> at the same
///     time, started <see cref="HopStartInterval" /> apart (in hop order). A hop is passed on as soon as it is done
///     (optional), and handled in hop order as soon as it and all hops before it are done, until the route ends.
/// </summary>
public static class TracerouteHopScheduler
{
    /// <summary>
    ///     Hops probed at the same time (like the threads of the IP Scanner).
    /// </summary>
    public const int MaxConcurrentHops = 10;

    /// <summary>
    ///     Time between the start of two hops: the pings are not sent all at once (routers limit their ICMP replies).
    /// </summary>
    public static readonly TimeSpan HopStartInterval = TimeSpan.FromMilliseconds(50);

    /// <summary>
    ///     Probes the hops 1 to <paramref name="maximumHops" /> and handles each result in hop order.
    /// </summary>
    /// <typeparam name="T">Result of a hop.</typeparam>
    /// <param name="maximumHops">Maximum number of hops.</param>
    /// <param name="probeAsync">
    ///     Probes a hop (TTL). Throws only when its token is canceled: when the route has ended (no longer needed) or
    ///     <paramref name="cancellationToken" /> is canceled.
    /// </param>
    /// <param name="onHop">
    ///     Handles the result of a hop, once per hop, in hop order and never concurrently. Returns
    ///     <see langword="true" /> if the route ends with this hop: no hop after it is handled, the running ones are canceled.
    /// </param>
    /// <param name="cancellationToken">Token to cancel all hops (throws <see cref="OperationCanceledException" />).</param>
    /// <param name="maxConcurrentHops">Hops probed at the same time.</param>
    /// <param name="hopStartInterval">Time between the start of two hops (<see langword="null" />: <see cref="HopStartInterval" />).</param>
    /// <param name="onProbed">
    ///     Gets the result of a hop as soon as it is done (before <paramref name="onHop" />, not in hop order), unless the
    ///     route has already ended. Never called concurrently, also not with <paramref name="onHop" />.
    /// </param>
    /// <returns>Task that completes when the route has ended or all hops are handled.</returns>
    public static async Task ProbeInOrderAsync<T>(int maximumHops, Func<int, CancellationToken, Task<T>> probeAsync,
        Func<int, T, bool> onHop, CancellationToken cancellationToken, int maxConcurrentHops = MaxConcurrentHops,
        TimeSpan? hopStartInterval = null, Action<int, T> onProbed = null)
    {
        var interval = hopStartInterval ?? HopStartInterval;

        var results = new T[maximumHops + 1];
        var isDone = new bool[maximumHops + 1];
        var nextHop = 1;
        var isEnded = false;
        var syncRoot = new object();

        // Start time of each hop: a hop starts after the hop before it (in hop order, not in the order the parallel loop
        // runs them)
        var stopwatch = Stopwatch.StartNew();
        var started = Enumerable.Range(0, maximumHops + 1)
            .Select(_ => new TaskCompletionSource<TimeSpan>(TaskCreationOptions.RunContinuationsAsynchronously))
            .ToArray();

        using var endCancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var endToken = endCancellationTokenSource.Token;

        // Only the user's token cancels the loop (throws). When the route has ended, the waiting and running hops
        // return without an exception (no exception as normal flow, e.g. a break in the debugger)
        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = maxConcurrentHops,
            CancellationToken = cancellationToken
        };

        await Parallel.ForEachAsync(Enumerable.Range(1, maximumHops), parallelOptions, async (hop, _) =>
        {
            if (endToken.IsCancellationRequested)
                return;

            // The hop before is already running or done: the loop takes the hops in order
            if (hop > 1)
            {
                var previousStartTask = started[hop - 1].Task;

                await ((Task)previousStartTask.WaitAsync(endToken)).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

                if (endToken.IsCancellationRequested)
                    return;

                var wait = previousStartTask.Result + interval - stopwatch.Elapsed;

                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait, endToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

                    if (endToken.IsCancellationRequested)
                        return;
                }
            }

            started[hop].TrySetResult(stopwatch.Elapsed);

            var probeTask = probeAsync(hop, endToken);

            await ((Task)probeTask).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

            // Canceled: the route has ended or the user canceled (the loop throws)
            if (endToken.IsCancellationRequested)
                return;

            // Rethrows an unexpected error of the probe
            var result = await probeTask.ConfigureAwait(false);

            var isEndedByThisHop = false;

            lock (syncRoot)
            {
                if (isEnded)
                    return;

                onProbed?.Invoke(hop, result);

                results[hop] = result;
                isDone[hop] = true;

                // This hop and the ones before it that waited for it
                while (nextHop <= maximumHops && isDone[nextHop])
                {
                    var handledHop = nextHop++;

                    if (!onHop(handledHop, results[handledHop]))
                        continue;

                    isEnded = true;
                    isEndedByThisHop = true;

                    break;
                }
            }

            // Outside the lock: the cancel runs the continuations of the other hops
            if (isEndedByThisHop)
                endCancellationTokenSource.Cancel();
        }).ConfigureAwait(false);

        // Parallel.ForEachAsync throws when the token is canceled; this also covers a cancel after the last hop
        cancellationToken.ThrowIfCancellationRequested();
    }
}
