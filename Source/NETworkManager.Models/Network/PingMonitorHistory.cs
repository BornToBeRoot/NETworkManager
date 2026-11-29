using System;
using System.Collections.Generic;

namespace NETworkManager.Models.Network;

/// <summary>
///     History of the pings of a host in the Ping Monitor (export, chart after "Live"), limited by age.
/// </summary>
public static class PingMonitorHistory
{
    /// <summary>
    ///     Removes the pings older than <paramref name="maxAge" />. To avoid copying the list on every ping, the pings are
    ///     only removed once the oldest one is 1 % of <paramref name="maxAge" /> too old (e.g. about every 15 minutes for
    ///     24 hours), then all outdated pings at once.
    /// </summary>
    /// <param name="history">Pings, the oldest first.</param>
    /// <param name="now">Current time.</param>
    /// <param name="maxAge">Maximum age of a ping.</param>
    /// <returns>Number of removed pings.</returns>
    public static int Trim(List<PingInfo> history, DateTime now, TimeSpan maxAge)
    {
        if (history.Count == 0)
            return 0;

        var cutoff = now - maxAge;

        if (history[0].Timestamp >= cutoff - maxAge / 100)
            return 0;

        var count = 0;

        while (count < history.Count && history[count].Timestamp < cutoff)
            count++;

        history.RemoveRange(0, count);

        return count;
    }
}
