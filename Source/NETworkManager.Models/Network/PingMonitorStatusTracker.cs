namespace NETworkManager.Models.Network;

/// <summary>
///     Change of the status of a host in the Ping Monitor, see <see cref="PingMonitorStatusTracker" />.
/// </summary>
public enum PingMonitorStatusChange
{
    /// <summary>
    ///     The status didn't change.
    /// </summary>
    None,

    /// <summary>
    ///     The first status after the start was established (no notification).
    /// </summary>
    Initial,

    /// <summary>
    ///     The host is up again (notification).
    /// </summary>
    Up,

    /// <summary>
    ///     The host is down (notification).
    /// </summary>
    Down
}

/// <summary>
///     Status of a host in the Ping Monitor: the status only changes after a number of consecutive successful / failed
///     pings (thresholds), to avoid noise from flapping hosts. The first status after the start is established the
///     same way, without a notification; until then the host is pending (neither up nor down).
/// </summary>
public sealed class PingMonitorStatusTracker
{
    private int _consecutiveSuccesses;
    private int _consecutiveFailures;

    /// <summary>
    ///     No status yet (after the start, until a threshold is reached).
    /// </summary>
    public bool IsPending { get; private set; } = true;

    /// <summary>
    ///     The host is up (only meaningful if not <see cref="IsPending" />).
    /// </summary>
    public bool IsReachable { get; private set; }

    /// <summary>
    ///     Adds the result of a ping.
    /// </summary>
    /// <param name="success">The host replied.</param>
    /// <param name="successThreshold">Consecutive successful pings until the host is up.</param>
    /// <param name="failureThreshold">Consecutive failed pings until the host is down.</param>
    /// <returns>Change of the status.</returns>
    public PingMonitorStatusChange Add(bool success, int successThreshold, int failureThreshold)
    {
        if (success)
        {
            _consecutiveSuccesses++;
            _consecutiveFailures = 0;

            if (_consecutiveSuccesses < successThreshold || (!IsPending && IsReachable))
                return PingMonitorStatusChange.None;
        }
        else
        {
            _consecutiveFailures++;
            _consecutiveSuccesses = 0;

            if (_consecutiveFailures < failureThreshold || (!IsPending && !IsReachable))
                return PingMonitorStatusChange.None;
        }

        var wasPending = IsPending;

        IsPending = false;
        IsReachable = success;

        if (wasPending)
            return PingMonitorStatusChange.Initial;

        return success ? PingMonitorStatusChange.Up : PingMonitorStatusChange.Down;
    }

    /// <summary>
    ///     Resets the status (the host is started again): pending until a threshold is reached.
    /// </summary>
    public void Reset()
    {
        _consecutiveSuccesses = 0;
        _consecutiveFailures = 0;
        IsPending = true;
        IsReachable = false;
    }
}
