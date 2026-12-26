using NETworkManager.Models.RemoteDesktop;
using Xunit;

namespace NETworkManager.Tests.RemoteDesktop;

/// <summary>
///     The values are passed to the RDP client and must match its documentation.
/// </summary>
public class GatewayUserSelectedCredsSourceTests
{
    [Theory]
    [InlineData(GatewayUserSelectedCredsSource.Userpass, 0)]
    [InlineData(GatewayUserSelectedCredsSource.Smartcard, 1)]
    [InlineData(GatewayUserSelectedCredsSource.Any, 4)]
    public void ValuesOfTheRdpClient(GatewayUserSelectedCredsSource value, uint expected)
    {
        Assert.Equal(expected, (uint)value);
    }
}
