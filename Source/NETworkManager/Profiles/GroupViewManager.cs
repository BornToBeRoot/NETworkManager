using System.Collections.Generic;
using NETworkManager.Controls;
using NETworkManager.Models;

namespace NETworkManager.Profiles;

public static class GroupViewManager
{
    // List of all applications
    public static List<GroupViewInfo> List =>
    [
        // General
        new GroupViewInfo(GroupViewName.General, new LucideIcon { Kind = LucideIconKind.Box }),

        // Applications
        new GroupViewInfo(GroupViewName.IPScanner, ApplicationIconManager.GetIcon(ApplicationName.IPScanner)),
        new GroupViewInfo(GroupViewName.PortScanner, ApplicationIconManager.GetIcon(ApplicationName.PortScanner)),
        new GroupViewInfo(GroupViewName.PingMonitor, ApplicationIconManager.GetIcon(ApplicationName.PingMonitor)),
        new GroupViewInfo(GroupViewName.Traceroute, ApplicationIconManager.GetIcon(ApplicationName.Traceroute)),
        new GroupViewInfo(GroupViewName.DNSLookup, ApplicationIconManager.GetIcon(ApplicationName.DNSLookup)),
        new GroupViewInfo(GroupViewName.RemoteDesktop, ApplicationIconManager.GetIcon(ApplicationName.RemoteDesktop)),
        new GroupViewInfo(GroupViewName.PowerShell, ApplicationIconManager.GetIcon(ApplicationName.PowerShell)),
        new GroupViewInfo(GroupViewName.PuTTY, ApplicationIconManager.GetIcon(ApplicationName.PuTTY)),
        new GroupViewInfo(GroupViewName.TigerVNC, ApplicationIconManager.GetIcon(ApplicationName.TigerVNC)),
        new GroupViewInfo(GroupViewName.SNMP, ApplicationIconManager.GetIcon(ApplicationName.SNMP)),
        new GroupViewInfo(GroupViewName.WakeOnLAN, ApplicationIconManager.GetIcon(ApplicationName.WakeOnLAN))
    ];
}