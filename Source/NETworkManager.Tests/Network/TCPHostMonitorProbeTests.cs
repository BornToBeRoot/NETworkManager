using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class TCPHostMonitorProbeTests
{
    [Fact]
    public void Name_IsTCP()
    {
        var probe = new TCPHostMonitorProbe(IPAddress.Loopback, 443, 1000);

        Assert.Equal("TCP", probe.Name);
    }

    [Fact]
    public void Constructor_InvalidPort_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TCPHostMonitorProbe(IPAddress.Loopback, 0, 1000));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TCPHostMonitorProbe(IPAddress.Loopback, 65536, 1000));
    }

    [Fact]
    public async Task ProbeAsync_OpenPort_ReturnsSuccess()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        try
        {
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;

            var info = await new TCPHostMonitorProbe(IPAddress.Loopback, port, 2000).ProbeAsync(CancellationToken.None);

            Assert.Equal(IPStatus.Success, info.Status);
            Assert.Equal(HostMonitorMethod.TCP, info.Method);
            Assert.Equal(port, info.Port);
            Assert.True(info.Time >= 0);
            Assert.Equal(IPAddress.Loopback, info.IPAddress);
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public async Task ProbeAsync_ClosedPort_ReturnsDestinationPortUnreachable()
    {
        // Get a port that was free a moment ago: nothing listens on it anymore
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        var info = await new TCPHostMonitorProbe(IPAddress.Loopback, port, 2000).ProbeAsync(CancellationToken.None);

        Assert.Equal(IPStatus.DestinationPortUnreachable, info.Status);
        Assert.Equal(0, info.Time);
        Assert.Equal(port, info.Port);
    }

    [Fact]
    public async Task ProbeAsync_CanceledToken_ThrowsOperationCanceledException()
    {
        var probe = new TCPHostMonitorProbe(IPAddress.Loopback, 443, 2000);

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => probe.ProbeAsync(cts.Token));
    }
}
