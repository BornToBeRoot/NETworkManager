using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class TracerouteHopStatisticsComparerTests
{
    private static readonly IPAddress Router = IPAddress.Parse("10.0.0.1");

    /// <summary>
    ///     Hop with the given round-trip times (null: a lost ping).
    /// </summary>
    private static TracerouteHopInfo Hop(int hop, params long?[] times)
    {
        var info = new TracerouteHopInfo(hop, IPStatus.Unknown, 0, IPStatus.Unknown, 0, IPStatus.Unknown, 0, Router,
            string.Empty, null) { Statistics = new TracerouteHopStatistics() };

        foreach (var time in times)
            info.Statistics.Add(time is { } value
                ? new TracerouteProbe(IPStatus.TtlExpired, Router, value)
                : new TracerouteProbe(IPStatus.TimedOut, null, 4000));

        return info;
    }

    private static int[] Sort(string name, bool descending, params TracerouteHopInfo[] hops)
    {
        return hops.Order(TracerouteHopStatisticsComparer.Create(name, descending)).Select(x => x.Hop).ToArray();
    }

    [Fact]
    public void WithoutReplyIsFirstWhenDescending()
    {
        // Worst hop first: the hop that doesn't answer before the slowest one
        Assert.Equal([2, 3, 1], Sort("Average", true, Hop(1, 10), Hop(2, (long?)null), Hop(3, 50)));
    }

    [Fact]
    public void WithoutReplyIsLastWhenAscending()
    {
        Assert.Equal([1, 3, 2], Sort("Average", false, Hop(1, 10), Hop(2, (long?)null), Hop(3, 50)));
    }

    [Fact]
    public void SameValueByHop()
    {
        Assert.Equal([1, 3, 2], Sort("PacketLoss", true, Hop(3, (long?)null), Hop(2, 5), Hop(1, (long?)null)));
    }

    [Fact]
    public void OnlyStatistics()
    {
        Assert.NotNull(TracerouteHopStatisticsComparer.Create("Jitter", false));
        Assert.Null(TracerouteHopStatisticsComparer.Create("Hostname", false));
    }
}
