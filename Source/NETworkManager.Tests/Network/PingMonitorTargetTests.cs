using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

/// <summary>
///     Target of the Ping Monitor run command: protocol from the input or the type (icmp, tcp, http, https).
/// </summary>
public class PingMonitorTargetTests
{
    private static readonly PingMonitorPortProfileInfo Proxmox = new("Proxmox", 8006);
    private static readonly PingMonitorPortProfileInfo Https = new("HTTPS", 443);

    private static (PingMonitorTargetError Error, PingMonitorTargetResult Result) Resolve(string target,
        string port = null, string type = null)
    {
        var error = PingMonitorTarget.TryResolve(target, port, type, [Proxmox, Https], out var result);

        return (error, result);
    }

    [Fact]
    public void Tcp_PortProfileNamedLikeAProtocol()
    {
        // "ping 1.1.1.1 tcp https": the port profile HTTPS (resolved to 443 when the check starts)
        var (error, result) = Resolve("1.1.1.1", "https", "tcp");

        Assert.Equal(PingMonitorTargetError.None, error);
        Assert.Equal(new PingMonitorTargetResult(HostMonitorMethod.TCP, "1.1.1.1", "https"), result);
        Assert.True(PingMonitorPortProfile.TryResolvePort(result.Port, [Https], out var port));
        Assert.Equal(443, port);
    }

    [Theory]
    // Without a type: from the input
    [InlineData("10.0.0.1; server-01", null, HostMonitorMethod.ICMP, "10.0.0.1; server-01", null)]
    [InlineData("10.0.0.1", "443", HostMonitorMethod.TCP, "10.0.0.1", "443")]
    [InlineData("10.0.0.1", "Proxmox", HostMonitorMethod.TCP, "10.0.0.1", "Proxmox")]
    [InlineData("https://borntoberoot.net/health", null, HostMonitorMethod.HTTP, "https://borntoberoot.net/health", null)]
    [InlineData("https://a.example; http://10.0.0.1:8080", null, HostMonitorMethod.HTTP, "https://a.example; http://10.0.0.1:8080", null)]
    // Another scheme: its host
    [InlineData("ssh://server-01", null, HostMonitorMethod.ICMP, "server-01", null)]
    public void WithoutType(string target, string port, HostMonitorMethod method, string resolvedTarget,
        string resolvedPort)
    {
        var (error, result) = Resolve(target, port);

        Assert.Equal(PingMonitorTargetError.None, error);
        Assert.Equal(new PingMonitorTargetResult(method, resolvedTarget, resolvedPort), result);
    }

    [Theory]
    [InlineData("https://google.com; 1.1.1.1", null, PingMonitorTargetError.MixedHostsAndUrls)]
    [InlineData("github.com;https://github.com", null, PingMonitorTargetError.MixedHostsAndUrls)]
    [InlineData("https://borntoberoot.net/health; 10.0.0.1", null, PingMonitorTargetError.MixedHostsAndUrls)]
    [InlineData("https://borntoberoot.net", "443", PingMonitorTargetError.PortIsPartOfUrl)]
    // Credentials: refused, not checked as the host
    [InlineData("https://user:password@example.com:8443/health", null, PingMonitorTargetError.InvalidUrl)]
    [InlineData("https://user:password@example.com; https://a.example", null, PingMonitorTargetError.InvalidUrl)]
    public void WithoutType_Errors(string target, string port, PingMonitorTargetError expected)
    {
        Assert.Equal(expected, Resolve(target, port).Error);
    }

    [Theory]
    // icmp: the hosts of URLs (e.g. a pasted link), also mixed with hosts
    [InlineData("https://borntoberoot.net/docs", "borntoberoot.net")]
    [InlineData("https://google.com; 1.1.1.1", "google.com; 1.1.1.1")]
    [InlineData("10.0.0.0/24", "10.0.0.0/24")]
    // A host after a URL with a path is not dropped (it is not part of the URL)
    [InlineData("https://borntoberoot.net/health; 10.0.0.1", "borntoberoot.net; 10.0.0.1")]
    [InlineData("https://borntoberoot.net/health;server-01", "borntoberoot.net; server-01")]
    [InlineData("https://borntoberoot.net/cart;jsessionid=1; 10.0.0.2", "borntoberoot.net; 10.0.0.2")]
    [InlineData("10.0.0.1; 10.0.0.2; server-01", "10.0.0.1; 10.0.0.2; server-01")]
    [InlineData("10.0.0.0/29; !10.0.0.1", "10.0.0.0/29; !10.0.0.1")]
    public void Icmp(string target, string resolvedTarget)
    {
        var (error, result) = Resolve(target, type: "icmp");

        Assert.Equal(PingMonitorTargetError.None, error);
        Assert.Equal(new PingMonitorTargetResult(HostMonitorMethod.ICMP, resolvedTarget, null), result);
    }

    [Fact]
    public void Icmp_WithPort_Error()
    {
        Assert.Equal(PingMonitorTargetError.IcmpHasNoPort, Resolve("10.0.0.1", "443", "icmp").Error);
    }

    [Theory]
    // tcp: the hosts of URLs, the port from the argument or the URL(s)
    [InlineData("https://borntoberoot.net:8443/x", null, "borntoberoot.net", "8443")]
    [InlineData("https://borntoberoot.net", null, "borntoberoot.net", "443")]
    [InlineData("https://borntoberoot.net", "22", "borntoberoot.net", "22")]
    [InlineData("10.0.0.1; server-01", "Proxmox", "10.0.0.1; server-01", "Proxmox")]
    [InlineData("https://borntoberoot.net/health; 10.0.0.1", "443", "borntoberoot.net; 10.0.0.1", "443")]
    public void Tcp(string target, string port, string resolvedTarget, string resolvedPort)
    {
        var (error, result) = Resolve(target, port, "TCP");

        Assert.Equal(PingMonitorTargetError.None, error);
        Assert.Equal(new PingMonitorTargetResult(HostMonitorMethod.TCP, resolvedTarget, resolvedPort), result);
    }

    [Theory]
    [InlineData("10.0.0.1")]
    // URLs with different ports: no port
    [InlineData("https://a.example; http://b.example")]
    public void Tcp_WithoutPort_Error(string target)
    {
        Assert.Equal(PingMonitorTargetError.MissingPort, Resolve(target, type: "tcp").Error);
    }

    [Theory]
    // http / https: hosts become URLs, with the port (the default port of the scheme is left out)
    [InlineData("github.com", null, "https", "https://github.com")]
    [InlineData("github.com", null, "http", "http://github.com")]
    [InlineData("proxmox-01.internal", "8006", "https", "https://proxmox-01.internal:8006")]
    [InlineData("proxmox-01.internal", "Proxmox", "https", "https://proxmox-01.internal:8006")]
    [InlineData("server-01", "443", "https", "https://server-01")]
    [InlineData("server-01", "80", "http", "http://server-01")]
    [InlineData("server-01", "443", "http", "http://server-01:443")]
    [InlineData("2001:db8::1", "8443", "https", "https://[2001:db8::1]:8443")]
    [InlineData("github.com; 10.0.0.1", null, "https", "https://github.com; https://10.0.0.1")]
    // URLs get the typed scheme (path and explicit port kept), mixed with hosts is fine with a type
    [InlineData("https://borntoberoot.net", null, "https", "https://borntoberoot.net")]
    [InlineData("https://borntoberoot.net/health", null, "http", "http://borntoberoot.net/health")]
    [InlineData("http://10.0.0.1:8080;server-01", null, "https", "https://10.0.0.1:8080; https://server-01")]
    // Another scheme: its host
    [InlineData("ssh://server-01", null, "https", "https://server-01")]
    [InlineData("github.com; https://borntoberoot.net/health", null, "https", "https://github.com; https://borntoberoot.net/health")]
    [InlineData("https://borntoberoot.net/health; github.com", null, "https", "https://borntoberoot.net/health; https://github.com")]
    [InlineData("github.com; 10.0.0.1", "8443", "https", "https://github.com:8443; https://10.0.0.1:8443")]
    public void Http(string target, string port, string type, string resolvedTarget)
    {
        var (error, result) = Resolve(target, port, type);

        Assert.Equal(PingMonitorTargetError.None, error);
        Assert.Equal(new PingMonitorTargetResult(HostMonitorMethod.HTTP, resolvedTarget, null), result);
    }

    [Theory]
    [InlineData("10.0.0.0/24", null, PingMonitorTargetError.HostCantBeUrl)]
    [InlineData("10.0.0.1-10", null, PingMonitorTargetError.HostCantBeUrl)]
    [InlineData("server-01; !10.0.0.1", null, PingMonitorTargetError.HostCantBeUrl)]
    [InlineData("server-01", "99999", PingMonitorTargetError.InvalidPort)]
    [InlineData("proxmox-01:8006", null, PingMonitorTargetError.InvalidHost)]
    [InlineData("https://user:password@example.com", null, PingMonitorTargetError.InvalidUrl)]
    [InlineData("server_01!", null, PingMonitorTargetError.InvalidHost)]
    [InlineData("server-01", "Unknown", PingMonitorTargetError.InvalidPort)]
    [InlineData("https://borntoberoot.net", "8443", PingMonitorTargetError.PortIsPartOfUrl)]
    public void Http_Errors(string target, string port, PingMonitorTargetError expected)
    {
        Assert.Equal(expected, Resolve(target, port, "https").Error);
    }

    [Fact]
    public void UnknownType_Error()
    {
        Assert.Equal(PingMonitorTargetError.UnknownType, Resolve("10.0.0.1", type: "udp").Error);
    }
}
