using NETworkManager.Settings;
using Xunit;

namespace NETworkManager.Tests.Settings;

public class AutostartManagerTests
{
    [Fact]
    public void GetCommandQuotesThePath()
    {
        Assert.Equal("\"C:\\Program Files\\NETworkManager\\NETworkManager.exe\" --autostart",
            AutostartManager.GetCommand(@"C:\Program Files\NETworkManager\NETworkManager.exe"));
    }
}
