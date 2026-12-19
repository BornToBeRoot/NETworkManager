using System;
using System.Text.RegularExpressions;
using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class TimestampHelperTests
{
    [Fact]
    public void GetTimestampFilenamePrefixesTheTimestamp()
    {
        Assert.Matches(new Regex(@"^\d{14}_Settings\.json$"), TimestampHelper.GetTimestampFilename("Settings.json"));
    }

    [Theory]
    [InlineData("20261218103000_Settings.json", true)]
    [InlineData("20261218103000_corrupted_Settings.json", true)]
    [InlineData("20261318103000_Settings.json", false)]
    [InlineData("2026121810300_Settings.json", false)]
    [InlineData("Settings.json", false)]
    [InlineData("20261218103000_", false)]
    public void IsTimestampedFilename(string fileName, bool expected)
    {
        Assert.Equal(expected, TimestampHelper.IsTimestampedFilename(fileName));
    }

    [Fact]
    public void ExtractTimestampFromFilename()
    {
        Assert.Equal(new DateTime(2026, 12, 18, 10, 30, 0),
            TimestampHelper.ExtractTimestampFromFilename("20261218103000_Settings.json"));
    }

    [Fact]
    public void GetTimestampFilenameIsReadBack()
    {
        var fileName = TimestampHelper.GetTimestampFilename("Settings.json");

        Assert.True(TimestampHelper.IsTimestampedFilename(fileName));
        Assert.True((DateTime.Now - TimestampHelper.ExtractTimestampFromFilename(fileName)).Duration() < TimeSpan.FromMinutes(1));
    }
}
