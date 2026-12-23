using System;
using System.Buffers.Binary;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class SNTPLookupTests
{
    private static readonly DateTime Start = new(2026, 11, 8, 10, 15, 30, DateTimeKind.Utc);

    /// <summary>
    ///     Creates an answer of a server (leap indicator 0, version 3, mode 4, stratum 2).
    /// </summary>
    private static byte[] CreateAnswer(DateTime? receiveTime, DateTime? transmitTime, byte flags = 0x1C,
        byte stratum = 2)
    {
        var answer = new byte[48];
        answer[0] = flags;
        answer[1] = stratum;

        WriteTimestamp(answer, 32, receiveTime);
        WriteTimestamp(answer, 40, transmitTime);

        return answer;
    }

    private static void WriteTimestamp(byte[] data, int offset, DateTime? time)
    {
        if (time == null)
            return;

        var ticks = (time.Value - new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc)).Ticks;

        // The seconds overflow in 2036
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(offset), unchecked((uint)(ticks / TimeSpan.TicksPerSecond)));
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(offset + 4),
            (uint)Math.Ceiling(ticks % TimeSpan.TicksPerSecond * 4294967296.0 / TimeSpan.TicksPerSecond));
    }

    [Fact]
    public void TryParseAnswer_ReturnsTheTimeOfTheServer()
    {
        var time = Start.AddMilliseconds(510);

        Assert.True(SNTPLookup.TryParseAnswer(CreateAnswer(time, time), Start, Start.AddMilliseconds(20),
            out var dateTime));

        Assert.Equal(time, dateTime.NetworkTime);
        Assert.Equal(DateTimeKind.Utc, dateTime.NetworkTime.Kind);
        Assert.Equal(Start, dateTime.LocalStartTime);
        Assert.Equal(Start.AddMilliseconds(20), dateTime.LocalEndTime);
        Assert.Equal(0.5, dateTime.Offset);
        Assert.Equal(20, dateTime.RoundTripDelay);
    }

    [Fact]
    public void TryParseAnswer_LocalClockAhead_NegativeOffset()
    {
        var time = Start.AddSeconds(-2);

        Assert.True(SNTPLookup.TryParseAnswer(CreateAnswer(time, time), Start, Start, out var dateTime));
        Assert.Equal(-2, dateTime.Offset);
    }

    [Fact]
    public void TryParseAnswer_IgnoresTheProcessingTimeOfTheServer()
    {
        // 10 ms to the server, 200 ms processing, 10 ms back: the clocks are equal
        var answer = CreateAnswer(Start.AddMilliseconds(10), Start.AddMilliseconds(210));

        Assert.True(SNTPLookup.TryParseAnswer(answer, Start, Start.AddMilliseconds(220), out var dateTime));
        Assert.Equal(0, dateTime.Offset);
        Assert.Equal(20, dateTime.RoundTripDelay);
    }

    [Fact]
    public void TryParseAnswer_NoReceiveTime_UsesTheTransmitTime()
    {
        Assert.True(SNTPLookup.TryParseAnswer(CreateAnswer(null, Start.AddSeconds(1)), Start, Start,
            out var dateTime));
        Assert.Equal(1, dateTime.Offset);
    }

    [Fact]
    public void TryParseAnswer_NoNegativeZeroOffset()
    {
        var time = Start.AddTicks(-1000);

        Assert.True(SNTPLookup.TryParseAnswer(CreateAnswer(time, time), Start, Start, out var dateTime));
        Assert.False(double.IsNegative(dateTime.Offset));
    }

    [Fact]
    public void TryParseAnswer_After2036()
    {
        var time = new DateTime(2036, 2, 8, 12, 0, 0, DateTimeKind.Utc);

        Assert.True(SNTPLookup.TryParseAnswer(CreateAnswer(time, time), time, time, out var dateTime));
        Assert.Equal(time, dateTime.NetworkTime);
        Assert.Equal(0, dateTime.Offset);
    }

    [Theory]
    [InlineData(0xDC, 2)] // Leap indicator 3: clock not synchronized
    [InlineData(0x1B, 2)] // Mode 3: client
    [InlineData(0x1C, 0)] // Kiss-o'-Death
    [InlineData(0x1C, 16)] // Clock not synchronized
    public void TryParseAnswer_NotUsable_ReturnsFalse(byte flags, byte stratum)
    {
        Assert.False(SNTPLookup.TryParseAnswer(CreateAnswer(Start, Start, flags, stratum), Start, Start,
            out var dateTime));
        Assert.Null(dateTime);
    }

    [Fact]
    public void TryParseAnswer_NoTransmitTime_ReturnsFalse()
    {
        Assert.False(SNTPLookup.TryParseAnswer(CreateAnswer(Start, null), Start, Start, out _));
    }

    [Fact]
    public void TryParseAnswer_TooShort_ReturnsFalse()
    {
        Assert.False(SNTPLookup.TryParseAnswer(CreateAnswer(Start, Start)[..47], Start, Start, out _));
        Assert.False(SNTPLookup.TryParseAnswer([], Start, Start, out _));
        Assert.False(SNTPLookup.TryParseAnswer(null, Start, Start, out _));
    }
}
