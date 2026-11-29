using System;
using System.Linq;

namespace NETworkManager.Models.Network;

/// <summary>
///     Filter of the hosts shown in the Ping Monitor (status check boxes and search). Only the display is filtered:
///     hidden hosts keep being pinged and notified.
/// </summary>
public static class PingMonitorHostFilter
{
    /// <summary>
    ///     Checks whether a host is shown.
    /// </summary>
    /// <param name="host">Status of the host.</param>
    /// <param name="showUp">Show the running hosts that are up.</param>
    /// <param name="showDown">Show the running hosts that are down.</param>
    /// <param name="showPaused">Show the paused hosts.</param>
    /// <param name="search">Search text, null or empty for all hosts.</param>
    /// <param name="values">Searched values of the host (e.g. title, IP address, hostname, group), null values are
    /// skipped.</param>
    /// <returns>True if the host is shown.</returns>
    /// <remarks>
    ///     A pending host (running, status not established yet) is shown with up or down, so a host that was just
    ///     added doesn't disappear until its status is known.
    /// </remarks>
    public static bool Matches(IPingMonitorHostStatus host, bool showUp, bool showDown, bool showPaused,
        string search, params string[] values)
    {
        var statusMatches = !host.IsRunning
            ? showPaused
            : host.IsPending
                ? showUp || showDown
                : host.IsReachable
                    ? showUp
                    : showDown;

        if (!statusMatches)
            return false;

        if (string.IsNullOrWhiteSpace(search))
            return true;

        var text = search.Trim();

        return values.Any(x => x?.Contains(text, StringComparison.OrdinalIgnoreCase) == true);
    }
}
