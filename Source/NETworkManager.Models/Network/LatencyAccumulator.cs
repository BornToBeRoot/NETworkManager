using System;

namespace NETworkManager.Models.Network;

/// <summary>
///     Running statistics of the round-trip times of a host (Ping Monitor): minimum, average, maximum and jitter of all
///     replies since the start, without keeping the replies (the history is limited by age).
/// </summary>
public sealed class LatencyAccumulator
{
    private long _sum;
    private long _jitterSum;
    private long? _previous;

    /// <summary>
    ///     Number of replies.
    /// </summary>
    public int Count { get; private set; }

    /// <summary>
    ///     Lowest round-trip time in milliseconds, null without a reply.
    /// </summary>
    public long? Minimum { get; private set; }

    /// <summary>
    ///     Highest round-trip time in milliseconds, null without a reply.
    /// </summary>
    public long? Maximum { get; private set; }

    /// <summary>
    ///     Average round-trip time in milliseconds, null without a reply.
    /// </summary>
    public double? Average => Count == 0 ? null : (double)_sum / Count;

    /// <summary>
    ///     Jitter in milliseconds: the average difference between the round-trip times of consecutive replies, null with
    ///     less than two replies.
    /// </summary>
    public double? Jitter => Count < 2 ? null : (double)_jitterSum / (Count - 1);

    /// <summary>
    ///     Adds the round-trip time of a reply.
    /// </summary>
    /// <param name="time">Round-trip time in milliseconds.</param>
    public void Add(long time)
    {
        Count++;
        _sum += time;

        Minimum = Minimum.HasValue ? Math.Min(Minimum.Value, time) : time;
        Maximum = Maximum.HasValue ? Math.Max(Maximum.Value, time) : time;

        if (_previous.HasValue)
            _jitterSum += Math.Abs(time - _previous.Value);

        _previous = time;
    }

    /// <summary>
    ///     Copy of the current values (e.g. exported in the background while replies are added).
    /// </summary>
    /// <returns>Copy that doesn't change with this instance.</returns>
    public LatencyAccumulator Clone()
    {
        return (LatencyAccumulator)MemberwiseClone();
    }

    /// <summary>
    ///     Removes all replies (the host is started again).
    /// </summary>
    public void Reset()
    {
        Count = 0;
        _sum = 0;
        _jitterSum = 0;
        _previous = null;
        Minimum = null;
        Maximum = null;
    }
}
