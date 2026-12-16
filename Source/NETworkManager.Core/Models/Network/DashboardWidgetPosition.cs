namespace NETworkManager.Models.Network;

/// <summary>
///     Position of a dashboard widget that shares a row with another widget (latency: next to the network connection,
///     WiFi: next to the speed test).
/// </summary>
public enum DashboardWidgetPosition
{
    /// <summary>
    ///     Right next to the other widget (1/3 of the width). In a narrow window it gets its own row like
    ///     <see cref="OwnRow" />, without the other widget it spans the row.
    /// </summary>
    NextToOtherWidget,

    /// <summary>
    ///     Own row (latency: below the network connection, WiFi: above the speed test).
    /// </summary>
    OwnRow
}
