using System.Linq;
using NETworkManager.Models.Network;

namespace NETworkManager.Profiles.Application;

public static class Traceroute
{
    /// <summary>
    ///     Gets the mode of a profile: its own (if overridden), otherwise the one of its group (if overridden), otherwise
    ///     null (the mode of the Traceroute).
    /// </summary>
    /// <param name="profile">Profile.</param>
    /// <returns>Mode, null if not overridden.</returns>
    public static TracerouteMode? GetMode(ProfileInfo profile)
    {
        return GetMode(profile, FindGroup(profile));
    }

    /// <summary>
    ///     Gets the mode of a profile and its group, see <see cref="GetMode(ProfileInfo)" />.
    /// </summary>
    /// <param name="profile">Profile.</param>
    /// <param name="group">Group of the profile, null if not found.</param>
    /// <returns>Mode, null if not overridden.</returns>
    public static TracerouteMode? GetMode(ProfileInfo profile, GroupInfo group)
    {
        if (profile.Traceroute_OverrideMode)
            return profile.Traceroute_Mode;

        return group is { Traceroute_OverrideMode: true } ? group.Traceroute_Mode : null;
    }

    /// <summary>
    ///     Gets the group of a profile, null if it has none or it is not loaded (e.g. while the profile file is
    ///     switched).
    /// </summary>
    /// <param name="profile">Profile.</param>
    /// <returns>Group of the profile, null if not found.</returns>
    private static GroupInfo FindGroup(ProfileInfo profile)
    {
        return string.IsNullOrWhiteSpace(profile.Group)
            ? null
            : ProfileManager.LoadedProfileFileData?.Groups.FirstOrDefault(x => x.Name.Equals(profile.Group));
    }
}
