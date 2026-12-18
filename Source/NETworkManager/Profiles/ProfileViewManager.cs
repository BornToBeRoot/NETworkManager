using System.Collections.Generic;
using NETworkManager.Controls;
using NETworkManager.Models;

namespace NETworkManager.Profiles;

/// <summary>
/// Provides centralized access to all available profile views within the application.
/// </summary>
/// <remarks>The ProfileViewManager class exposes a static list of ProfileViewInfo objects, each representing a
/// distinct application or tool, such as network utilities and monitoring features. This enables developers to
/// enumerate and display profile views, each associated with an icon and a profile group, for use in user interfaces or
/// configuration scenarios.</remarks>
public static class ProfileViewManager
{
    /// <summary>
    /// Gets a static collection of predefined profile view information, organized by general and application profiles.
    /// </summary>
    /// <remarks>The collection contains instances of ProfileViewInfo representing various network and
    /// application tools, each associated with an icon and a profile group. Use this property to access commonly used
    /// profiles for display or selection purposes.</remarks>
    public static List<ProfileViewInfo> List =>
    [
        // General
        new(ProfileName.General, new LucideIcon { Kind = LucideIconKind.Box },
            ProfileGroup.General),

        // Applications
        new(ProfileName.NetworkInterface, ApplicationIconManager.GetIcon(ApplicationName.NetworkInterface),
            ProfileGroup.Application),
        new(ProfileName.IPScanner, ApplicationIconManager.GetIcon(ApplicationName.IPScanner),
            ProfileGroup.Application),
        new(ProfileName.PortScanner, ApplicationIconManager.GetIcon(ApplicationName.PortScanner),
            ProfileGroup.Application),
        new(ProfileName.PingMonitor, ApplicationIconManager.GetIcon(ApplicationName.PingMonitor),
            ProfileGroup.Application),
        new(ProfileName.Traceroute, ApplicationIconManager.GetIcon(ApplicationName.Traceroute),
            ProfileGroup.Application),
        new(ProfileName.DNSLookup, ApplicationIconManager.GetIcon(ApplicationName.DNSLookup),
            ProfileGroup.Application),
        new(ProfileName.RemoteDesktop, ApplicationIconManager.GetIcon(ApplicationName.RemoteDesktop),
            ProfileGroup.Application),
        new(ProfileName.PowerShell, ApplicationIconManager.GetIcon(ApplicationName.PowerShell),
            ProfileGroup.Application),
        new(ProfileName.PuTTY, ApplicationIconManager.GetIcon(ApplicationName.PuTTY),
            ProfileGroup.Application),
        new(ProfileName.TigerVNC, ApplicationIconManager.GetIcon(ApplicationName.TigerVNC),
            ProfileGroup.Application),
        new(ProfileName.WebConsole, ApplicationIconManager.GetIcon(ApplicationName.WebConsole),
            ProfileGroup.Application),
        new(ProfileName.SNMP, ApplicationIconManager.GetIcon(ApplicationName.SNMP),
            ProfileGroup.Application),
        new(ProfileName.WakeOnLAN, ApplicationIconManager.GetIcon(ApplicationName.WakeOnLAN),
            ProfileGroup.Application),
        new(ProfileName.RDAP, ApplicationIconManager.GetIcon(ApplicationName.RDAP),
            ProfileGroup.Application),
        new(ProfileName.Whois, ApplicationIconManager.GetIcon(ApplicationName.Whois),
            ProfileGroup.Application),
        new(ProfileName.IPGeolocation, ApplicationIconManager.GetIcon(ApplicationName.IPGeolocation),
            ProfileGroup.Application),
    ];
}