using System;
using System.Collections.Generic;
using System.Net.NetworkInformation;

namespace NETworkManager.Models.Network;

/// <summary>
///     Order of the hops of a trace by the time of one of its pings (column of the hop list), then by hop. A ping
///     without reply (timed out, failed) has no time and is the worst: first when sorted descending, last when sorted
///     ascending (a failed ping has the time 0 and would be the fastest otherwise).
/// </summary>
public sealed class TracerouteHopTimeComparer : IComparer<TracerouteHopInfo>
{
    private readonly Func<TracerouteHopInfo, (IPStatus Status, long Time)> _ping;
    private readonly bool _descending;

    private TracerouteHopTimeComparer(Func<TracerouteHopInfo, (IPStatus, long)> ping, bool descending)
    {
        _ping = ping;
        _descending = descending;
    }

    /// <summary>
    ///     Creates the comparer of a ping.
    /// </summary>
    /// <param name="name">Name of the time of <see cref="TracerouteHopInfo" /> (<c>Time1</c>, <c>Time2</c>, <c>Time3</c>).</param>
    /// <param name="descending">Sorts descending.</param>
    /// <returns>Comparer, <see langword="null" /> if the name is not a time.</returns>
    public static TracerouteHopTimeComparer Create(string name, bool descending)
    {
        Func<TracerouteHopInfo, (IPStatus, long)> ping = name switch
        {
            nameof(TracerouteHopInfo.Time1) => x => (x.Status1, x.Time1),
            nameof(TracerouteHopInfo.Time2) => x => (x.Status2, x.Time2),
            nameof(TracerouteHopInfo.Time3) => x => (x.Status3, x.Time3),
            _ => null
        };

        return ping == null ? null : new TracerouteHopTimeComparer(ping, descending);
    }

    public int Compare(TracerouteHopInfo x, TracerouteHopInfo y)
    {
        if (ReferenceEquals(x, y))
            return 0;

        if (x == null)
            return -1;

        if (y == null)
            return 1;

        var result = CompareTimes(GetTime(x), GetTime(y));

        if (_descending)
            result = -result;

        return result != 0 ? result : x.Hop.CompareTo(y.Hop);
    }

    private long? GetTime(TracerouteHopInfo hop)
    {
        var (status, time) = _ping(hop);

        return Ping.HasReply(status) ? time : null;
    }

    // No reply is the worst: higher than every time
    private static int CompareTimes(long? x, long? y)
    {
        if (x == null)
            return y == null ? 0 : 1;

        return y == null ? -1 : x.Value.CompareTo(y.Value);
    }
}
