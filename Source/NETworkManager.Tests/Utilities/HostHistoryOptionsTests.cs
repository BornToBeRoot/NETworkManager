using System.Collections.ObjectModel;
using System.Linq;
using NETworkManager.Models.Network;
using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

/// <summary>
///     Options of the hosts of a history (e.g. protocol and port of the Ping Monitor): the newest first, only hosts that
///     are still in the history.
/// </summary>
public class HostHistoryOptionsTests
{
    [Fact]
    public void SetAddsTheNewestFirstAndReplacesTheHost()
    {
        ObservableCollection<PingMonitorHostHistoryInfo> entries = [];
        ObservableCollection<string> history = ["server-02", "server-01"];

        HostHistoryOptions.Set(entries, history, new PingMonitorHostHistoryInfo("server-01", HostMonitorMethod.ICMP, null));
        HostHistoryOptions.Set(entries, history, new PingMonitorHostHistoryInfo("server-02", HostMonitorMethod.TCP, "22"));
        HostHistoryOptions.Set(entries, history, new PingMonitorHostHistoryInfo("server-01", HostMonitorMethod.TCP, "HTTPS"));

        Assert.Equal(["server-01", "server-02"], entries.Select(x => x.Host));
        Assert.Equal("HTTPS", HostHistoryOptions.Find(entries, "server-01").Port);
    }

    [Fact]
    public void ModeOfTheTraceroute()
    {
        // The mode a host was last traced with is restored when it is picked from the history
        ObservableCollection<TracerouteHostHistoryInfo> entries = [];
        ObservableCollection<string> history = ["1.1.1.1"];

        HostHistoryOptions.Set(entries, history, new TracerouteHostHistoryInfo("1.1.1.1", TracerouteMode.Trace));
        HostHistoryOptions.Set(entries, history, new TracerouteHostHistoryInfo("1.1.1.1", TracerouteMode.Continuous));

        Assert.Single(entries);
        Assert.Equal(TracerouteMode.Continuous, HostHistoryOptions.Find(entries, "1.1.1.1").Mode);
        Assert.Null(HostHistoryOptions.Find(entries, "8.8.8.8"));
    }

    [Fact]
    public void HostsThatLeftTheHistoryAreRemoved()
    {
        ObservableCollection<PortScannerHostHistoryInfo> entries =
            [new("old", "1-1024"), new("10.0.0.1", "22"), new("removed", "80")];

        // "old" dropped out of the history, "removed" was removed from the list
        HostHistoryOptions.Prune(entries, ["10.0.0.1"]);

        Assert.Equal(["10.0.0.1"], entries.Select(x => x.Host));
    }

    [Fact]
    public void NoHistoryKeepsNoOptions()
    {
        ObservableCollection<PortScannerHostHistoryInfo> entries = [];

        // "Number of stored entries" is 0: the history stays empty
        HostHistoryOptions.Set(entries, [], new PortScannerHostHistoryInfo("10.0.0.1", "22"));

        Assert.Empty(entries);
    }

    [Fact]
    public void FindIsExactLikeTheHistory()
    {
        ObservableCollection<PortScannerHostHistoryInfo> entries = [new("Server-01", "22")];

        Assert.NotNull(HostHistoryOptions.Find(entries, "Server-01"));
        Assert.Null(HostHistoryOptions.Find(entries, "server-01"));
        Assert.Null(HostHistoryOptions.Find(entries, null));
    }
}
