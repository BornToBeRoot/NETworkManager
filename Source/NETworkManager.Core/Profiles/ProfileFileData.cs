using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace NETworkManager.Profiles;

/// <summary>
/// Represents the data structure for a profile file, including versioning, backup information, and groups of profiles.
/// </summary>
/// <remarks>This class supports property change notification through the <see cref="INotifyPropertyChanged"/>
/// interface, allowing consumers to track changes to its properties. The <see cref="ProfilesChanged"/> property
/// indicates whether the data has been modified since it was last saved, but is not persisted when serializing the
/// object. Use this class to manage and persist user profile data, including handling schema migrations via the <see
/// cref="Version"/> property.</remarks>
public class ProfileFileData : INotifyPropertyChanged
{
    /// <summary>
    ///     Occurs when a property value changes.
    /// </summary>
    public event PropertyChangedEventHandler PropertyChanged;

    /// <summary>
    ///     Helper method to raise the <see cref="PropertyChanged" /> event and mark data as changed.
    /// </summary>
    /// <param name="propertyName">Name of the property that changed.</param>
    private void OnPropertyChanged([CallerMemberName] string propertyName = null)
    {
        ProfilesChanged = true;

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    /// <summary>
    ///     Indicates if the profile file data has been modified and needs to be saved.
    ///     This is not serialized to the file.
    /// </summary>
    [JsonIgnore]
    public bool ProfilesChanged { get; set; }

    /// <summary>
    ///     Current schema version of the profile file (see <see cref="Version" />). Version history:
    ///     <list type="bullet">
    ///         <item>1: Initial version.</item>
    ///         <item>
    ///             2: Port Scanner ports can be inherited from the group, a profile only uses its own ports if
    ///             <see cref="ProfileInfo.PortScanner_OverridePorts" /> is set.
    ///         </item>
    ///         <item>
    ///             3: The broadcast address of Wake on LAN can be inherited from the group, a profile only uses its own if
    ///             <see cref="ProfileInfo.WakeOnLAN_OverrideBroadcast" /> is set.
    ///         </item>
    ///         <item>
    ///             4: The admin (console) session of Remote Desktop can be inherited from the group, a profile or group only
    ///             uses its own option if <see cref="ProfileInfo.RemoteDesktop_OverrideAdminSession" /> is set. CredSSP
    ///             is on by default if it is overridden.
    ///         </item>
    ///         <item>
    ///             5: PowerShell was renamed to Terminal (see <see cref="Models.Terminal.PowerShellRename" />, before the
    ///             file is read).
    ///         </item>
    ///     </list>
    /// </summary>
    public const int CurrentVersion = 5;

    /// <summary>
    ///     Migrates the data from an older schema version to <see cref="CurrentVersion" />.
    /// </summary>
    public void Upgrade()
    {
        // Version 2: Port Scanner ports can be inherited from the group - profiles keep their own ports
        if (Version < 2)
        {
            foreach (var profile in Groups.SelectMany(x => x.Profiles)
                         .Where(x => !string.IsNullOrEmpty(x.PortScanner_Ports)))
                profile.PortScanner_OverridePorts = true;
        }

        // Version 3: Wake on LAN broadcast address can be inherited from the group - profiles keep their own
        if (Version < 3)
        {
            foreach (var profile in Groups.SelectMany(x => x.Profiles)
                         .Where(x => !string.IsNullOrEmpty(x.WakeOnLAN_Broadcast)))
                profile.WakeOnLAN_OverrideBroadcast = true;
        }

        // Version 4: Admin (console) session of Remote Desktop can be inherited from the group - profiles and groups
        // keep their own option
        if (Version < 4)
        {
            foreach (var group in Groups.Where(x => x.RemoteDesktop_AdminSession))
                group.RemoteDesktop_OverrideAdminSession = true;

            foreach (var profile in Groups.SelectMany(x => x.Profiles).Where(x => x.RemoteDesktop_AdminSession))
                profile.RemoteDesktop_OverrideAdminSession = true;

            // CredSSP is on by default - the old value was not used if it is not overridden
            foreach (var group in Groups.Where(x => !x.RemoteDesktop_OverrideCredSspSupport))
                group.RemoteDesktop_EnableCredSspSupport = true;

            foreach (var profile in Groups.SelectMany(x => x.Profiles)
                         .Where(x => !x.RemoteDesktop_OverrideCredSspSupport))
                profile.RemoteDesktop_EnableCredSspSupport = true;
        }

        Version = CurrentVersion;
    }

    /// <summary>
    ///     Schema version for handling migrations (see <see cref="CurrentVersion" />).
    /// </summary>
    public int Version
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = CurrentVersion;

    /// <summary>
    ///     Date of the last backup (used for daily backup tracking).
    /// </summary>
    public DateTime? LastBackup
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Working copy of groups containing profiles (runtime objects with SecureString passwords).
    ///     This is the single source of truth for profile data in memory.
    ///     Not serialized directly - use <see cref="GroupsSerializable"/> for JSON serialization.
    /// </summary>
    [JsonIgnore]
    public List<GroupInfo> Groups { get; set; } = [];

    /// <summary>
    ///     Serializable representation of groups for JSON persistence.
    ///     Gets: Converts working Groups to serializable format.
    ///     Sets: Converts deserialized data back to working Groups.
    /// </summary>
    [JsonPropertyName("Groups")]
    public List<GroupInfoSerializable> GroupsSerializable
    {
        get => [.. Groups.Select(g => new GroupInfoSerializable(g)
        {
            Profiles = [.. g.Profiles.Where(p => !p.IsDynamic).Select(p => new ProfileInfoSerializable(p)
            {
                IPScanner_SNMPCommunity = p.IPScanner_SNMPCommunity != null
                    ? Utilities.SecureStringHelper.ConvertToString(p.IPScanner_SNMPCommunity)
                    : string.Empty,
                IPScanner_SNMPAuth = p.IPScanner_SNMPAuth != null
                    ? Utilities.SecureStringHelper.ConvertToString(p.IPScanner_SNMPAuth)
                    : string.Empty,
                IPScanner_SNMPPriv = p.IPScanner_SNMPPriv != null
                    ? Utilities.SecureStringHelper.ConvertToString(p.IPScanner_SNMPPriv)
                    : string.Empty,
                IPScanner_WindowsPassword = p.IPScanner_WindowsPassword != null
                    ? Utilities.SecureStringHelper.ConvertToString(p.IPScanner_WindowsPassword)
                    : string.Empty,
                RemoteDesktop_Password = p.RemoteDesktop_Password != null
                    ? Utilities.SecureStringHelper.ConvertToString(p.RemoteDesktop_Password)
                    : string.Empty,
                RemoteDesktop_GatewayServerPassword = p.RemoteDesktop_GatewayServerPassword != null
                    ? Utilities.SecureStringHelper.ConvertToString(p.RemoteDesktop_GatewayServerPassword)
                    : string.Empty,
                SNMP_Community = p.SNMP_Community != null
                    ? Utilities.SecureStringHelper.ConvertToString(p.SNMP_Community)
                    : string.Empty,
                SNMP_Auth = p.SNMP_Auth != null
                    ? Utilities.SecureStringHelper.ConvertToString(p.SNMP_Auth)
                    : string.Empty,
                SNMP_Priv = p.SNMP_Priv != null
                    ? Utilities.SecureStringHelper.ConvertToString(p.SNMP_Priv)
                    : string.Empty
            })],
            IPScanner_SNMPCommunity = g.IPScanner_SNMPCommunity != null
                ? Utilities.SecureStringHelper.ConvertToString(g.IPScanner_SNMPCommunity)
                : string.Empty,
            IPScanner_SNMPAuth = g.IPScanner_SNMPAuth != null
                ? Utilities.SecureStringHelper.ConvertToString(g.IPScanner_SNMPAuth)
                : string.Empty,
            IPScanner_SNMPPriv = g.IPScanner_SNMPPriv != null
                ? Utilities.SecureStringHelper.ConvertToString(g.IPScanner_SNMPPriv)
                : string.Empty,
            IPScanner_WindowsPassword = g.IPScanner_WindowsPassword != null
                ? Utilities.SecureStringHelper.ConvertToString(g.IPScanner_WindowsPassword)
                : string.Empty,
            RemoteDesktop_Password = g.RemoteDesktop_Password != null
                ? Utilities.SecureStringHelper.ConvertToString(g.RemoteDesktop_Password)
                : string.Empty,
            RemoteDesktop_GatewayServerPassword = g.RemoteDesktop_GatewayServerPassword != null
                ? Utilities.SecureStringHelper.ConvertToString(g.RemoteDesktop_GatewayServerPassword)
                : string.Empty,
            SNMP_Community = g.SNMP_Community != null
                ? Utilities.SecureStringHelper.ConvertToString(g.SNMP_Community)
                : string.Empty,
            SNMP_Auth = g.SNMP_Auth != null
                ? Utilities.SecureStringHelper.ConvertToString(g.SNMP_Auth)
                : string.Empty,
            SNMP_Priv = g.SNMP_Priv != null
                ? Utilities.SecureStringHelper.ConvertToString(g.SNMP_Priv)
                : string.Empty
        }).Where(g => !g.IsDynamic)];

        set
        {
            Groups = value?.Select(gs => new GroupInfo(gs)
            {
                Profiles = [.. (gs.Profiles ?? []).Select(ps => new ProfileInfo(ps)
                {
                    // A profile is saved in its group: repairs profiles of a group that was renamed only by case
                    // (e.g. "servers" -> "Servers"), which kept the old name and couldn't find their group
                    Group = gs.Name,
                    TagsCollection = (ps.TagsCollection == null || ps.TagsCollection.Count == 0) && !string.IsNullOrEmpty(ps.Tags)
                        ? new Utilities.ObservableSetCollection<string>(ps.Tags.Split([';'], StringSplitOptions.RemoveEmptyEntries))
                        : ps.TagsCollection,
                    IPScanner_SNMPCommunity = !string.IsNullOrEmpty(ps.IPScanner_SNMPCommunity)
                        ? Utilities.SecureStringHelper.ConvertToSecureString(ps.IPScanner_SNMPCommunity)
                        : null,
                    IPScanner_SNMPAuth = !string.IsNullOrEmpty(ps.IPScanner_SNMPAuth)
                        ? Utilities.SecureStringHelper.ConvertToSecureString(ps.IPScanner_SNMPAuth)
                        : null,
                    IPScanner_SNMPPriv = !string.IsNullOrEmpty(ps.IPScanner_SNMPPriv)
                        ? Utilities.SecureStringHelper.ConvertToSecureString(ps.IPScanner_SNMPPriv)
                        : null,
                    IPScanner_WindowsPassword = !string.IsNullOrEmpty(ps.IPScanner_WindowsPassword)
                        ? Utilities.SecureStringHelper.ConvertToSecureString(ps.IPScanner_WindowsPassword)
                        : null,
                    RemoteDesktop_Password = !string.IsNullOrEmpty(ps.RemoteDesktop_Password)
                        ? Utilities.SecureStringHelper.ConvertToSecureString(ps.RemoteDesktop_Password)
                        : null,
                    RemoteDesktop_GatewayServerPassword = !string.IsNullOrEmpty(ps.RemoteDesktop_GatewayServerPassword)
                        ? Utilities.SecureStringHelper.ConvertToSecureString(ps.RemoteDesktop_GatewayServerPassword)
                        : null,
                    SNMP_Community = !string.IsNullOrEmpty(ps.SNMP_Community)
                        ? Utilities.SecureStringHelper.ConvertToSecureString(ps.SNMP_Community)
                        : null,
                    SNMP_Auth = !string.IsNullOrEmpty(ps.SNMP_Auth)
                        ? Utilities.SecureStringHelper.ConvertToSecureString(ps.SNMP_Auth)
                        : null,
                    SNMP_Priv = !string.IsNullOrEmpty(ps.SNMP_Priv)
                        ? Utilities.SecureStringHelper.ConvertToSecureString(ps.SNMP_Priv)
                        : null
                })],
                IPScanner_SNMPCommunity = !string.IsNullOrEmpty(gs.IPScanner_SNMPCommunity)
                    ? Utilities.SecureStringHelper.ConvertToSecureString(gs.IPScanner_SNMPCommunity)
                    : null,
                IPScanner_SNMPAuth = !string.IsNullOrEmpty(gs.IPScanner_SNMPAuth)
                    ? Utilities.SecureStringHelper.ConvertToSecureString(gs.IPScanner_SNMPAuth)
                    : null,
                IPScanner_SNMPPriv = !string.IsNullOrEmpty(gs.IPScanner_SNMPPriv)
                    ? Utilities.SecureStringHelper.ConvertToSecureString(gs.IPScanner_SNMPPriv)
                    : null,
                IPScanner_WindowsPassword = !string.IsNullOrEmpty(gs.IPScanner_WindowsPassword)
                    ? Utilities.SecureStringHelper.ConvertToSecureString(gs.IPScanner_WindowsPassword)
                    : null,
                RemoteDesktop_Password = !string.IsNullOrEmpty(gs.RemoteDesktop_Password)
                    ? Utilities.SecureStringHelper.ConvertToSecureString(gs.RemoteDesktop_Password)
                    : null,
                RemoteDesktop_GatewayServerPassword = !string.IsNullOrEmpty(gs.RemoteDesktop_GatewayServerPassword)
                    ? Utilities.SecureStringHelper.ConvertToSecureString(gs.RemoteDesktop_GatewayServerPassword)
                    : null,
                SNMP_Community = !string.IsNullOrEmpty(gs.SNMP_Community)
                    ? Utilities.SecureStringHelper.ConvertToSecureString(gs.SNMP_Community)
                    : null,
                SNMP_Auth = !string.IsNullOrEmpty(gs.SNMP_Auth)
                    ? Utilities.SecureStringHelper.ConvertToSecureString(gs.SNMP_Auth)
                    : null,
                SNMP_Priv = !string.IsNullOrEmpty(gs.SNMP_Priv)
                    ? Utilities.SecureStringHelper.ConvertToSecureString(gs.SNMP_Priv)
                    : null
            }).ToList() ?? [];
        }
    }
}
