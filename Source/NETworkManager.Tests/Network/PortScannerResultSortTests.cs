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
}
