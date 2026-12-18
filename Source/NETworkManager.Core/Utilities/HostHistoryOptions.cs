using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace NETworkManager.Utilities;

/// <summary>
///     Entry of the options of a host in the history of a tool (e.g. the protocol and port of the Ping Monitor or the
///     ports of the Port Scanner), see <see cref="HostHistoryOptions" />.
/// </summary>
public interface IHostHistoryEntry
{
    /// <summary>
    ///     Host as in the host history (e.g. "server-01" or "10.0.0.0/24").
    /// </summary>
    string Host { get; }
}

/// <summary>
///     Options of the hosts in a host history: the values a host was last used with, so a host selected from the history
///     gets them again (the histories of a tool are independent lists of strings). Kept in sync with the host history:
///     the same order (newest first) and only hosts that are still in the history.
/// </summary>
public static class HostHistoryOptions
{
    /// <summary>
    ///     Saves the options of a host as the newest entry (after the host was added to the history with
    ///     <see cref="ListHelper.Modify{T}" />) and removes the entries of hosts that are no longer in the history (e.g.
    ///     the oldest ones, or all if no history is kept).
    /// </summary>
    /// <param name="entries">Options of the hosts (e.g. of the settings).</param>
    /// <param name="hostHistory">Host history of the tool.</param>
    /// <param name="entry">Options of the host that was used.</param>
    /// <typeparam name="T">Type of the options.</typeparam>
    public static void Set<T>(ObservableCollection<T> entries, IEnumerable<string> hostHistory, T entry)
        where T : IHostHistoryEntry
    {
        for (var i = entries.Count - 1; i >= 0; i--)
            if (entries[i].Host == entry.Host)
                entries.RemoveAt(i);

        entries.Insert(0, entry);

        Prune(entries, hostHistory);
    }

    /// <summary>
    ///     Removes the entries of hosts that are no longer in the history (e.g. removed from the history list, the
    ///     number of stored entries was reduced or no history is kept). Called when options are saved and before the
    ///     settings are saved, so the list follows every change of the history.
    /// </summary>
    /// <param name="entries">Options of the hosts.</param>
    /// <param name="hostHistory">Host history of the tool.</param>
    /// <typeparam name="T">Type of the options.</typeparam>
    public static void Prune<T>(ObservableCollection<T> entries, IEnumerable<string> hostHistory)
        where T : IHostHistoryEntry
    {
        // Same hosts as the history (compared like ListHelper.Modify: exact)
        var hosts = hostHistory.ToHashSet(StringComparer.Ordinal);

        for (var i = entries.Count - 1; i >= 0; i--)
            if (entries[i].Host == null || !hosts.Contains(entries[i].Host))
                entries.RemoveAt(i);
    }

    /// <summary>
    ///     Finds the options of a host of the history.
    /// </summary>
    /// <param name="entries">Options of the hosts.</param>
    /// <param name="host">Host as in the history.</param>
    /// <typeparam name="T">Type of the options.</typeparam>
    /// <returns>Options of the host, null if there are none (e.g. used before the options were saved).</returns>
    public static T Find<T>(IEnumerable<T> entries, string host) where T : class, IHostHistoryEntry
    {
        return string.IsNullOrEmpty(host) ? null : entries?.FirstOrDefault(x => x.Host == host);
    }
}
