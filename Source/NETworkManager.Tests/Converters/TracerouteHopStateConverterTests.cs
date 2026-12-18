using System.Globalization;
using NETworkManager.Controls;
using NETworkManager.Converters;
using NETworkManager.Models.Network;
using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Converters;

/// <summary>
///     Tests of the status dot and tooltip of a hop of the continuous mode of the Traceroute.
/// </summary>
public class TracerouteHopStateConverterTests
{
    [Theory]
    [InlineData(TracerouteHopState.None, StatusLevel.None)]
    [InlineData(TracerouteHopState.Ok, StatusLevel.Success)]
    [InlineData(TracerouteHopState.Loss, StatusLevel.Warning)]
    // Not a problem of the path: neutral
    [InlineData(TracerouteHopState.RateLimited, StatusLevel.None)]
    [InlineData(TracerouteHopState.NoReply, StatusLevel.None)]
    [InlineData(TracerouteHopState.Down, StatusLevel.Error)]
    [InlineData(TracerouteHopState.Unreachable, StatusLevel.Error)]
    public void StatusLevelOfTheDot(TracerouteHopState state, StatusLevel expected)
    {
        Assert.Equal(expected,
            new TracerouteHopStateToStatusLevelConverter().Convert(state, typeof(StatusLevel), null,
                CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(TracerouteHopState.Ok)]
    [InlineData(TracerouteHopState.Loss)]
    [InlineData(TracerouteHopState.RateLimited)]
    [InlineData(TracerouteHopState.NoReply)]
    [InlineData(TracerouteHopState.Down)]
    [InlineData(TracerouteHopState.Unreachable)]
    public void EveryStateHasATooltip(TracerouteHopState state)
    {
        var text = new TracerouteHopStateToStringConverter().Convert(state, typeof(string), null,
            CultureInfo.InvariantCulture) as string;

        Assert.False(string.IsNullOrEmpty(text));
    }

    [Fact]
    public void NoTooltipWithoutPings()
    {
        Assert.Null(new TracerouteHopStateToStringConverter().Convert(TracerouteHopState.None, typeof(string), null,
            CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(TracerouteMode.Trace)]
    [InlineData(TracerouteMode.Continuous)]
    public void EveryModeHasAText(TracerouteMode mode)
    {
        var text = new TracerouteModeToStringConverter().Convert(mode, typeof(string), null,
            CultureInfo.InvariantCulture) as string;

        Assert.False(string.IsNullOrEmpty(text));
        Assert.NotEqual("-/-", text);
    }
}
