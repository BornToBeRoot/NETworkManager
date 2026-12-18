using System;
using System.Collections.Generic;

namespace NETworkManager.Utilities;

/// <summary>
///     Class provides static methods to manage auto refresh time.
/// </summary>
public static class AutoRefreshTime
{
    /// <summary>
    ///     Method returns a list with default <see cref="AutoRefreshTimeInfo" />s.
    /// </summary>
    public static IEnumerable<AutoRefreshTimeInfo> GetDefaults => new List<AutoRefreshTimeInfo>
    {
        new(5, TimeUnit.Second),
        new(15, TimeUnit.Second),
        new(30, TimeUnit.Second),
        new(1, TimeUnit.Minute),
        new(5, TimeUnit.Minute)
    };

    /// <summary>
    ///     Method returns a list with <see cref="AutoRefreshTimeInfo" />s to repeat a scan (IP Scanner, Port Scanner): a
    ///     scan takes seconds to minutes, the interval is the pause after it.
    /// </summary>
    public static IEnumerable<AutoRefreshTimeInfo> GetScanDefaults => new List<AutoRefreshTimeInfo>
    {
        new(1, TimeUnit.Minute),
        new(5, TimeUnit.Minute),
        new(15, TimeUnit.Minute),
        new(30, TimeUnit.Minute),
        new(1, TimeUnit.Hour)
    };

    /// <summary>
    ///     Method returns a list with <see cref="AutoRefreshTimeInfo" />s to repeat a DNS lookup: the intervals of a scan
    ///     (<see cref="GetScanDefaults" />) and shorter ones, a lookup takes only milliseconds (e.g. to wait until a
    ///     changed DNS record is propagated).
    /// </summary>
    public static IEnumerable<AutoRefreshTimeInfo> GetDNSLookupDefaults => new List<AutoRefreshTimeInfo>
    {
        new(15, TimeUnit.Second),
        new(30, TimeUnit.Second),
        new(1, TimeUnit.Minute),
        new(5, TimeUnit.Minute),
        new(15, TimeUnit.Minute),
        new(30, TimeUnit.Minute),
        new(1, TimeUnit.Hour)
    };

    /// <summary>
    ///     Method to calculate a <see cref="TimeSpan" /> based on <see cref="AutoRefreshTimeInfo" />.
    /// </summary>
    /// <param name="info"><see cref="AutoRefreshTimeInfo" /> to calculate <see cref="TimeSpan" /></param>
    /// <returns>Returns the calculated <see cref="TimeSpan" />.</returns>
    public static TimeSpan CalculateTimeSpan(AutoRefreshTimeInfo info)
    {
        return info.TimeUnit switch
        {
            TimeUnit.Second => TimeSpan.FromSeconds(info.Value),
            TimeUnit.Minute => TimeSpan.FromMinutes(info.Value),
            TimeUnit.Hour => TimeSpan.FromHours(info.Value),
            _ => throw new Exception("Wrong time unit.")
        };
    }
}