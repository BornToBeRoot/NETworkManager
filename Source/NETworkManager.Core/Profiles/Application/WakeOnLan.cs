namespace NETworkManager.Profiles.Application;

public static class WakeOnLAN
{
    /// <summary>
    ///     Gets the broadcast address of a profile: its own (if overridden), otherwise the one of its group (if
    ///     overridden), otherwise none.
    /// </summary>
    /// <param name="profile">Profile.</param>
    /// <returns>Broadcast address, empty if neither the profile nor its group has one.</returns>
    public static string GetBroadcast(ProfileInfo profile)
    {
        return GetBroadcast(profile, ProfileManager.FindGroup(profile));
    }

    /// <summary>
    ///     Gets the broadcast address of a profile and its group, see <see cref="GetBroadcast(ProfileInfo)" />.
    /// </summary>
    /// <param name="profile">Profile.</param>
    /// <param name="group">Group of the profile, null if not found.</param>
    /// <returns>Broadcast address, empty if neither the profile nor its group has one.</returns>
    public static string GetBroadcast(ProfileInfo profile, GroupInfo group)
    {
        var broadcast = profile.WakeOnLAN_OverrideBroadcast
            ? profile.WakeOnLAN_Broadcast
            : group is { WakeOnLAN_OverrideBroadcast: true }
                ? group.WakeOnLAN_Broadcast
                : null;

        return broadcast ?? string.Empty;
    }
}
