namespace NETworkManager.Models.Network;

/// <summary>
///     Where the text of the content check of the HTTP check is searched.
/// </summary>
public enum HttpContentTarget
{
    /// <summary>
    ///     Body of the response (GET only), at most <see cref="HTTPHostMonitorProbe.MaxContentLength" /> bytes.
    /// </summary>
    Body,

    /// <summary>
    ///     Headers of the response as "Name: Value" lines (see <see cref="HTTPHostMonitorProbe.FormatHeaders" />).
    /// </summary>
    Headers
}
