using System;

namespace NETworkManager.Models.Network;

/// <summary>
///     Event arguments of <see cref="TracerouteMonitor.RouteShortened" />: a hop before the last one replied from the
///     destination, the hops after it are no longer monitored.
/// </summary>
/// <param name="hopCount">Number of hops still monitored (the last one is the destination).</param>
public class TracerouteRouteShortenedArgs(int hopCount) : EventArgs
{
    /// <summary>
    ///     Gets the number of hops still monitored.
    /// </summary>
    public int HopCount { get; } = hopCount;
}
