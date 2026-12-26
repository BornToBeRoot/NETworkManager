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
        return GetMode(profile, ProfileManager.FindGroup(profile));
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
}