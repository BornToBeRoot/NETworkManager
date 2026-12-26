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
}
