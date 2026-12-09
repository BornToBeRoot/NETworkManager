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
}
