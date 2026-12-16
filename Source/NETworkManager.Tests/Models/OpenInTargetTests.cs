using NETworkManager.Models;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Models;

public class OpenInTargetTests
{
    private static readonly OpenInTarget Host = new()
    {
        IPAddress = "10.0.0.1", Hostname = "server01.borntoberoot.net.", ASN = "AS15169", Url = "https://server01/"
    };

    [Theory]
    [InlineData(ApplicationName.PingMonitor, "server01.borntoberoot.net.")]
    [InlineData(ApplicationName.RemoteDesktop, "server01.borntoberoot.net.")]
    [InlineData(ApplicationName.WebConsole, "https://server01/")]
    public void HostIsTheHostnameOrTheUrlForTheWebConsole(ApplicationName application, string expected)
    {
        Assert.Equal(expected, Host.GetValue(application, OpenInValue.Host));
    }

    [Fact]
    public void HostIsTheIPAddressWithoutHostname()
    {
        var target = Host with { Hostname = "" };

        Assert.Equal("10.0.0.1", target.GetValue(ApplicationName.PortScanner, OpenInValue.Host));
    }

    [Theory]
    [InlineData(OpenInValue.IPAddress, "10.0.0.1")]
    [InlineData(OpenInValue.Hostname, "server01.borntoberoot.net.")]
    [InlineData(OpenInValue.ASN, "AS15169")]
    public void ValueOfASubmenuEntry(OpenInValue value, string expected)
    {
        Assert.Equal(expected, Host.GetValue(ApplicationName.RDAP, value));
    }

    [Theory]
    [InlineData(ApplicationName.WebConsole, OpenInValue.Host)]
    [InlineData(ApplicationName.DNSLookup, OpenInValue.Hostname)]
    [InlineData(ApplicationName.RDAP, OpenInValue.ASN)]
    public void MissingValueIsNull(ApplicationName application, OpenInValue value)
    {
        var target = new OpenInTarget { IPAddress = "10.0.0.1", Hostname = "" };

        Assert.Null(target.GetValue(application, value));
    }

    [Fact]
    public void RDAPNeedsAHostnameWithDomain()
    {
        var target = new OpenInTarget { Hostname = "gateway." };

        Assert.Null(target.GetValue(ApplicationName.RDAP, OpenInValue.Hostname));
        Assert.Equal("gateway.", target.GetValue(ApplicationName.DNSLookup, OpenInValue.Hostname));
    }

    [Theory]
    [InlineData(ApplicationName.PortScanner, ApplicationName.PortScanner, false)]
    [InlineData(ApplicationName.Traceroute, ApplicationName.Traceroute, false)]
    [InlineData(ApplicationName.DNSLookup, ApplicationName.DNSLookup, true)]
    [InlineData(ApplicationName.PortScanner, ApplicationName.IPScanner, true)]
    public void ToolItselfIsNotShownExceptTheDNSLookup(ApplicationName application, ApplicationName source,
        bool expected)
    {
        Assert.Equal(expected, OpenInTarget.IsShown(application, source));
    }

    [Fact]
    public void DNSLookupAndRDAPHaveASubmenu()
    {
        Assert.Equal([OpenInValue.IPAddress, OpenInValue.Hostname], OpenInTarget.GetValues(ApplicationName.DNSLookup));
        Assert.Equal([OpenInValue.IPAddress, OpenInValue.Hostname, OpenInValue.ASN],
            OpenInTarget.GetValues(ApplicationName.RDAP));
        Assert.Equal([OpenInValue.Host], OpenInTarget.GetValues(ApplicationName.PuTTY));
    }

    [Fact]
    public void FromHostWithIPAddress()
    {
        var target = OpenInTarget.FromHost("2001:db8::1");

        Assert.Equal("2001:db8::1", target.IPAddress);
        Assert.Null(target.Hostname);
        Assert.Equal("https://[2001:db8::1]/", target.Url);
    }

    [Fact]
    public void FromHostWithHostname()
    {
        var target = OpenInTarget.FromHost("mail.borntoberoot.net");

        Assert.Null(target.IPAddress);
        Assert.Equal("mail.borntoberoot.net", target.Hostname);
        Assert.Equal("https://mail.borntoberoot.net/", target.Url);
    }

    [Fact]
    public void PortScannerHostUsesThePreferredOpenWebPort()
    {
        PortScannerPortInfo Port(int port, PortState state) =>
            new(System.Net.IPAddress.Parse("10.0.0.1"), "server01.", port, null, state);

        var target = PortScannerPortInfo.GetOpenInTarget([
            Port(22, PortState.Open), Port(8080, PortState.Open), Port(443, PortState.Closed)
        ]);

        Assert.Equal("10.0.0.1", target.IPAddress);
        Assert.Equal("server01.", target.Hostname);
        Assert.Equal("http://server01:8080/", target.Url);
    }

    [Fact]
    public void PortScannerPortWithoutOpenWebPortHasNoUrl()
    {
        var target = new PortScannerPortInfo(System.Net.IPAddress.Parse("10.0.0.1"), "", 22, null, PortState.Open)
            .OpenInTarget;

        Assert.Null(target.Hostname);
        Assert.Null(target.Url);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void FromHostWithoutHostIsNull(string host)
    {
        Assert.Null(OpenInTarget.FromHost(host));
    }
}
