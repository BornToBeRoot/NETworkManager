using System.Linq;
using System.Net;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class PingMonitorHostHelperTests
{
    private static readonly IPAddress A = IPAddress.Parse("10.0.0.1");
    private static readonly IPAddress B = IPAddress.Parse("10.0.0.2");
    private static readonly IPAddress V6 = IPAddress.Parse("2001:db8::1");

    [Fact]
    public void NothingMonitoredAddsAll()
    {
        var (hostsToAdd, alreadyMonitored) = PingMonitorHostHelper.SplitAlreadyMonitored([(A, null), (B, "b")], []);

        Assert.Equal([A, B], hostsToAdd.Select(x => x.ipAddress));
        Assert.Empty(alreadyMonitored);
    }

    [Fact]
    public void MonitoredIPAddressIsSkipped()
    {
        var (hostsToAdd, alreadyMonitored) =
            PingMonitorHostHelper.SplitAlreadyMonitored([(A, "server"), (B, null)], [IPAddress.Parse("10.0.0.1")]);

        Assert.Equal([B], hostsToAdd.Select(x => x.ipAddress));
        Assert.Equal([(A, "server")], alreadyMonitored);
    }

    [Fact]
    public void IPv6IsComparedByValue()
    {
        var (hostsToAdd, alreadyMonitored) =
            PingMonitorHostHelper.SplitAlreadyMonitored([(V6, null)], [IPAddress.Parse("2001:0db8:0:0::1")]);

        Assert.Empty(hostsToAdd);
        Assert.Single(alreadyMonitored);
    }

    [Fact]
    public void PortIsPartOfTheKey()
    {
        // TCP 443 is monitored, TCP 22 for the same IP address is added
        var (hostsToAdd, alreadyMonitored) =
            PingMonitorHostHelper.SplitAlreadyMonitored([(A, "server")], [22, 443], [(IPAddress.Parse("10.0.0.1"), 443)]);

        Assert.Equal([((A, "server"), 22)], hostsToAdd);
        Assert.Equal([((A, "server"), 443)], alreadyMonitored);
    }

    [Fact]
    public void EveryHostWithEveryPortInTheOrderOfTheInput()
    {
        var (hostsToAdd, _) = PingMonitorHostHelper.SplitAlreadyMonitored([(A, null), (B, null)], [80, 443], []);

        Assert.Equal([(A, 80), (A, 443), (B, 80), (B, 443)], hostsToAdd.Select(x => (x.host.ipAddress, x.port)));
    }

    [Fact]
    public void EntriesOfTheInputForTheSameIPAddressAreKept()
    {
        var (hostsToAdd, _) = PingMonitorHostHelper.SplitAlreadyMonitored([(A, "a"), (A, "alias")], [B]);

        Assert.Equal(2, hostsToAdd.Count);
    }
}
