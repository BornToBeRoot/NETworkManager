using System.Net;
using System.Net.NetworkInformation;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class TracerouteHopInfoTests
{
    private static readonly IPAddress Router = IPAddress.Parse("10.0.0.1");

    [Fact]
    public void CloneKeepsTheValuesOfThisMoment()
    {
        // Exported in the background while the continuous mode goes on
        var hop = new TracerouteHopInfo(3, IPStatus.TtlExpired, 10, IPStatus.Unknown, 0, IPStatus.Unknown, 0, null,
            string.Empty, null) { Statistics = new TracerouteHopStatistics() };
        hop.Statistics.Add(new TracerouteProbe(IPStatus.TtlExpired, Router, 10));

        var clone = hop.Clone();

        hop.IPAddress = Router;
        hop.Hostname = "router.example.com";
        hop.Statistics.Add(new TracerouteProbe(IPStatus.TimedOut, null, 4000));

        Assert.Equal(3, clone.Hop);
        Assert.Equal(IPStatus.TtlExpired, clone.Status1);
        Assert.Equal(10, clone.Time1);
        Assert.Null(clone.IPAddress);
        Assert.Equal(string.Empty, clone.Hostname);
        Assert.NotSame(hop.Statistics, clone.Statistics);
        Assert.Equal(1, clone.Statistics.Sent);
        Assert.Equal(0, clone.Statistics.PacketLoss);
    }

    [Fact]
    public void CloneOfATraceHasNoStatistics()
    {
        var hop = new TracerouteHopInfo(1, IPStatus.TtlExpired, 1, IPStatus.TtlExpired, 2, IPStatus.TtlExpired, 3,
            Router, "router", null);

        var clone = hop.Clone();

        Assert.Null(clone.Statistics);
        Assert.Equal(Router, clone.IPAddress);
        Assert.Equal(3, clone.Time3);
    }
}
