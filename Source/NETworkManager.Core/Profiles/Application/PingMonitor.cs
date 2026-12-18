using System;
using System.Collections.Generic;
using System.Linq;
using NETworkManager.Models.Network;
using NETworkManager.Settings;
using NETworkManager.Utilities;

namespace NETworkManager.Profiles.Application;

public static class PingMonitor
{
    /// <summary>
    ///     Gets the protocol of a profile: its own (if overridden), otherwise the one of its group (if overridden),
    ///     otherwise null (the protocol of the input of the Ping Monitor).
    /// </summary>
    /// <param name="profile">Profile.</param>
    /// <returns>Protocol, null if not overridden.</returns>
    public static HostMonitorMethod? GetMethod(ProfileInfo profile)
    {
        return GetMethod(profile, FindGroup(profile));
    }

    /// <summary>
    ///     Gets the protocol of a profile and its group, see <see cref="GetMethod(ProfileInfo)" />.
    /// </summary>
    /// <param name="profile">Profile.</param>
    /// <param name="group">Group of the profile, null if not found.</param>
    /// <returns>Protocol, null if not overridden.</returns>
    public static HostMonitorMethod? GetMethod(ProfileInfo profile, GroupInfo group)
    {
        if (profile.PingMonitor_OverrideMethod)
            return profile.PingMonitor_Method;

        return group is { PingMonitor_OverrideMethod: true } ? group.PingMonitor_Method : null;
    }

    /// <summary>
    ///     Gets the port of the TCP checks of a profile (used if the host is checked with TCP - protocol of the profile,
    ///     its group or the input): the one of its TCP options (if overridden), otherwise the one of its group (if
    ///     overridden), otherwise null (the port of the input). A port profile with its current name (also after a
    ///     rename); if it can't be found (deleted, or a profile file shared from another computer - port profiles are
    ///     saved in the settings), the port saved with the profile or group.
    /// </summary>
    /// <param name="profile">Profile.</param>
    /// <param name="portProfileNotFound">True if the port profile can't be found.</param>
    /// <returns>Port input, null if not overridden (or the port profile is not found and no port was saved).</returns>
    public static string GetPort(ProfileInfo profile, out bool portProfileNotFound)
    {
        return GetPort(profile, FindGroup(profile), SettingsManager.Current.PingMonitor_PortProfiles,
            out portProfileNotFound);
    }

    /// <summary>
    ///     Gets the port of the TCP checks of a profile and its group, see <see cref="GetPort(ProfileInfo, out bool)" />.
    /// </summary>
    /// <param name="profile">Profile.</param>
    /// <param name="group">Group of the profile, null if not found.</param>
    /// <param name="portProfiles">Port profiles of the Ping Monitor.</param>
    /// <param name="portProfileNotFound">True if the port profile can't be found.</param>
    /// <returns>Port input, null if not overridden (or the port profile is not found and no port was saved).</returns>
    public static string GetPort(ProfileInfo profile, GroupInfo group,
        IEnumerable<PingMonitorPortProfileInfo> portProfiles, out bool portProfileNotFound)
    {
        portProfileNotFound = false;

        if (profile.PingMonitor_OverrideTcpOptions)
            return PingMonitorPortProfile.Decode(profile.PingMonitor_Port, profile.PingMonitor_PortInput, portProfiles,
                out portProfileNotFound);

        return group is { PingMonitor_OverrideTcpOptions: true }
            ? PingMonitorPortProfile.Decode(group.PingMonitor_Port, group.PingMonitor_PortInput, portProfiles,
                out portProfileNotFound)
            : null;
    }

    /// <summary>
    ///     Gets the options of the HTTP checks of a profile: its own (if overridden), otherwise the ones of its group (if
    ///     overridden), otherwise the ones of the settings. Each level as a whole (no merge of single options).
    /// </summary>
    /// <param name="profile">Profile.</param>
    /// <param name="group">Group of the profile, null if not found.</param>
    /// <param name="settings">Settings (options of the Ping Monitor).</param>
    /// <returns>Options of the HTTP checks.</returns>
    public static HttpCheckOptions GetHttpOptions(ProfileInfo profile, GroupInfo group, SettingsInfo settings)
    {
        if (profile.PingMonitor_OverrideHttpOptions)
            return new HttpCheckOptions
            {
                Method = profile.PingMonitor_HttpMethod,
                StatusCodes = profile.PingMonitor_HttpStatusCodes,
                FollowRedirects = profile.PingMonitor_HttpFollowRedirects,
                IgnoreCertificateErrors = profile.PingMonitor_HttpIgnoreCertificateErrors,
                Content = profile.PingMonitor_HttpContent,
                ContentMode = profile.PingMonitor_HttpContentMode,
                ContentTarget = profile.PingMonitor_HttpContentTarget
            };

        if (group is { PingMonitor_OverrideHttpOptions: true })
            return new HttpCheckOptions
            {
                Method = group.PingMonitor_HttpMethod,
                StatusCodes = group.PingMonitor_HttpStatusCodes,
                FollowRedirects = group.PingMonitor_HttpFollowRedirects,
                IgnoreCertificateErrors = group.PingMonitor_HttpIgnoreCertificateErrors,
                Content = group.PingMonitor_HttpContent,
                ContentMode = group.PingMonitor_HttpContentMode,
                ContentTarget = group.PingMonitor_HttpContentTarget
            };

        return GetHttpOptions(settings);
    }

    /// <summary>
    ///     Gets the options of the HTTP checks of the settings (hosts added with the input, profiles and groups that don't
    ///     override them).
    /// </summary>
    /// <param name="settings">Settings.</param>
    /// <returns>Options of the HTTP checks.</returns>
    public static HttpCheckOptions GetHttpOptions(SettingsInfo settings)
    {
        return new HttpCheckOptions
        {
            Method = settings.PingMonitor_HTTPMethod,
            StatusCodes = settings.PingMonitor_HTTPStatusCodes,
            FollowRedirects = settings.PingMonitor_HTTPFollowRedirects,
            IgnoreCertificateErrors = settings.PingMonitor_HTTPIgnoreCertificateErrors,
            Content = settings.PingMonitor_HTTPContent,
            ContentMode = settings.PingMonitor_HTTPContentMode,
            ContentTarget = settings.PingMonitor_HTTPContentTarget
        };
    }

    /// <summary>
    ///     Gets the options of the HTTP checks of a profile (from the loaded profile file and the current settings), see
    ///     <see cref="GetHttpOptions(ProfileInfo, GroupInfo, SettingsInfo)" />. Null if neither the profile nor its group
    ///     overrides them: the host uses the settings (applied on every start, like the timeout).
    /// </summary>
    /// <param name="profile">Profile.</param>
    /// <returns>Options of the profile or its group, null for the settings.</returns>
    public static HttpCheckOptions GetHttpOptionsOverride(ProfileInfo profile)
    {
        var group = FindGroup(profile);

        return profile.PingMonitor_OverrideHttpOptions || group is { PingMonitor_OverrideHttpOptions: true }
            ? GetHttpOptions(profile, group, SettingsManager.Current)
            : null;
    }

    /// <summary>
    ///     Gets the URL(s) of the HTTP checks of a profile (also used if the profile doesn't override the protocol and the
    ///     input of the Ping Monitor is HTTP(S)): its URL (default "https://{{Host}}") with <c>{{Host}}</c> replaced by its
    ///     host - once per host if it has several ("a; b").
    /// </summary>
    /// <param name="profile">Profile.</param>
    /// <returns>URL(s) as input of the Ping Monitor (several separated by "; "), null if the URL needs a host and there
    ///     is none.</returns>
    public static string GetUrl(ProfileInfo profile)
    {
        var url = string.IsNullOrWhiteSpace(profile.PingMonitor_Url)
            ? GlobalStaticConfiguration.PingMonitor_ProfileUrl
            : profile.PingMonitor_Url.Trim();

        if (!url.Contains($"{{{{{PlaceholderHelper.Host}}}}}", StringComparison.OrdinalIgnoreCase))
            return url;

        if (string.IsNullOrWhiteSpace(profile.PingMonitor_Host))
            return null;

        // Only a hostname or an IP address can be a URL: a range, subnet or exclusion is kept as it is, so the
        // validation of the input shows the error (instead of e.g. "https://10.0.0.0/24" with the path "/24")
        return string.Join("; ", profile.PingMonitor_Host
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => !HostRangeHelper.IsExclusion(x) &&
                         HostRangeHelper.Parse(x).Kind is HostRangeInputKind.IPAddress or HostRangeInputKind.Hostname
                ? PlaceholderHelper.Replace(url, PlaceholderHelper.Host, HttpUrlHelper.FormatHost(x))
                : x));
    }

    /// <summary>
    ///     Gets the check of a profile for its tooltip in the Ping Monitor: "icmp", "22/tcp", "HTTPS · 443/tcp" (port
    ///     profile) or "tcp" (the port of the input), null if neither the profile nor its group overrides the protocol
    ///     (the input is used).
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

        // Only a profile whose protocol is set (by the profile or its group): without, the protocol of the input is used
        // (its TCP options / URL only apply then, not shown here)
        var method = GetMethod(profile, group);

        if (method == null)
            return null;

        // HTTP(S): the scheme of the URL ("https"), with the request method and status codes if the profile or its group
        // overrides the options ("https · GET · 200-299")
        if (method == HostMonitorMethod.HTTP)
        {
            var scheme = HttpUrlHelper.TryParseList(GetUrl(profile), out var urls) ? urls[0].Scheme : "http(s)";

            if (!profile.PingMonitor_OverrideHttpOptions && group is not { PingMonitor_OverrideHttpOptions: true })
                return scheme;

            var options = GetHttpOptions(profile, group, SettingsManager.Current);

            return $"{scheme} · {options.Method} · {options.StatusCodes}";
        }

        if (method != HostMonitorMethod.TCP)
            return method.Value.ToString().ToLowerInvariant();

        var port = GetPort(profile, group, portProfileList, out _);

        // TCP without a port of the profile or group (the port of the input is used) or without a usable one (port
        // profile not found, no saved port)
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
