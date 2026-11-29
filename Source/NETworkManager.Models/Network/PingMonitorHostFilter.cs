using System;
using System.Linq;

namespace NETworkManager.Models.Network;

/// <summary>
///     Status filter of the hosts in the Ping Monitor.
/// </summary>
public enum PingMonitorStatusFilter
{
    /// <summary>
    ///     All hosts.
    /// </summary>
    All,

    /// <summary>
    ///     Running hosts that are up.
    /// </summary>
    Up,

    /// <summary>
    ///     Running hosts that are down.
    /// </summary>
    Down,

    /// <summary>
    ///     Paused hosts.
    /// </summary>
    Paused
}

/// <summary>
///     Filter of the hosts shown in the Ping Monitor (search and status). Only the display is filtered: hidden hosts
///     keep being pinged and notified.
/// </summary>
public static class PingMonitorHostFilter
{
    /// <summary>
    ///     Checks whether a host is shown.
    /// </summary>
    /// <param name="host">Status of the host.</param>
    /// <param name="statusFilter">Status filter. A pending host (status not established yet) is only shown for All.</param>
    /// <param name="search">Search text, null or empty for all hosts.</param>
    /// <param name="values">Searched values of the host (e.g. title, IP address, hostname, group), null values are
    /// skipped.</param>
    /// <returns>True if the host is shown.</returns>
    public static bool Matches(IPingMonitorHostStatus host, PingMonitorStatusFilter statusFilter, string search,
        params string[] values)
    {
        var statusMatches = statusFilter switch
        {
            PingMonitorStatusFilter.Up => host.IsRunning && !host.IsPending && host.IsReachable,
            PingMonitorStatusFilter.Down => host.IsRunning && !host.IsPending && !host.IsReachable,
            PingMonitorStatusFilter.Paused => !host.IsRunning,
            _ => true
        };

        if (!statusMatches)
            return false;

        if (string.IsNullOrWhiteSpace(search))
            return true;

        var text = search.Trim();

        return values.Any(x => x?.Contains(text, StringComparison.OrdinalIgnoreCase) == true);
    }
}
