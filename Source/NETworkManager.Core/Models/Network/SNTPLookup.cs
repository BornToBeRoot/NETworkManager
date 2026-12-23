using NETworkManager.Localization.Resources;
using NETworkManager.Utilities;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace NETworkManager.Models.Network;

public sealed class SNTPLookup
{
    #region Variables

    private readonly SNTPLookupSettings _settings;

    #endregion

    #region Constructor

    public SNTPLookup(SNTPLookupSettings settings)
    {
        _settings = settings;
    }

    #endregion

    #region Events

    public event EventHandler<SNTPLookupResultArgs> ResultReceived;

    private void OnResultReceived(SNTPLookupResultArgs e)
    {
        ResultReceived?.Invoke(this, e);
    }

    public event EventHandler<SNTPLookupErrorArgs> LookupError;

    private void OnLookupError(SNTPLookupErrorArgs e)
    {
        LookupError?.Invoke(this, e);
    }

    public event EventHandler LookupComplete;

    private void OnLookupComplete()
    {
        LookupComplete?.Invoke(this, EventArgs.Empty);
    }

    #endregion

    #region Methods

    private static SNTPDateTime GetNetworkTimeRfc2030(IPEndPoint server, int timeout = 4000)
    {
        var ntpData = new byte[48]; // RFC 2030
        ntpData[0] = 0x1B; // LI = 0 (no warning), VN = 3 (IPv4 only), Mode = 3 (Client Mode)

        // Disposed also if the request fails (e.g. timeout)
        using var udpClient = new UdpClient(server.AddressFamily);
        udpClient.Client.SendTimeout = timeout;
        udpClient.Client.ReceiveTimeout = timeout;
        udpClient.Connect(server);

        // UtcNow: a local time is ambiguous in the hour repeated at the end of the daylight saving time
        var localStartTime = DateTime.UtcNow;

        udpClient.Send(ntpData, ntpData.Length);
        ntpData = udpClient.Receive(ref server);

        var localEndTime = DateTime.UtcNow;

        return TryParseAnswer(ntpData, localStartTime, localEndTime, out var dateTime)
            ? dateTime
            : throw new InvalidOperationException(Strings.InvalidAnswerFromSNTPServer);
    }

    /// <summary>
    ///     Parses the answer of an SNTP server and calculates the offset and round trip delay with the four timestamps of
    ///     NTP (RFC 4330), so the time the server needs to process the request is not part of the result.
    /// </summary>
    /// <param name="answer">Answer of the server.</param>
    /// <param name="localStartTime">Local time (UTC) when the request was sent.</param>
    /// <param name="localEndTime">Local time (UTC) when the answer was received.</param>
    /// <param name="dateTime">Date and time of the server, null if the answer is invalid.</param>
    /// <returns>
    ///     False if the answer has no usable time: it is too short, not from a server, or the clock of the server is not
    ///     synchronized (also a "Kiss-o'-Death", e.g. too many requests).
    /// </returns>
    public static bool TryParseAnswer(byte[] answer, DateTime localStartTime, DateTime localEndTime,
        out SNTPDateTime dateTime)
    {
        dateTime = null;

        if (answer is not { Length: >= 48 })
            return false;

        var leapIndicator = answer[0] >> 6;
        var mode = answer[0] & 0x07;
        var stratum = answer[1];

        // Leap indicator 3: clock not synchronized, mode 4: server, stratum 0: Kiss-o'-Death, 16: not synchronized
        if (leapIndicator == 3 || mode != 4 || stratum is 0 or > 15)
            return false;

        if (ReadTimestamp(answer, 40) is not { } transmitTime)
            return false;

        var receiveTime = ReadTimestamp(answer, 32) ?? transmitTime;

        // Offset: correction for the local clock (positive if the local clock is behind)
        var offsetTicks = ((receiveTime - localStartTime).Ticks + (transmitTime - localEndTime).Ticks) / 2.0;
        var roundTripDelayTicks = (localEndTime - localStartTime).Ticks - (transmitTime - receiveTime).Ticks;

        dateTime = new SNTPDateTime
        {
            LocalStartTime = localStartTime,
            LocalEndTime = localEndTime,
            NetworkTime = transmitTime,
            RoundTripDelay = Math.Round((double)Math.Max(roundTripDelayTicks, 0) / TimeSpan.TicksPerMillisecond, 2),
            // + 0.0: no "-0" if a tiny negative offset is rounded to 0
            Offset = Math.Round(offsetTicks / TimeSpan.TicksPerSecond, 3) + 0.0
        };

        return true;
    }

    /// <summary>
    ///     Reads an NTP timestamp (seconds and fraction, 32 bit each), null if it is not set.
    /// </summary>
    private static DateTime? ReadTimestamp(byte[] data, int offset)
    {
        var seconds = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset));
        var fraction = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset + 4));

        if (seconds == 0 && fraction == 0)
            return null;

        // The seconds since 1900 overflow on 2036-02-07: without the highest bit, they are counted from there (RFC 4330)
        var totalSeconds = (seconds & 0x80000000) != 0 ? seconds : seconds + 0x100000000L;

        return new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddTicks(
            totalSeconds * TimeSpan.TicksPerSecond + (long)(fraction * (ulong)TimeSpan.TicksPerSecond >> 32));
    }

    public void QueryAsync(IEnumerable<ServerConnectionInfo> servers, bool dnsResolveHostnamePreferIPv4)
    {
        Task.Run(() =>
        {
            Parallel.ForEach(servers, server =>
            {
                // NTP requires an IP address to connect to
                IPAddress serverIP = null;

                if (RegexHelper.IPv4AddressRegex().IsMatch(server.Server) ||
                    Regex.IsMatch(server.Server, RegexHelper.IPv6AddressRegex))
                {
                    serverIP = IPAddress.Parse(server.Server);
                }
                else
                {
                    using var dnsResolverTask =
                        DNSClientHelper.ResolveAorAaaaAsync(server.Server, dnsResolveHostnamePreferIPv4);

                    // Wait for task inside a Parallel.Foreach
                    dnsResolverTask.Wait();

                    if (dnsResolverTask.Result.HasError)
                    {
                        OnLookupError(new SNTPLookupErrorArgs(
                            DNSClientHelper.FormatDNSClientResultError(server.Server, dnsResolverTask.Result), true));
                        return;
                    }

                    serverIP = dnsResolverTask.Result.Value;
                }

                try
                {
                    var dateTime = GetNetworkTimeRfc2030(new IPEndPoint(serverIP, server.Port), _settings.Timeout);

                    OnResultReceived(new SNTPLookupResultArgs(
                        new SNTPLookupInfo(server.Server, $"{serverIP}:{server.Port}", dateTime)));
                }
                catch (Exception ex)
                {
                    OnLookupError(new SNTPLookupErrorArgs(server.Server, $"{serverIP}:{server.Port}", ex.Message));
                }
            });

            OnLookupComplete();
        });
    }

    #endregion
}