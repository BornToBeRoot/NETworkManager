using System;

namespace NETworkManager.Models.Network;

/// <summary>
///     Event arguments of <see cref="TracerouteMonitor.SampleReceived" />: one ping of a hop.
/// </summary>
/// <param name="hop">Hop (TTL), starting at 1.</param>
/// <param name="probe">Result of the ping.</param>
/// <param name="timestamp">Time of the ping.</param>
/// <param name="error">Exception if the ping failed (counted as lost), otherwise <see langword="null" />.</param>
public class TracerouteSampleReceivedArgs(int hop, TracerouteProbe probe, DateTime timestamp, Exception error = null)
    : EventArgs
{
    /// <summary>
    ///     Gets the hop (TTL), starting at 1.
    /// </summary>
    public int Hop { get; } = hop;

    /// <summary>
    ///     Gets the result of the ping.
    /// </summary>
    public TracerouteProbe Probe { get; } = probe;

    /// <summary>
    ///     Gets the time of the ping.
    /// </summary>
    public DateTime Timestamp { get; } = timestamp;

    /// <summary>
    ///     Gets the exception if the ping failed (e.g. no network), otherwise <see langword="null" />.
    /// </summary>
    public Exception Error { get; } = error;
}
