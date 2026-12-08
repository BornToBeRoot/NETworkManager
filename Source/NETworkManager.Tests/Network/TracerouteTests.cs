using System.Net;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class TracerouteTests
{
    [Fact]
    public async Task TraceCompleteIsRaisedWhenCanceledBeforeTheStart()
    {
        // E.g. canceled while the host name was resolved: the trace must still end (B1)
        var traceroute = new Traceroute(new TracerouteOptions(4000, 32, 30, true, false, false));
        var completed = new TaskCompletionSource<TracerouteCompleteArgs>();
        var hops = 0;

        traceroute.HopReceived += (_, _) => Interlocked.Increment(ref hops);
        traceroute.TraceComplete += (_, e) => completed.TrySetResult(e);

        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        traceroute.TraceAsync(IPAddress.Loopback, cancellationTokenSource.Token);

        var args = await completed.Task.WaitAsync(TestContext.Current.CancellationToken);

        Assert.True(args.IsCanceled);
        Assert.Null(args.Exception);
        Assert.Equal(0, args.MaximumHopsReached);
        Assert.Equal(0, hops);
    }

    [Fact]
    public async Task TraceCompleteIsRaisedOnceIfASubscriberThrows()
    {
        var traceroute = new Traceroute(new TracerouteOptions(4000, 32, 30, true, false, false));
        var count = 0;

        var raised = new TaskCompletionSource();

        traceroute.TraceComplete += (_, _) =>
        {
            Interlocked.Increment(ref count);
            raised.TrySetResult();
            throw new System.InvalidOperationException("subscriber");
        };

        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        traceroute.TraceAsync(IPAddress.Loopback, cancellationTokenSource.Token);

        // Wait for the first raise (no fixed delay on slow build agents), then give a second raise time to happen
        await raised.Task.WaitAsync(TestContext.Current.CancellationToken);
        await Task.Delay(200, TestContext.Current.CancellationToken);

        Assert.Equal(1, count);
    }
}
