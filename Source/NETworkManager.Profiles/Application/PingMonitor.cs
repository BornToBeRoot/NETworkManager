using System.Collections.Generic;
using System.Linq;
using NETworkManager.Models.Network;
using NETworkManager.Settings;

namespace NETworkManager.Profiles.Application;

public static class PingMonitor
{
    /// <summary>
    ///     Gets the protocol and port for a profile: its own (if overridden), otherwise the ones of its group (if
    ///     overridden), otherwise none (the protocol and port of the input of the Ping Monitor are used). A port profile
    ///     with its current name (also after a rename); if it can't be found (deleted, or a profile file shared from
    ///     another computer - port profiles are saved in the settings), the port saved with the profile or group.
    /// </summary>
    /// <param name="profile">Profile to get the protocol and port for.</param>
    /// <param name="portProfileNotFound">True if the port profile can't be found.</param>
    /// <returns>Protocol (null if not overridden) and port input (null for ICMP or if not overridden).</returns>
    public static (HostMonitorMethod? Method, string Port) GetMethodAndPort(ProfileInfo profile,
        out bool portProfileNotFound)
    {
        return GetMethodAndPort(profile, FindGroup(profile), SettingsManager.Current.PingMonitor_PortProfiles,
            out portProfileNotFound);
    }

    /// <summary>
    ///     Gets the protocol and port for a profile and its group, see
    ///     <see cref="GetMethodAndPort(ProfileInfo, out bool)" />.
    /// </summary>
    /// <param name="profile">Profile to get the protocol and port for.</param>
    /// <param name="group">Group of the profile, null if not found.</param>
    /// <param name="portProfiles">Port profiles of the Ping Monitor.</param>
    /// <param name="portProfileNotFound">True if the port profile can't be found.</param>
    /// <returns>Protocol (null if not overridden) and port input (null for ICMP or if not overridden).</returns>
    public static (HostMonitorMethod? Method, string Port) GetMethodAndPort(ProfileInfo profile, GroupInfo group,
        IEnumerable<PingMonitorPortProfileInfo> portProfiles, out bool portProfileNotFound)
    {
        portProfileNotFound = false;

        HostMonitorMethod method;
        int port;
        string portInput;

        if (profile.PingMonitor_OverrideMethod)
        {
            (method, port, portInput) =
                (profile.PingMonitor_Method, profile.PingMonitor_Port, profile.PingMonitor_PortInput);
        }
        else if (group is { PingMonitor_OverrideMethod: true })
        {
            (method, port, portInput) = (group.PingMonitor_Method, group.PingMonitor_Port, group.PingMonitor_PortInput);
        }
        else
        {
            return (null, null);
        }

        return method != HostMonitorMethod.TCP
            ? (method, null)
            : (method, PingMonitorPortProfile.Decode(port, portInput, portProfiles, out portProfileNotFound));
    }

    /// <summary>
    ///     Gets the check of a profile for its tooltip in the Ping Monitor: "icmp", "22/tcp" or "HTTPS · 443/tcp" (port
    ///     profile), null if neither the profile nor its group overrides the protocol (the input is used).
    /// </summary>
    /// <param name="profile">Profile.</param>
    /// <returns>Check of the profile, null if not overridden.</returns>
    public static string GetCheckText(ProfileInfo profile)
    {
        return GetCheckText(profile, FindGroup(profile), SettingsManager.Current.PingMonitor_PortProfiles);
    }

    /// <summary>
    ///     Gets the check of a profile and its group, see <see cref="GetCheckText(ProfileInfo)" />.
    /// </summary>
    /// <param name="profile">Profile.</param>
    /// <param name="group">Group of the profile, null if not found.</param>
    /// <param name="portProfiles">Port profiles of the Ping Monitor.</param>
    /// <returns>Check of the profile, null if not overridden.</returns>
    public static string GetCheckText(ProfileInfo profile, GroupInfo group,
        IEnumerable<PingMonitorPortProfileInfo> portProfiles)
    {
        var portProfileList = portProfiles as IList<PingMonitorPortProfileInfo> ?? [.. portProfiles];

        var (method, port) = GetMethodAndPort(profile, group, portProfileList, out _);

        if (method == null)
            return null;

        if (method != HostMonitorMethod.TCP)
            return method.Value.ToString().ToLowerInvariant();

        // TCP without a usable port (port profile not found, no saved port): the port has to be entered
        if (string.IsNullOrWhiteSpace(port))
            return "tcp";

        // A port ("22" -> "22/tcp") or a port profile with its port ("HTTPS · 443/tcp")
        if (PingMonitorPortProfile.TryParsePort(port, out var tcpPort))
            return PingMonitorPortProfile.Format(tcpPort);

        return PingMonitorPortProfile.TryResolvePort(port, portProfileList, out tcpPort)
            ? $"{port} · {PingMonitorPortProfile.Format(tcpPort)}"
            : port;
    }

    /// <summary>
    ///     Gets the group of a profile, null if it has none or it is not loaded (e.g. while the profile file is
    ///     switched) - <see cref="ProfileManager.GetGroupByName" /> throws in these cases.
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
