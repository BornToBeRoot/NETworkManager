using System.Net;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class NetworkInterfaceBroadcastAddressTests
{
    private static readonly (IPAddress, IPAddress)[] LocalAddresses =
    [
        Create("10.0.0.5", "255.0.0.0"),
        Create("10.1.2.5", "255.255.255.0"),
        Create("192.168.1.10", "255.255.255.0"),
        Create("172.16.0.1", "255.255.255.255"),
        Create("172.17.0.0", "255.255.255.254"),
        Create("1.2.3.4", "0.0.0.0")
    ];

    [Theory]
    [InlineData("192.168.1.50", "192.168.1.255")]
    [InlineData("10.5.0.1", "10.255.255.255")]
    // Several networks match: the smallest one
    [InlineData("10.1.2.99", "10.1.2.255")]
    public void LocalNetwork(string host, string expected)
    {
        Assert.Equal(IPAddress.Parse(expected),
            NetworkInterface.SelectBroadcastAddress(LocalAddresses, IPAddress.Parse(host)));
    }

    [Theory]
    [InlineData("192.168.2.50")]
    [InlineData("172.16.0.1")]
    [InlineData("172.17.0.1")]
    [InlineData("8.8.8.8")]
    [InlineData("fe80::1")]
    public void NoLocalNetworkWithBroadcast(string host)
    {
        Assert.Null(NetworkInterface.SelectBroadcastAddress(LocalAddresses, IPAddress.Parse(host)));
        Assert.Null(NetworkInterface.SelectBroadcastAddress([], IPAddress.Parse(host)));
    }

    private static (IPAddress, IPAddress) Create(string address, string subnetmask)
    {
        return (IPAddress.Parse(address), IPAddress.Parse(subnetmask));
    }
}
