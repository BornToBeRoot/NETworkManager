using System;
using System.Collections.Generic;

namespace NETworkManager.Models.Network;

/// <summary>
///     Order of the hops of the continuous mode by a statistic (column of the hop list), then by hop. A hop without a
///     value (no reply: no round-trip time) is the worst: first when sorted descending ("worst hop first"), last when
///     sorted ascending.
/// </summary>
public sealed class TracerouteHopStatisticsComparer : IComparer<TracerouteHopInfo>
{
    private readonly Func<TracerouteHopStatistics, double?> _value;
    private readonly bool _descending;

    private TracerouteHopStatisticsComparer(Func<TracerouteHopStatistics, double?> value, bool descending)
    {
        _value = value;
        _descending = descending;
    }

    /// <summary>
    ///     Creates the comparer of a statistic.
    /// </summary>
    /// <param name="name">Name of the property of <see cref="TracerouteHopStatistics" /> (e.g. <c>PacketLoss</c>).</param>
    /// <param name="descending">Sorts descending.</param>
    /// <returns>Comparer, <see langword="null" /> if the name is not a sortable statistic.</returns>
    public static TracerouteHopStatisticsComparer Create(string name, bool descending)
    {
        Func<TracerouteHopStatistics, double?> value = name switch
        {
            nameof(TracerouteHopStatistics.PacketLoss) => x => x.PacketLoss,
            nameof(TracerouteHopStatistics.Sent) => x => x.Sent,
            nameof(TracerouteHopStatistics.Received) => x => x.Received,
            nameof(TracerouteHopStatistics.Lost) => x => x.Lost,
            nameof(TracerouteHopStatistics.Last) => x => x.Last,
            nameof(TracerouteHopStatistics.Average) => x => x.Average,
            nameof(TracerouteHopStatistics.Minimum) => x => x.Minimum,
            nameof(TracerouteHopStatistics.Maximum) => x => x.Maximum,
            nameof(TracerouteHopStatistics.Jitter) => x => x.Jitter,
            _ => null
        };

        return value == null ? null : new TracerouteHopStatisticsComparer(value, descending);
    }

    public int Compare(TracerouteHopInfo x, TracerouteHopInfo y)
    {
        if (ReferenceEquals(x, y))
            return 0;

        if (x == null)
            return -1;

        if (y == null)
            return 1;

        var result = CompareValues(GetValue(x), GetValue(y));

        if (_descending)
            result = -result;

        return result != 0 ? result : x.Hop.CompareTo(y.Hop);
    }

    private double? GetValue(TracerouteHopInfo hop)
    {
        return hop.Statistics is { } statistics ? _value(statistics) : null;
    }

    // No value is the worst: higher than every value
    private static int CompareValues(double? x, double? y)
    {
        if (x == null)
            return y == null ? 0 : 1;

        return y == null ? -1 : x.Value.CompareTo(y.Value);
    }
}
