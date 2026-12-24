using NETworkManager.Utilities;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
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

    /// <summary>
    ///     Queries all servers at the same time. <see cref="LookupComplete" /> is always raised at the end, also if the
    ///     query was canceled.
    /// </summary>
    /// <param name="servers">SNTP servers (IP address or hostname and port).</param>
    /// <param name="dnsResolveHostnamePreferIPv4">Resolve a hostname to an IPv4 address, if it has one.</param>
    /// <param name="cancellationToken">Token to cancel the query.</param>
    public async Task QueryAsync(IEnumerable<ServerConnectionInfo> servers, bool dnsResolveHostnamePreferIPv4,
        CancellationToken cancellationToken)
    {
        try
        {
            await Task.WhenAll(servers.Select(server => Task.Run(
                () => QueryServerAsync(server, dnsResolveHostnamePreferIPv4, cancellationToken), cancellationToken)));
        }
        catch (OperationCanceledException)
        {
            // Canceled by the user
        }
        finally
        {
            OnLookupComplete();
        }
    }

    /// <summary>
    ///     Queries a server and reports the result or the error.
    /// </summary>
    private async Task QueryServerAsync(ServerConnectionInfo server, bool dnsResolveHostnamePreferIPv4,
        CancellationToken cancellationToken)
    {
        // Older versions saved a pasted server with its spaces
        var host = server.Server.Trim();
        string ipEndPoint = null;

        try
        {
            // NTP requires an IP address to connect to
            if (!IPAddressHelper.IsIPAddress(host) || !IPAddress.TryParse(host, out var ipAddress))
            {
                var dnsResult = await DNSClientHelper.ResolveAorAaaaAsync(host, dnsResolveHostnamePreferIPv4)
                    .WaitAsync(cancellationToken);

                if (dnsResult.HasError)
                {
                    OnLookupError(new SNTPLookupErrorArgs(host, null, SNTPLookupError.DNS,
                        DNSClientHelper.FormatDNSClientResultError(host, dnsResult)));
                    return;
                }

                ipAddress = dnsResult.Value;
            }

            var endPoint = new IPEndPoint(ipAddress, server.Port);
            ipEndPoint = endPoint.ToString();

            var (answer, localStartTime, localEndTime) = await RequestAsync(endPoint, cancellationToken);

            if (TryParseAnswer(answer, localStartTime, localEndTime, out var dateTime))
                OnResultReceived(new SNTPLookupResultArgs(new SNTPLookupInfo(host, ipAddress, server.Port, dateTime)));
            else
                OnLookupError(new SNTPLookupErrorArgs(host, ipEndPoint, SNTPLookupError.InvalidAnswer));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Canceled by the user
        }
        catch (OperationCanceledException)
        {
            OnLookupError(new SNTPLookupErrorArgs(host, ipEndPoint, SNTPLookupError.Timeout));
        }
        catch (SocketException ex) when (ex.SocketErrorCode is SocketError.ConnectionReset
                                             or SocketError.ConnectionRefused)
        {
            OnLookupError(new SNTPLookupErrorArgs(host, ipEndPoint, SNTPLookupError.PortUnreachable));
        }
        catch (Exception ex)
        {
            OnLookupError(new SNTPLookupErrorArgs(host, ipEndPoint, SNTPLookupError.Other, ex.Message));
        }
    }

    /// <summary>
    ///     Sends the request to the server and waits for the answer, an <see cref="OperationCanceledException" /> is
    ///     thrown after the timeout.
    /// </summary>
    private async Task<(byte[] Answer, DateTime LocalStartTime, DateTime LocalEndTime)> RequestAsync(IPEndPoint server,
        CancellationToken cancellationToken)
    {
        var request = new byte[48]; // RFC 2030
        request[0] = 0x1B; // LI = 0 (no warning), VN = 3, Mode = 3 (Client Mode)

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_settings.Timeout);

        // Connected: only answers of the server are received
        using var udpClient = new UdpClient(server.AddressFamily);
        udpClient.Connect(server);

        // UtcNow: a local time is ambiguous in the hour repeated at the end of the daylight saving time
        var localStartTime = DateTime.UtcNow;

        await udpClient.SendAsync(request, timeoutCts.Token);
        var result = await udpClient.ReceiveAsync(timeoutCts.Token);

        return (result.Buffer, localStartTime, DateTime.UtcNow);
    }

    #endregion
}