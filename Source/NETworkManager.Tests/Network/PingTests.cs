using System.Net.NetworkInformation;
using NETworkManager.Models.Network;
using Xunit;
using Ping = NETworkManager.Models.Network.Ping;

namespace NETworkManager.Tests.Network;

public class PingTests
{
    [Theory]
    [InlineData(IPStatus.Success, 0, "<1 ms")]
    [InlineData(IPStatus.Success, 12, "12 ms")]
    [InlineData(IPStatus.TtlExpired, 5, "5 ms")]
    [InlineData(IPStatus.TimedOut, 0, "-/-")]
    [InlineData(IPStatus.Unknown, 0, "-/-")]
    [InlineData(IPStatus.DestinationHostUnreachable, 3, "-/-")]
    public void TimeToString(IPStatus status, long time, string expected)
    {
        Assert.Equal(expected, Ping.TimeToString(status, time));
    }

    [Theory]
    [InlineData(IPStatus.Success, true)]
    [InlineData(IPStatus.TtlExpired, true)]
    [InlineData(IPStatus.TimedOut, false)]
    [InlineData(IPStatus.Unknown, false)]
    [InlineData(IPStatus.DestinationHostUnreachable, false)]
    public void HasReply(IPStatus status, bool expected)
    {
        Assert.Equal(expected, Ping.HasReply(status));
    }
}
