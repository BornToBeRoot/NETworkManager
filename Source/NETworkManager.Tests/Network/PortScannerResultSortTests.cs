using System.Linq;
using System.Net;
using NETworkManager.Models.Lookup;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class PortScannerResultSortTests
{
    private static PortScannerPortInfo Port(string ipAddress, int port, string service, PortState state = PortState.Open)
    {
        return new PortScannerPortInfo(IPAddress.Parse(ipAddress), null, port,
            new PortLookupInfo(port, TransportProtocol.Tcp, service, null), state);
    }

    private static readonly PortScannerPortInfo[] Results =
    [
        Port("10.0.0.10", 443, "https"),
        Port("10.0.0.2", 80, "http"),
        Port("10.0.0.2", 22, "ssh"),
        Port("10.0.0.10", 22, "ssh")
    ];

    private static string[] Order(System.Collections.Generic.IComparer<PortScannerPortInfo> comparer)
    {
        return Results.Order(comparer).Select(x => $"{x.IPAddress}:{x.Port}").ToArray();
    }

    [Fact]
    public void DefaultIsByIPAddressAndPort()
    {
        Assert.Equal(["10.0.0.2:22", "10.0.0.2:80", "10.0.0.10:22", "10.0.0.10:443"],
            Order(PortScannerResultSort.Create()));
    }

    [Fact]
    public void ColumnSortsThePortsOfEachHost()
    {
        // The hosts stay in the order of their IP address (groups), also descending
        Assert.Equal(["10.0.0.2:22", "10.0.0.2:80", "10.0.0.10:22", "10.0.0.10:443"],
            Order(PortScannerResultSort.Create("LookupInfo.Service", true)));
        Assert.Equal(["10.0.0.2:80", "10.0.0.2:22", "10.0.0.10:443", "10.0.0.10:22"],
            Order(PortScannerResultSort.Create("Port", true)));
    }

    [Fact]
    public void UnknownColumnIsNull()
    {
        Assert.Null(PortScannerResultSort.Create("IPAddress"));
    }

    [Fact]
    public void SameValueByPort()
    {
        PortScannerPortInfo[] results =
        [
            Port("10.0.0.2", 8080, "http"),
            Port("10.0.0.2", 22, "ssh"),
            Port("10.0.0.2", 80, "http")
        ];

        // The value of the column descending, ports with the same value ascending
        Assert.Equal([22, 80, 8080],
            results.Order(PortScannerResultSort.Create("LookupInfo.Service", true)).Select(x => x.Port));
    }

    [Fact]
    public void IPv4AndIPv6HostsStayGroups()
    {
        PortScannerPortInfo[] results =
        [
            Port("2001:db8::1", 443, "https"),
            Port("10.0.0.1", 443, "https"),
            Port("2001:db8::1", 22, "ssh"),
            Port("10.0.0.1", 22, "ssh"),
            Port("::1", 80, "http")
        ];

        var hosts = results.Order(PortScannerResultSort.Create("LookupInfo.Service")).Select(x => x.IPAddress)
            .ToArray();

        // Each host once in a row (one group), however IPv4 and IPv6 are ordered
        Assert.Equal(hosts.Distinct().Count(), hosts.Where((x, i) => i == 0 || !x.Equals(hosts[i - 1])).Count());
    }

    [Fact]
    public void WithoutLookupInfo()
    {
        PortScannerPortInfo[] results =
        [
            Port("10.0.0.1", 80, "http"),
            new(IPAddress.Parse("10.0.0.1"), null, 9999, null, PortState.Open)
        ];

        // (The description of both is empty: by port)
        foreach (var path in new[] { "LookupInfo.Service", "LookupInfo.Protocol" })
            Assert.Equal([9999, 80], results.Order(PortScannerResultSort.Create(path)).Select(x => x.Port));
    }
}
