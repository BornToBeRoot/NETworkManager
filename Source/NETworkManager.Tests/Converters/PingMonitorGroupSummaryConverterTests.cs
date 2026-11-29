using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using NETworkManager.Converters;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Converters;

/// <summary>
///     Tests of <see cref="PingMonitorGroupSummaryConverter" />. The group needs WPF (collection view): the tests only run
///     on Windows. The WPF code is in separate methods, so the test methods can be loaded without WPF.
/// </summary>
public class PingMonitorGroupSummaryConverterTests
{
    private sealed record Host(string Group, bool IsRunning, bool IsPending, bool IsReachable) : IPingMonitorHostStatus;

    private static readonly Host[] Hosts =
    [
        new("a", true, false, true), // up
        new("a", true, false, true), // up
        new("a", true, false, false), // down
        new("a", true, true, false), // pending: neither up nor down
        new("a", false, false, true), // paused
        new("b", true, false, false) // other group
    ];

    private static void SkipUnlessWindows()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Needs WPF (Windows)");
    }

    [Theory]
    [InlineData("Up", "2")]
    [InlineData("Down", "1")]
    [InlineData("Paused", "1")]
    public void CountsTheHostsOfTheGroup(string parameter, string expected)
    {
        SkipUnlessWindows();

        Assert.Equal(expected, Convert(parameter));
    }

    [Fact]
    public void PausedIsVisibleWithPausedHosts()
    {
        SkipUnlessWindows();

        Assert.Equal(Visibility.Visible, Convert("PausedVisibility"));
    }

    [Fact]
    public void CountsAllHostsOfTheGroupAlsoIfFiltered()
    {
        SkipUnlessWindows();

        // Only the paused host is shown, the summary counts all hosts of the group
        Assert.Equal("2", Convert("Up", filterPaused: true));
    }

    private static object Convert(string parameter, bool filterPaused = false)
    {
        var view = new ListCollectionView(Hosts);
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(Host.Group)));

        if (filterPaused)
            view.Filter = x => !((Host)x).IsRunning;

        var group = (CollectionViewGroup)view.Groups[0];

        return new PingMonitorGroupSummaryConverter().Convert([group, 0, "{0}", Hosts], typeof(object), parameter,
            CultureInfo.InvariantCulture);
    }
}
