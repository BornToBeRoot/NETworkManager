using NETworkManager.Models.RemoteDesktop;
using Xunit;

namespace NETworkManager.Tests.RemoteDesktop;

/// <summary>
///     Command line arguments of mstsc.exe.
/// </summary>
public class RemoteDesktopExternalTests
{
    [Theory]
    [InlineData("server-01", 3389, false, "/v:server-01:3389")]
    [InlineData("192.168.1.10", 3390, true, "/v:192.168.1.10:3390 /admin")]
    [InlineData("fd00::10", 3390, false, "/v:[fd00::10]:3390")]
    public void GetArguments(string host, int port, bool adminSession, string expected)
    {
        var arguments = RemoteDesktopExternal.GetArguments(new RemoteDesktopSessionInfo
        {
            Hostname = host, Port = port, AdminSession = adminSession
        });

        Assert.Equal(expected, string.Join(" ", arguments));
    }
}
