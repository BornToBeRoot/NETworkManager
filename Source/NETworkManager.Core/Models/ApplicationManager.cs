using NETworkManager.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NETworkManager.Models;

/// <summary>
///     Provides methods to manage applications.
/// </summary>
public static class ApplicationManager
{
    /// <summary>
    ///     Method to return all available applications in.
    /// </summary>
    /// <returns>IEnumerable with <see cref="ApplicationName" />.</returns>
    public static IEnumerable<ApplicationName> GetNames()
    {
        return Enum.GetValues<ApplicationName>();
    }

    /// <summary>
    ///     Method returns a default list with all <see cref="ApplicationInfo" /> and sets
    ///     the default properties for each application.
    /// </summary>
    /// <returns>IEnumerable with <see cref="ApplicationInfo" />.</returns>
    public static IEnumerable<ApplicationInfo> GetDefaultList()
    {
#pragma warning disable CS0618
        return [.. GetNames().Where(x => x != ApplicationName.None && x != ApplicationName.AWSSessionManager && x != ApplicationName.ARPTable && x != ApplicationName.DiscoveryProtocol).Select(name => new ApplicationInfo(name, true, name == ApplicationName.Dashboard))];
#pragma warning restore CS0618
    }

    /// <summary>
    ///     Gets the host to open in an application (e.g. the hostname of an IP Scanner result or the target of the run
    ///     command): for an application that resolves it via Windows (Remote Desktop, PuTTY, TigerVNC, PowerShell)
    ///     without the trailing dot (see <see cref="DNSClientHelper.SanitizeHostname" />). The other applications resolve
    ///     it via NETworkManager and keep the dot of a single-label name (see <see cref="DNSClientHelper.TrimTrailingDot" />).
    ///     Used by <c>NavigationManager.Open</c> for every request.
    /// </summary>
    /// <param name="name">Application to open.</param>
    /// <param name="host">Hostname or IP address (or another target, e.g. a URL or IP range).</param>
    /// <returns>Host for the application.</returns>
    public static string GetHostForApplication(ApplicationName name, string host)
    {
        // Not the Web Console: its target is a URL, created by WebConsoleUrlHelper (which also removes the dot)
        return name is ApplicationName.RemoteDesktop or ApplicationName.PuTTY or ApplicationName.TigerVNC
            or ApplicationName.PowerShell
            ? DNSClientHelper.SanitizeHostname(host)
            : host;
    }
}
