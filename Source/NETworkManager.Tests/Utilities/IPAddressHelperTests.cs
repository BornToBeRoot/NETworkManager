using System.Net;
using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class IPAddressHelperTests
{
    [Theory]
    [InlineData("10.0.0.1", true)]
    [InlineData(" 10.0.0.1 ", true)]
    [InlineData("2001:db8::1", true)]
    [InlineData("::1", true)]
    [InlineData("10", false)]
    [InlineData("127.1", false)]
    [InlineData("server-01.borntoberoot.net", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsIPAddress(string host, bool expected)
    {
        Assert.Equal(expected, IPAddressHelper.IsIPAddress(host));
    }

    [Theory]
    [InlineData("10.0.0.1", true)]
    [InlineData("10.0.0.1; 2001:db8::1", true)]
    [InlineData("10.0.0.1; 10.0.0.2;", true)]
    [InlineData("10.0.0.1;; 10.0.0.2", true)]
    [InlineData("10.0.0.1; example.com", false)]
    [InlineData(";", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void AreIPAddresses(string hosts, bool expected)
    {
        Assert.Equal(expected, IPAddressHelper.AreIPAddresses(hosts));
    }

    [Theory]
    [InlineData("192.168.1.255", "192.168.1.255")]
    [InlineData(" 192.168.1.255 ", "192.168.1.255")]
    [InlineData("192.168.010.255", "192.168.10.255")]
    [InlineData("192.168.089.080", "192.168.89.80")]
    [InlineData("255.255.255.255", "255.255.255.255")]
    public void TryParseIPv4Address_Valid(string text, string expected)
    {
        Assert.True(IPAddressHelper.TryParseIPv4Address(text, out var ipAddress));
        Assert.Equal(IPAddress.Parse(expected), ipAddress);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("192.168.1")]
    [InlineData("192.168.1.256")]
    [InlineData("192.168.1.0/24")]
    [InlineData("::1")]
    public void TryParseIPv4Address_Invalid(string text)
    {
        Assert.False(IPAddressHelper.TryParseIPv4Address(text, out var ipAddress));
        Assert.Null(ipAddress);
    }

    [Theory]
    [InlineData("10.0.0.0/24", "10.0.0.0/24")]
    [InlineData(" 10.0.0.5/24 ", "10.0.0.0/24")]
    [InlineData("10.0.0.0/255.255.255.0", "10.0.0.0/24")]
    // Leading zeros are decimal, not octal (8.0.0.0) or invalid
    [InlineData("010.0.0.0/24", "10.0.0.0/24")]
    [InlineData("192.168.08.0/24", "192.168.8.0/24")]
    [InlineData("192.168.08.0/255.255.255.0", "192.168.8.0/24")]
    [InlineData("0.0.0.0/0", "0.0.0.0/0")]
    [InlineData("10.0.0.1/0", "0.0.0.0/0")]
    [InlineData("0.0.0.0/0.0.0.0", "0.0.0.0/0")]
    [InlineData("10.0.0.1/32", "10.0.0.1/32")]
    [InlineData("::/0", "::/0")]
    [InlineData("2001:db8::1/32", "2001:db8::/32")]
    [InlineData("::ffff:192.168.0.1/96", "::ffff:0:0/96")]
    public void TryParseSubnet_Valid(string text, string expected)
    {
        Assert.True(IPAddressHelper.TryParseSubnet(text, out var network));
        Assert.Equal(IPNetwork2.Parse(expected), network);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("10.0.0.0")]
    [InlineData("10.0.0.0/")]
    [InlineData("10.0.0.0/33")]
    [InlineData("10.0.0.0/+24")]
    [InlineData("10.0.0.0/024")]
    [InlineData("10.0.0.0/255.0.255.0")]
    [InlineData("10.0.0.0/24/24")]
    [InlineData("10.0.0/24")]
    [InlineData("10.0.0.256/24")]
    [InlineData("2001:db8::/129")]
    [InlineData("2001:db8::/255.255.255.0")]
    [InlineData("fe80::1%3/64")]
    [InlineData("server/24")]
    public void TryParseSubnet_Invalid(string text)
    {
        Assert.False(IPAddressHelper.TryParseSubnet(text, out var network));
        Assert.Null(network);
    }

    [Theory]
    [InlineData("10.0.0.1", "10.0.0.1", 0)]
    [InlineData("10.0.0.2", "10.0.0.10", -1)]
    // Unsigned: 128.0.0.0 and higher are not before 0.0.0.0
    [InlineData("0.0.0.0", "128.0.0.0", -1)]
    [InlineData("2001:db8::ffff", "2001:db8:1::", -1)]
    // A missing address (e.g. no broadcast address for IPv6) is the last one
    [InlineData(null, "10.0.0.1", 1)]
    [InlineData("10.0.0.1", null, -1)]
    [InlineData(null, null, 0)]
    public void CompareIPAddresses(string x, string y, int expected)
    {
        var result = IPAddressHelper.CompareIPAddresses(x == null ? null : IPAddress.Parse(x),
            y == null ? null : IPAddress.Parse(y));

        Assert.Equal(expected, System.Math.Sign(result));
    }
}
