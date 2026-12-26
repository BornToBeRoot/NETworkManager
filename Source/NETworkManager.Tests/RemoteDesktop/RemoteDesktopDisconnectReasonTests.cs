using NETworkManager.Localization.Resources;
using NETworkManager.Models.RemoteDesktop;
using Xunit;

namespace NETworkManager.Tests.RemoteDesktop;

/// <summary>
///     Text and level of the disconnect codes of the RDP client.
/// </summary>
public class RemoteDesktopDisconnectReasonTests
{
    [Fact]
    public void GetText_KnownCode()
    {
        Assert.Equal(Strings.RemoteDesktopDisconnectReason_ByServer, RemoteDesktopDisconnectReason.GetText(3));
        Assert.Equal(Strings.RemoteDesktopDisconnectReason_NLARequired, RemoteDesktopDisconnectReason.GetText(2825));
        Assert.Equal(Strings.RemoteDesktopDisconnectReason_50331713, RemoteDesktopDisconnectReason.GetText(50331713));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(99999)]
    public void GetText_UnknownCodeIsShown(int code)
    {
        Assert.Contains(code.ToString(), RemoteDesktopDisconnectReason.GetText(code));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(516, true)]
    public void IsError(int code, bool expected)
    {
        Assert.Equal(expected, RemoteDesktopDisconnectReason.IsError(code));
    }
}
