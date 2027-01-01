using NETworkManager.Models;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class LLDPCDPPackageInfoTests
{
    [Theory]
    [InlineData("10.0.0.1", null, "10.0.0.1")]
    [InlineData("2001:db8::1; 10.0.0.1", null, "10.0.0.1")]
    [InlineData("2001:db8::1", "10.0.0.2", "10.0.0.2")]
    [InlineData(null, "00:11:22:33:44:55; 10.0.0.2", "10.0.0.2")]
    [InlineData("2001:db8::1", null, "2001:db8::1")]
    // Not configured
    [InlineData("0.0.0.0; 2001:db8::1", null, "2001:db8::1")]
    [InlineData("0.0.0.0; ::", "10.0.0.2", "10.0.0.2")]
    public void OpenInTarget_HasTheFirstAddress(string ipAddress, string management, string expected)
    {
        var target = new LLDPCDPPackageInfo { Device = "sw1", IPAddress = ipAddress, Management = management }.OpenInTarget;

        Assert.Equal(expected, target.IPAddress);
        Assert.Equal(expected, target.GetValue(ApplicationName.PingMonitor, OpenInValue.Host));
    }

    [Theory]
    [InlineData("fe80::1", "fe80::1%20")]
    [InlineData("fe80::1; 2001:db8::1", "2001:db8::1")]
    public void OpenInTarget_LinkLocalAddress_HasTheInterface(string ipAddress, string expected)
    {
        Assert.Equal(expected,
            new LLDPCDPPackageInfo { IPAddress = ipAddress, LocalInterfaceIndex = 20 }.OpenInTarget.IPAddress);
    }

    [Theory]
    [InlineData("00:11:22:33:44:55")]
    [InlineData("0.0.0.0")]
    public void OpenInTarget_IsNullWithoutAnAddress(string management)
    {
        Assert.Null(new LLDPCDPPackageInfo { Device = "sw1", Management = management }.OpenInTarget);
    }

    [Theory]
    [InlineData("10.0.0.2", "10.0.0.10", -1)]
    [InlineData("10.0.0.10", "10.0.0.2", 1)]
    [InlineData("10.0.0.2", "10.0.0.2", 0)]
    [InlineData(null, "10.0.0.2", -1)]
    [InlineData(null, null, 0)]
    public void CompareAddresses_ByValue(string x, string y, int expected)
    {
        Assert.Equal(expected, System.Math.Sign(LLDPCDPPackageInfo.CompareAddresses(
            new LLDPCDPPackageInfo { IPAddress = x }, new LLDPCDPPackageInfo { IPAddress = y })));
    }
}
