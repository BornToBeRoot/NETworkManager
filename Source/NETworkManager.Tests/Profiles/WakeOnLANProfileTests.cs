using System.Linq;
using NETworkManager.Profiles;
using Xunit;
using WakeOnLANProfile = NETworkManager.Profiles.Application.WakeOnLAN;

namespace NETworkManager.Tests.Profiles;

/// <summary>
///     Broadcast address of a profile in Wake on LAN: profile, then group, otherwise none.
/// </summary>
public class WakeOnLANProfileTests
{
    private const string ProfileBroadcast = "192.168.1.255";
    private const string GroupBroadcast = "10.0.0.255";

    [Theory]
    [InlineData(true, true, ProfileBroadcast)]
    [InlineData(true, false, ProfileBroadcast)]
    [InlineData(false, true, GroupBroadcast)]
    [InlineData(false, false, "")]
    public void GetBroadcast(bool profileOverrides, bool groupOverrides, string expected)
    {
        Assert.Equal(expected,
            WakeOnLANProfile.GetBroadcast(CreateProfile(profileOverrides), CreateGroup(groupOverrides)));
    }

    [Fact]
    public void GetBroadcast_WithoutGroupOrValue()
    {
        Assert.Equal(string.Empty, WakeOnLANProfile.GetBroadcast(CreateProfile(false), null));
        Assert.Equal(string.Empty,
            WakeOnLANProfile.GetBroadcast(new ProfileInfo { WakeOnLAN_OverrideBroadcast = true }, CreateGroup(true)));
    }

    [Fact]
    public void CopiesKeepTheBroadcast()
    {
        Assert.True(new ProfileInfo(CreateProfile(true)).WakeOnLAN_OverrideBroadcast);
        Assert.Equal(ProfileBroadcast, new ProfileInfo(CreateProfile(true)).WakeOnLAN_Broadcast);
        Assert.True(new GroupInfo(CreateGroup(true)).WakeOnLAN_OverrideBroadcast);
        Assert.Equal(GroupBroadcast, new GroupInfo(CreateGroup(true)).WakeOnLAN_Broadcast);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Upgrade_ProfilesKeepTheirValues(int version, bool portsUpgraded)
    {
        var data = CreateData(version);

        data.Upgrade();

        var profiles = data.Groups.Single().Profiles;

        Assert.Equal(ProfileFileData.CurrentVersion, data.Version);
        Assert.Equal([true, false], profiles.Select(x => x.WakeOnLAN_OverrideBroadcast));
        Assert.Equal([portsUpgraded, false], profiles.Select(x => x.PortScanner_OverridePorts));
    }

    [Fact]
    public void Upgrade_CurrentVersionIsNotChanged()
    {
        var data = CreateData(ProfileFileData.CurrentVersion);

        data.Upgrade();

        Assert.DoesNotContain(data.Groups.Single().Profiles, x => x.WakeOnLAN_OverrideBroadcast);
    }

    private static ProfileFileData CreateData(int version)
    {
        var group = new GroupInfo("Group");
        var profile = CreateProfile(false);

        profile.PortScanner_Ports = "80";

        group.Profiles.Add(profile);
        group.Profiles.Add(new ProfileInfo { Name = "Without" });

        var data = new ProfileFileData { Version = version };
        data.Groups.Add(group);

        return data;
    }

    private static ProfileInfo CreateProfile(bool overrideBroadcast)
    {
        return new ProfileInfo
            { WakeOnLAN_OverrideBroadcast = overrideBroadcast, WakeOnLAN_Broadcast = ProfileBroadcast };
    }

    private static GroupInfo CreateGroup(bool overrideBroadcast)
    {
        return new GroupInfo("Group")
            { WakeOnLAN_OverrideBroadcast = overrideBroadcast, WakeOnLAN_Broadcast = GroupBroadcast };
    }
}
