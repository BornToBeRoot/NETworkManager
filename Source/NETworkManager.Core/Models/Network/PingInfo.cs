using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace NETworkManager.Models.Network;

/// <summary>
///     Class containing the information of a ping.
/// </summary>
public class PingInfo
{
    /// <summary>
    ///     Creates a new instance of <see cref="PingInfo" />.
    /// </summary>
    public PingInfo()
    {
    }

    /// <summary>
    ///     Creates a new instance of <see cref="PingInfo" /> with the specified parameters.
    /// </summary>
    /// <param name="timestamp">Timestamp when the ping was sent.</param>
    /// <param name="ipAddress">IP address of the host.</param>
    /// <param name="status">IP status of the ping.</param>
    public PingInfo(DateTime timestamp, IPAddress ipAddress, IPStatus status)
    {
        Timestamp = timestamp;
        IPAddress = ipAddress;
        Status = status;
    }

    /// <summary>
    ///     Creates a new instance of <see cref="PingInfo" /> with the specified parameters.
    /// </summary>
    /// <param name="timestamp">Timestamp when the ping was sent.</param>
    /// <param name="ipAddress">IP address of the host.</param>
    /// <param name="hostname">Hostname of the host.</param>
    /// <param name="status">IP status of the ping.</param>
    public PingInfo(DateTime timestamp, IPAddress ipAddress, string hostname, IPStatus status)
    {
        Timestamp = timestamp;
        IPAddress = ipAddress;
        Hostname = hostname;
        Status = status;
    }

    /// <summary>
    ///     Creates a new instance of <see cref="PingInfo" /> with the specified parameters.
    /// </summary>
    /// <param name="timestamp">Timestamp when the ping was sent.</param>
    /// <param name="ipAddress">IP address of the host.</param>
    /// <param name="bytes">Bytes used to send the icmp packet.</param>
    /// <param name="time">Time in milliseconds how long it took to receive a response.</param>
    /// <param name="status">IP status of the ping.</param>
    public PingInfo(DateTime timestamp, IPAddress ipAddress, int bytes, long time, IPStatus status)
    {
        Timestamp = timestamp;
        IPAddress = ipAddress;
        Bytes = bytes;
        Time = time;
        Status = status;
    }

    /// <summary>
    ///     Creates a new instance of <see cref="PingInfo" /> with the specified parameters.
    /// </summary>
    /// <param name="timestamp">Timestamp when the ping was sent.</param>
    /// <param name="ipAddress">IP address of the host.</param>
    /// <param name="hostname">Hostname of the host.</param>
    /// <param name="bytes">Bytes used to send the icmp packet.</param>
    /// <param name="time">Time in milliseconds how long it took to receive a response.</param>
    /// <param name="status">IP status of the ping.</param>
    public PingInfo(DateTime timestamp, IPAddress ipAddress, string hostname, int bytes, long time, IPStatus status)
    {
        Timestamp = timestamp;
        IPAddress = ipAddress;
        Hostname = hostname;
        Bytes = bytes;
        Time = time;
        Status = status;
    }

    /// <summary>
    ///     Creates a new instance of <see cref="PingInfo" /> with the specified parameters.
    /// </summary>
    /// <param name="timestamp">Timestamp when the ping was sent.</param>
    /// <param name="ipAddress">IP address of the host.</param>
    /// <param name="bytes">Bytes used to send the icmp packet.</param>
    /// <param name="time">Time in milliseconds how long it took to receive a response.</param>
    /// <param name="ttl">Time to live of the icmp packet.</param>
    /// <param name="status">IP status of the ping.</param>
    public PingInfo(DateTime timestamp, IPAddress ipAddress, int bytes, long time, int ttl, IPStatus status)
    {
        Timestamp = timestamp;
        IPAddress = ipAddress;
        Bytes = bytes;
        Time = time;
        TTL = ttl;
        Status = status;
    }

    /// <summary>
    ///     Creates a new instance of <see cref="PingInfo" /> with the specified parameters.
    /// </summary>
    /// <param name="timestamp">Timestamp when the ping was sent.</param>
    /// <param name="ipAddress">IP address of the host.</param>
    /// <param name="hostname">Hostname of the host.</param>
    /// <param name="bytes">Bytes used to send the icmp packet.</param>
    /// <param name="time">Time in milliseconds how long it took to receive a response.</param>
    /// <param name="ttl">Time to live of the icmp packet.</param>
    /// <param name="status">IP status of the ping.</param>
    public PingInfo(DateTime timestamp, IPAddress ipAddress, string hostname, int bytes, long time, int ttl,
        IPStatus status)
    {
        Timestamp = timestamp;
        IPAddress = ipAddress;
        Hostname = hostname;
        Bytes = bytes;
        Time = time;
        TTL = ttl;
        Status = status;
    }

    /// <summary>
    ///     Creates a <see cref="PingInfo" /> from a successful ping reply. The TTL is only available for IPv4.
    /// </summary>
    /// <param name="timestamp">Timestamp when the ping was sent.</param>
    /// <param name="pingReply">Successful reply of the ping.</param>
    /// <param name="hostname">Hostname of the host.</param>
    /// <returns>Information of the ping.</returns>
    internal static PingInfo FromSuccessfulReply(DateTime timestamp, PingReply pingReply, string hostname = null)
    {
        return pingReply.Address.AddressFamily == AddressFamily.InterNetwork
            ? new PingInfo(timestamp, pingReply.Address, hostname, pingReply.Buffer.Length, pingReply.RoundtripTime,
                pingReply.Options!.Ttl, pingReply.Status)
            : new PingInfo(timestamp, pingReply.Address, hostname, pingReply.Buffer.Length, pingReply.RoundtripTime,
                pingReply.Status);
    }

    /// <summary>
    ///     Timestamp when the ping was sent.
    /// </summary>
    public DateTime Timestamp { get; set; }

    /// <summary>
    ///     IP address of the host.
    /// </summary>
    public IPAddress IPAddress { get; set; }

    /// <summary>
    ///     Hostname of the host.
    /// </summary>
    public string Hostname { get; set; }

    /// <summary>
    ///     Bytes used to send the icmp packet.
    /// </summary>
    public int Bytes { get; set; }

    /// <summary>
    ///     Time in milliseconds how long it took to receive a response.
    /// </summary>
    public long Time { get; set; }

    /// <summary>
    ///     Time to live of the icmp packet.
    /// </summary>
    public int TTL { get; set; }

    /// <summary>
    ///     IP status of the ping.
    /// </summary>
    public IPStatus Status { get; set; }

    /// <summary>
    ///     Method of the check (Ping Monitor), null for results of other features.
    /// </summary>
    public HostMonitorMethod? Method { get; set; }

    /// <summary>
    ///     Port of a TCP check (Ping Monitor), null for other methods.
    /// </summary>
    public int? Port { get; set; }

    /// <summary>
    ///     URL of an HTTP check (Ping Monitor), null for other methods.
    /// </summary>
    public string Url { get; set; }

    /// <summary>
    ///     Status code of the response of an HTTP check, null without a response.
    /// </summary>
    public int? HttpStatusCode { get; set; }

    /// <summary>
    ///     Reason phrase of the response of an HTTP check (e.g. "Service Unavailable"), null without a response.
    /// </summary>
    public string HttpReasonPhrase { get; set; }

    /// <summary>
    ///     True if the content check of an HTTP check failed (the status code was in the success list).
    /// </summary>
    public bool ContentCheckFailed { get; set; }

    /// <summary>
    ///     IP address as an integer.
    /// </summary>
    public int IPAddressInt32 => IPAddress is { AddressFamily: AddressFamily.InterNetwork }
        ? IPv4Address.ToInt32(IPAddress)
        : 0;
}