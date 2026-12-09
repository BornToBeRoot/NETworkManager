using System;
using System.Net.NetworkInformation;

namespace NETworkManager.Models.Network;

/// <summary>
///     Event arguments of the <see cref="Traceroute.TraceComplete" /> event. The event is raised exactly once per trace,
///     also when the trace was canceled, failed, reached the maximum number of hops or the destination is unreachable.
/// </summary>
/// <param name="isCanceled">True if the trace was canceled by the user.</param>
/// <param name="maximumHopsReached">Maximum number of hops, if it was reached without reaching the destination.</param>
/// <param name="exception">The exception that stopped the trace, or <see langword="null" />.</param>
/// <param name="unreachableStatus">Status of a reply that the destination is unreachable, if the trace ended with it.</param>
/// <param name="lastHop">Last hop of the route if it ended (destination, unreachable, error).</param>
public class TracerouteCompleteArgs(
    bool isCanceled = false,
    int maximumHopsReached = 0,
    Exception exception = null,
    IPStatus? unreachableStatus = null,
    int? lastHop = null) : EventArgs
{
    /// <summary>
    ///     Gets a value indicating whether the trace was canceled by the user.
    /// </summary>
    public bool IsCanceled { get; } = isCanceled;

    /// <summary>
    ///     Gets the maximum number of hops if it was reached without reaching the destination, otherwise 0.
    /// </summary>
    public int MaximumHopsReached { get; } = maximumHopsReached;

    /// <summary>
    ///     Gets the exception that stopped the trace, or <see langword="null" />.
    /// </summary>
    public Exception Exception { get; } = exception;

    /// <summary>
    ///     Gets the status of the reply that the destination is unreachable (e.g. "destination host unreachable") if the
    ///     trace ended with it, otherwise <see langword="null" />.
    /// </summary>
    public IPStatus? UnreachableStatus { get; } = unreachableStatus;

    /// <summary>
    ///     Gets the last hop of the route if it ended with the destination, an "unreachable" reply or an error (0 if the
    ///     first hop failed), otherwise <see langword="null" />. A hop after it that was shown before the end was known (a router answered, e.g. after a change of the path)
    ///     is not part of the route.
    /// </summary>
    public int? LastHop { get; } = lastHop;
}
