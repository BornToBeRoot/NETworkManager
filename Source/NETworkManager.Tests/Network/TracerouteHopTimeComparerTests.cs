using System.Linq;
using System.Net.NetworkInformation;
using NETworkManager.Models.IPApi;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class TracerouteHopTimeComparerTests
{
    private static TracerouteHopInfo Hop(int hop, IPStatus status, long time)
    {
        return new TracerouteHopInfo(hop, status, time, IPStatus.TimedOut, 4000, IPStatus.TimedOut, 4000, null,
            string.Empty, new IPGeolocationResult());
    }

    private static readonly TracerouteHopInfo[] Hops =
    [
        Hop(1, IPStatus.TtlExpired, 12),
        Hop(2, IPStatus.Unknown, 0), // failed ping
        Hop(3, IPStatus.TimedOut, 4000),
        Hop(4, IPStatus.Success, 5)
    ];

    [Fact]
    public void NoReplyIsLastAscending()
    {
        Assert.Equal([4, 1, 2, 3], Hops.Order(TracerouteHopTimeComparer.Create("Time1", false)).Select(x => x.Hop));
    }

    [Fact]
    public void NoReplyIsFirstDescending()
    {
        Assert.Equal([2, 3, 1, 4], Hops.Order(TracerouteHopTimeComparer.Create("Time1", true)).Select(x => x.Hop));
    }

    [Fact]
    public void OtherNameIsNull()
    {
        Assert.Null(TracerouteHopTimeComparer.Create("Hop", false));
    }

    private static TracerouteHopInfo Hop(int hop, IPStatus status1, long time1, IPStatus status2, long time2,
        IPStatus status3, long time3)
    {
        return new TracerouteHopInfo(hop, status1, time1, status2, time2, status3, time3, null, string.Empty,
            new IPGeolocationResult());
    }

    [Fact]
    public void WithoutReplyAndSameTimeByHop()
    {
        TracerouteHopInfo[] hops =
        [
            Hop(3, IPStatus.TimedOut, 4000, IPStatus.TimedOut, 4000, IPStatus.TimedOut, 4000),
            Hop(2, IPStatus.TtlExpired, 7, IPStatus.TimedOut, 4000, IPStatus.TimedOut, 4000),
            Hop(1, IPStatus.TimedOut, 4000, IPStatus.TimedOut, 4000, IPStatus.TimedOut, 4000),
            Hop(4, IPStatus.TtlExpired, 7, IPStatus.TimedOut, 4000, IPStatus.TimedOut, 4000)
        ];

        // The hops stay in hop order (also descending): the order of the time only
        Assert.Equal([2, 4, 1, 3], hops.Order(TracerouteHopTimeComparer.Create("Time1", false)).Select(x => x.Hop));
        Assert.Equal([1, 3, 2, 4], hops.Order(TracerouteHopTimeComparer.Create("Time1", true)).Select(x => x.Hop));
    }

    [Fact]
    public void SecondAndThirdPing()
    {
        TracerouteHopInfo[] hops =
        [
            Hop(1, IPStatus.TtlExpired, 1, IPStatus.TtlExpired, 30, IPStatus.Unknown, 0),
            Hop(2, IPStatus.TtlExpired, 2, IPStatus.TtlExpired, 10, IPStatus.Success, 20)
        ];

        Assert.Equal([2, 1], hops.Order(TracerouteHopTimeComparer.Create("Time2", false)).Select(x => x.Hop));

        // A failed ping (time 0) is not the fastest
        Assert.Equal([2, 1], hops.Order(TracerouteHopTimeComparer.Create("Time3", false)).Select(x => x.Hop));
    }

    [Fact]
    public void NullIsFirst()
    {
        var comparer = TracerouteHopTimeComparer.Create("Time1", false);

        Assert.True(comparer.Compare(null, Hops[0]) < 0);
        Assert.True(comparer.Compare(Hops[0], null) > 0);
        Assert.Equal(0, comparer.Compare(null, null));
    }
}
