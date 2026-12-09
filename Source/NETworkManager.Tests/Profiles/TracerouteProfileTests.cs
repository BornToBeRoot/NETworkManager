using NETworkManager.Models.Network;
using NETworkManager.Profiles;
using Xunit;
using TracerouteProfile = NETworkManager.Profiles.Application.Traceroute;

namespace NETworkManager.Tests.Profiles;

/// <summary>
///     Mode of a profile in the Traceroute: profile, then group, otherwise the mode of the Traceroute.
/// </summary>
public class TracerouteProfileTests
{
    [Fact]
    public void NoOverrideKeepsTheMode()
    {
        Assert.Null(TracerouteProfile.GetMode(new ProfileInfo(), new GroupInfo("Group")));
        Assert.Null(TracerouteProfile.GetMode(new ProfileInfo(), null));
    }

    [Fact]
    public void GroupOverride()
    {
        var group = new GroupInfo("Group")
            { Traceroute_OverrideMode = true, Traceroute_Mode = TracerouteMode.Continuous };

        Assert.Equal(TracerouteMode.Continuous, TracerouteProfile.GetMode(new ProfileInfo(), group));
    }

    [Fact]
    public void ProfileOverridesTheGroup()
    {
        var profile = new ProfileInfo { Traceroute_OverrideMode = true, Traceroute_Mode = TracerouteMode.Trace };
        var group = new GroupInfo("Group")
            { Traceroute_OverrideMode = true, Traceroute_Mode = TracerouteMode.Continuous };

        Assert.Equal(TracerouteMode.Trace, TracerouteProfile.GetMode(profile, group));
    }

    [Fact]
    public void CopiesKeepTheMode()
    {
        var group = new GroupInfo("Group")
            { Traceroute_OverrideMode = true, Traceroute_Mode = TracerouteMode.Continuous };
        var profile = new ProfileInfo { Traceroute_OverrideMode = true, Traceroute_Mode = TracerouteMode.Continuous };

        Assert.Equal(TracerouteMode.Continuous, new GroupInfo(group).Traceroute_Mode);
        Assert.True(new GroupInfo(group).Traceroute_OverrideMode);
        Assert.Equal(TracerouteMode.Continuous, new ProfileInfo(profile).Traceroute_Mode);
        Assert.True(new ProfileInfo(profile).Traceroute_OverrideMode);
    }
}
