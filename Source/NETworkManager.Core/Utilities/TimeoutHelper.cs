using System;

namespace NETworkManager.Utilities;

/// <summary>
///     Helpers for timeout values.
/// </summary>
public static class TimeoutHelper
{
    /// <summary>
    ///     Converts a timeout in milliseconds to whole seconds (rounded, at least one second), limited to
    ///     <paramref name="minimum" /> and <paramref name="maximum" />. Used to migrate settings that were changed from
    ///     milliseconds to seconds.
    /// </summary>
    /// <param name="milliseconds">Timeout in milliseconds.</param>
    /// <param name="minimum">Minimum in seconds.</param>
    /// <param name="maximum">Maximum in seconds.</param>
    /// <returns>Timeout in seconds.</returns>
    public static int MillisecondsToSeconds(int milliseconds, int minimum, int maximum)
    {
        var seconds = (int)Math.Round(milliseconds / 1000.0, MidpointRounding.AwayFromZero);

        return Math.Clamp(seconds, minimum, maximum);
    }
}
