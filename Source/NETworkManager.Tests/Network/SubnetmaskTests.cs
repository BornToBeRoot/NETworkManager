using System.Net;
using System.Numerics;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class SubnetmaskTests
{
    [Theory]
    [InlineData("10.0.0.0/16", "/24", 24)]
    [InlineData("10.0.0.0/16", "24", 24)]
    [InlineData("10.0.0.0/16", " 255.255.255.0 ", 24)]
    // The same CIDR returns the subnet itself
    [InlineData("10.0.0.0/24", "/24", 24)]
    [InlineData("10.0.0.1/32", "/32", 32)]
    [InlineData("0.0.0.0/0", "/0", 0)]
    [InlineData("2001:db8::/32", "/48", 48)]
    [InlineData("2001:db8::/32", "/128", 128)]
    public void TryGetNewCidr_Valid(string subnet, string subnetmaskOrCidr, int expected)
    {
        Assert.True(Subnetmask.TryGetNewCidr(IPNetwork2.Parse(subnet), subnetmaskOrCidr, out var newCidr));
        Assert.Equal(expected, newCidr);
    }

    [Theory]
    [InlineData("10.0.0.0/24", "/16")]
    [InlineData("10.0.0.0/24", "255.255.0.0")]
    [InlineData("10.0.0.0/24", "/64")]
    [InlineData("2001:db8::/32", "/129")]
    // A subnet mask doesn't exist for IPv6 (it was used as /24)
    [InlineData("2001::/16", "255.255.255.0")]
    [InlineData("10.0.0.0/24", "abc")]
    [InlineData("10.0.0.0/24", "")]
    [InlineData("10.0.0.0/24", null)]
    public void TryGetNewCidr_Invalid(string subnet, string subnetmaskOrCidr)
    {
        Assert.False(Subnetmask.TryGetNewCidr(IPNetwork2.Parse(subnet), subnetmaskOrCidr, out var newCidr));
        Assert.Equal(0, newCidr);
    }

    [Theory]
    [InlineData("10.0.0.0/24", 24, "1")]
    [InlineData("10.0.0.0/8", 24, "65536")]
    [InlineData("2001:db8::/32", 64, "4294967296")]
    [InlineData("::/0", 128, "340282366920938463463374607431768211456")]
    public void GetSubnetCount(string subnet, int newCidr, string expected)
    {
        Assert.Equal(BigInteger.Parse(expected), Subnetmask.GetSubnetCount(IPNetwork2.Parse(subnet), newCidr));
    }
}
