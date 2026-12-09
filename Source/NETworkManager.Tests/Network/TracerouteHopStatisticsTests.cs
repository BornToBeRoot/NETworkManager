using System.Net;
using System.Net.NetworkInformation;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class TracerouteHopStatisticsTests
{
    private static readonly IPAddress Router1 = IPAddress.Parse("10.0.0.1");
    private static readonly IPAddress Router2 = IPAddress.Parse("10.0.0.2");

    [Fact]
    public void WithoutPings()
    {
        var statistics = new TracerouteHopStatistics();

        Assert.Equal(0, statistics.Sent);
        Assert.Equal(0, statistics.PacketLoss);
        Assert.Null(statistics.LastStatus);
        Assert.Null(statistics.Average);
        Assert.Equal("-/-", statistics.LastText);
        Assert.Empty(statistics.Addresses);
    }

    [Fact]
    public void CountsAndTimes()
    {
        var statistics = new TracerouteHopStatistics();

        statistics.Add(new TracerouteProbe(IPStatus.TtlExpired, Router1, 10));
        statistics.Add(new TracerouteProbe(IPStatus.TimedOut, null, 4000));
        statistics.Add(new TracerouteProbe(IPStatus.TtlExpired, Router1, 20));

        Assert.Equal(3, statistics.Sent);
        Assert.Equal(2, statistics.Received);
        Assert.Equal(1, statistics.Lost);
        Assert.Equal(33.33, statistics.PacketLoss);
        Assert.Equal(20, statistics.Last);
        Assert.Equal(10, statistics.Minimum);
        Assert.Equal(15, statistics.Average);
        Assert.Equal(20, statistics.Maximum);
        Assert.Equal(10, statistics.Jitter);
    }

    [Fact]
    public void LastIsEmptyAfterALostPing()
    {
        var statistics = new TracerouteHopStatistics();

        statistics.Add(new TracerouteProbe(IPStatus.Success, Router1, 10));
        statistics.Add(new TracerouteProbe(IPStatus.TimedOut, null, 4000));

        Assert.Null(statistics.Last);
        Assert.Equal(IPStatus.TimedOut, statistics.LastStatus);
        Assert.Equal(10, statistics.Maximum);
    }

    [Fact]
    public void UnreachableReplyIsLostButItsAddressIsKept()
    {
        var statistics = new TracerouteHopStatistics();

        Assert.True(statistics.Add(new TracerouteProbe(IPStatus.DestinationHostUnreachable, Router1, 3)));

        Assert.Equal(0, statistics.Received);
        Assert.Equal([Router1], statistics.Addresses);
    }

    [Fact]
    public void AddressesInTheOrderTheyWereSeen()
    {
        // Load balancing or a changed path: the hop is answered by different routers
        var statistics = new TracerouteHopStatistics();

        Assert.True(statistics.Add(new TracerouteProbe(IPStatus.TtlExpired, Router1, 5)));
        Assert.False(statistics.Add(new TracerouteProbe(IPStatus.TtlExpired, IPAddress.Parse("10.0.0.1"), 5)));
        Assert.True(statistics.Add(new TracerouteProbe(IPStatus.TtlExpired, Router2, 5)));
        Assert.False(statistics.Add(new TracerouteProbe(IPStatus.TimedOut, null, 4000)));

        Assert.Equal([Router1, Router2], statistics.Addresses);
    }

    [Fact]
    public void NewAddressIsANewList()
    {
        // The details of the hop bind to the list: the same list would not be shown again by NotifyChanged
        var statistics = new TracerouteHopStatistics();

        statistics.Add(new TracerouteProbe(IPStatus.TtlExpired, Router1, 5));
        var addresses = statistics.Addresses;

        statistics.Add(new TracerouteProbe(IPStatus.TtlExpired, Router1, 5));
        Assert.Same(addresses, statistics.Addresses);

        statistics.Add(new TracerouteProbe(IPStatus.TtlExpired, Router2, 5));
        Assert.NotSame(addresses, statistics.Addresses);
        Assert.Equal([Router1], addresses);
    }

    [Fact]
    public void CloneKeepsTheValuesOfThisMoment()
    {
        var statistics = new TracerouteHopStatistics();

        statistics.Add(new TracerouteProbe(IPStatus.TtlExpired, Router1, 10));
        statistics.Add(new TracerouteProbe(IPStatus.TtlExpired, Router1, 20));

        var clone = statistics.Clone();

        statistics.Add(new TracerouteProbe(IPStatus.TimedOut, null, 4000));
        statistics.Add(new TracerouteProbe(IPStatus.TtlExpired, Router2, 60));

        Assert.Equal(2, clone.Sent);
        Assert.Equal(2, clone.Received);
        Assert.Equal(0, clone.PacketLoss);
        Assert.Equal(IPStatus.TtlExpired, clone.LastStatus);
        Assert.Equal(20, clone.Last);
        Assert.Equal(10, clone.Minimum);
        Assert.Equal(15, clone.Average);
        Assert.Equal(20, clone.Maximum);
        Assert.Equal(10, clone.Jitter);
        Assert.Equal([Router1], clone.Addresses);

        Assert.Equal(4, statistics.Sent);
        Assert.Equal(60, statistics.Maximum);
    }

    [Fact]
    public void NotifyChangedUpdatesAllBindings()
    {
        var statistics = new TracerouteHopStatistics();
        string propertyName = "not raised";

        statistics.PropertyChanged += (_, e) => propertyName = e.PropertyName;
        statistics.NotifyChanged();

        Assert.Equal(string.Empty, propertyName);
    }
}
