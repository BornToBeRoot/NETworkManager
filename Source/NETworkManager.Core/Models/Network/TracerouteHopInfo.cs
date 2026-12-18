using System.Net;
using System.Net.NetworkInformation;
using NETworkManager.Models.IPApi;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Class containing information about a hop in a <see cref="Traceroute" />. In the continuous mode
///     (<see cref="TracerouteMonitor" />) the address, hostname and IP geolocation of a hop that didn't answer the discovery
///     are set when it answers (the view is notified), and <see cref="Statistics" /> holds the pings.
/// </summary>
public class TracerouteHopInfo : PropertyChangedBase
{
    /// <summary>
    ///     Creates a new instance of <see cref="TracerouteHopInfo" /> with the specified parameters.
    /// </summary>
    /// <param name="hop">Hop (router).</param>
    /// <param name="status1">Status of the first ping.</param>
    /// <param name="time1">Time (ms) of the first ping.</param>
    /// <param name="status2">Status of the second ping.</param>
    /// <param name="time2">Time (ms) of the second ping.</param>
    /// <param name="status3">Status of the third ping.</param>
    /// <param name="time3">Time (ms) of the third ping.</param>
    /// <param name="ipAddress">IP address of the hop (router).</param>
    /// <param name="hostname">Hostname of the hop (router).</param>
    /// <param name="ipGeolocationResult">IP geolocation result (and info) of the hop (router).</param>
    public TracerouteHopInfo(int hop, IPStatus status1, long time1, IPStatus status2, long time2, IPStatus status3,
        long time3, IPAddress ipAddress, string hostname, IPGeolocationResult ipGeolocationResult)
    {
        Hop = hop;
        Status1 = status1;
        Time1 = time1;
        Status2 = status2;
        Time2 = time2;
        Status3 = status3;
        Time3 = time3;
        IPAddress = ipAddress;
        Hostname = hostname;
        IPGeolocationResult = ipGeolocationResult;
    }

    /// <summary>
    ///     Hop (router).
    /// </summary>
    public int Hop { get; set; }

    /// <summary>
    ///     Status of the first ping.
    /// </summary>
    public IPStatus Status1 { get; set; }

    /// <summary>
    ///     Time (ms) of the first ping.
    /// </summary>
    public long Time1 { get; set; }

    /// <summary>
    ///     Status of the second ping.
    /// </summary>
    public IPStatus Status2 { get; set; }

    /// <summary>
    ///     Time (ms) of the second ping.
    /// </summary>
    public long Time2 { get; set; }

    /// <summary>
    ///     Status of the third ping.
    /// </summary>
    public IPStatus Status3 { get; set; }

    /// <summary>
    ///     Time (ms) of the third ping.
    /// </summary>
    public long Time3 { get; set; }

    /// <summary>
    ///     IP address of the hop (router).
    /// </summary>
    public IPAddress IPAddress
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Hostname of the hop (router).
    /// </summary>
    public string Hostname
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     IP geolocation result (and info) of the hop (router).
    /// </summary>
    public IPGeolocationResult IPGeolocationResult
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Statistics of the pings in the continuous mode, <see langword="null" /> for a trace.
    /// </summary>
    public TracerouteHopStatistics Statistics { get; init; }

    /// <summary>
    ///     Copy of the current values (e.g. exported in the background while the continuous mode goes on), with a copy
    ///     of the statistics. Without the bindings.
    /// </summary>
    /// <returns>Copy that doesn't change with this instance.</returns>
    public TracerouteHopInfo Clone()
    {
        return new TracerouteHopInfo(Hop, Status1, Time1, Status2, Time2, Status3, Time3, IPAddress, Hostname,
            IPGeolocationResult) { Statistics = Statistics?.Clone() };
    }
}