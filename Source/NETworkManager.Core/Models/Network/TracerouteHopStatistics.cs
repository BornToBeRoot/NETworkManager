using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Statistics of the pings of one hop in the continuous mode of the traceroute (<see cref="TracerouteMonitor" />):
///     sent, received, packet loss and the round-trip times since the start, without keeping the pings. Updated on the
///     UI thread (the view binds to it).
/// </summary>
public sealed class TracerouteHopStatistics : PropertyChangedBase
{
    private readonly LatencyAccumulator _latency;

    /// <summary>
    ///     Creates statistics without pings.
    /// </summary>
    public TracerouteHopStatistics() : this(new LatencyAccumulator())
    {
    }

    private TracerouteHopStatistics(LatencyAccumulator latency)
    {
        _latency = latency;
    }

    /// <summary>
    ///     Pings sent.
    /// </summary>
    public int Sent { get; private set; }

    /// <summary>
    ///     Pings answered by the hop (TTL expired from a router or an echo reply of the destination).
    /// </summary>
    public int Received { get; private set; }

    /// <summary>
    ///     Pings without a reply with a time (timed out, failed or an error reply like "unreachable").
    /// </summary>
    public int Lost => Sent - Received;

    /// <summary>
    ///     Lost pings in percent, rounded to 2 decimals like the Ping Monitor (0 without pings).
    /// </summary>
    public double PacketLoss => Sent == 0 ? 0 : Math.Round((double)Lost / Sent * 100, 2);

    /// <summary>
    ///     Status of the last ping, <see langword="null" /> without pings.
    /// </summary>
    public IPStatus? LastStatus { get; private set; }

    /// <summary>
    ///     Round-trip time of the last ping in milliseconds, <see langword="null" /> if it was lost.
    /// </summary>
    public long? Last { get; private set; }

    /// <summary>
    ///     Lowest round-trip time in milliseconds, <see langword="null" /> without a reply.
    /// </summary>
    public long? Minimum => _latency.Minimum;

    /// <summary>
    ///     Average round-trip time in milliseconds, <see langword="null" /> without a reply.
    /// </summary>
    public double? Average => _latency.Average;

    /// <summary>
    ///     Highest round-trip time in milliseconds, <see langword="null" /> without a reply.
    /// </summary>
    public long? Maximum => _latency.Maximum;

    /// <summary>
    ///     Jitter in milliseconds (average difference of consecutive replies), <see langword="null" /> with less than two
    ///     replies.
    /// </summary>
    public double? Jitter => _latency.Jitter;

    /// <summary>
    ///     Last round-trip time as text (e.g. <c>&lt;1 ms</c>, <c>9 ms</c>, <c>-/-</c>).
    /// </summary>
    public string LastText => LatencyStatistics.FormatTime(Last);

    /// <summary>
    ///     Lowest round-trip time as text.
    /// </summary>
    public string MinimumText => LatencyStatistics.FormatTime(Minimum);

    /// <summary>
    ///     Average round-trip time as text.
    /// </summary>
    public string AverageText => LatencyStatistics.FormatTime(Average);

    /// <summary>
    ///     Highest round-trip time as text.
    /// </summary>
    public string MaximumText => LatencyStatistics.FormatTime(Maximum);

    /// <summary>
    ///     Jitter as text.
    /// </summary>
    public string JitterText => LatencyStatistics.FormatTime(Jitter);

    /// <summary>
    ///     Addresses that answered for this hop, in the order they were seen. More than one: the path changed or the
    ///     traffic is load balanced (ECMP). A new list for every new address: a bound list (details of the hop) is
    ///     updated by <see cref="NotifyChanged" /> (the same list would not be read again).
    /// </summary>
    public IReadOnlyList<IPAddress> Addresses { get; private set; } = [];

    /// <summary>
    ///     Adds the result of a ping. Call <see cref="NotifyChanged" /> once after adding the pings of an update.
    /// </summary>
    /// <param name="probe">Result of the ping.</param>
    /// <returns><see langword="true" /> if the ping was answered by an address not seen before for this hop.</returns>
    public bool Add(TracerouteProbe probe)
    {
        Sent++;
        LastStatus = probe.Status;

        if (Ping.HasReply(probe.Status))
        {
            Received++;
            Last = probe.Time;
            _latency.Add(probe.Time);
        }
        else
        {
            Last = null;
        }

        var address = TracerouteMonitorHelper.GetAddress(probe);

        if (address == null || Addresses.Contains(address))
            return false;

        Addresses = [.. Addresses, address];

        return true;
    }

    /// <summary>
    ///     Copy of the current values (e.g. exported in the background while the pings go on). Without the bindings.
    /// </summary>
    /// <returns>Copy that doesn't change with this instance.</returns>
    public TracerouteHopStatistics Clone()
    {
        return new TracerouteHopStatistics(_latency.Clone())
        {
            Sent = Sent,
            Received = Received,
            LastStatus = LastStatus,
            Last = Last,
            Addresses = Addresses
        };
    }

    /// <summary>
    ///     Updates the bindings of all values (once per UI update, not per ping).
    /// </summary>
    public void NotifyChanged()
    {
        OnPropertyChanged(string.Empty);
    }
}
