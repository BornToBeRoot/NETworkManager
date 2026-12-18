using NETworkManager.Settings;
using Xunit;

namespace NETworkManager.Tests.Settings;

public class SettingsManagerTests
{
    [Theory]
    [InlineData("2026.12.18.0", true)]
    [InlineData("2026.12.19.0", true)]
    [InlineData("2027.1.10.0", true)]
    [InlineData("2026.12.17.0", false)]
    [InlineData("2026.11.15.0", false)]
    [InlineData("2023.3.7.0", false)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("not a version", false)]
    public void IsUpgradeable(string version, bool expected)
    {
        Assert.Equal(expected, SettingsManager.IsUpgradeable(version));
    }
}
