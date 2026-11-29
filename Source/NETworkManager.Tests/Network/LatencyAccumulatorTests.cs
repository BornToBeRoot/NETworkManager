using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class LatencyAccumulatorTests
{
    [Fact]
    public void EmptyHasNoValues()
    {
        var accumulator = new LatencyAccumulator();

        Assert.Equal(0, accumulator.Count);
        Assert.Null(accumulator.Minimum);
        Assert.Null(accumulator.Average);
        Assert.Null(accumulator.Maximum);
        Assert.Null(accumulator.Jitter);
    }

    [Fact]
    public void OneReplyHasNoJitter()
    {
        var accumulator = new LatencyAccumulator();
        accumulator.Add(7);

        Assert.Equal(7, accumulator.Minimum);
        Assert.Equal(7, accumulator.Average);
        Assert.Equal(7, accumulator.Maximum);
        Assert.Null(accumulator.Jitter);
    }

    [Fact]
    public void CalculatesTheStatistics()
    {
        var accumulator = new LatencyAccumulator();

        foreach (var time in new long[] { 10, 20, 15, 35 })
            accumulator.Add(time);

        Assert.Equal(4, accumulator.Count);
        Assert.Equal(10, accumulator.Minimum);
        Assert.Equal(20, accumulator.Average);
        Assert.Equal(35, accumulator.Maximum);
        // |20-10| + |15-20| + |35-15| = 35 over 3 differences
        Assert.Equal(35 / 3.0, accumulator.Jitter!.Value, 6);
    }

    [Fact]
    public void ResetRemovesAll()
    {
        var accumulator = new LatencyAccumulator();
        accumulator.Add(10);
        accumulator.Add(20);
        accumulator.Reset();
        accumulator.Add(5);

        Assert.Equal(1, accumulator.Count);
        Assert.Equal(5, accumulator.Minimum);
        Assert.Null(accumulator.Jitter);
    }
}
