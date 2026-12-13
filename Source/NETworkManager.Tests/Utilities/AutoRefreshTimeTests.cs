using System;
using System.Linq;
using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class AutoRefreshTimeTests
{
    [Theory]
    [InlineData(5, TimeUnit.Second, 5)]
    [InlineData(30, TimeUnit.Second, 30)]
    [InlineData(1, TimeUnit.Minute, 60)]
    [InlineData(5, TimeUnit.Minute, 300)]
    [InlineData(1, TimeUnit.Hour, 3600)]
    [InlineData(2, TimeUnit.Hour, 7200)]
    public void CalculatesTimeSpan(int value, TimeUnit timeUnit, int expectedSeconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds),
            AutoRefreshTime.CalculateTimeSpan(new AutoRefreshTimeInfo(value, timeUnit)));
    }

    [Fact]
    public void DNSLookupDefaults_ShortIntervalsAndTheScanIntervals()
    {
        var seconds = AutoRefreshTime.GetDNSLookupDefaults.Select(x => AutoRefreshTime.CalculateTimeSpan(x).TotalSeconds)
            .ToList();

        Assert.Equal([15, 30], seconds.Take(2));
        Assert.Equal(AutoRefreshTime.GetScanDefaults.Select(x => AutoRefreshTime.CalculateTimeSpan(x).TotalSeconds),
            seconds.Skip(2));
        // Ascending: the list of the tool
        Assert.Equal(seconds.Order(), seconds);
    }

    [Fact]
    public void ThrowsForNoTimeUnit()
    {
        Assert.Throws<Exception>(() => AutoRefreshTime.CalculateTimeSpan(new AutoRefreshTimeInfo(1, TimeUnit.None)));
    }
}
