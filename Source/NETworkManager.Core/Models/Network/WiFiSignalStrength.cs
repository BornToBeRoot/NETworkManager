namespace NETworkManager.Models.Network;

/// <summary>
///     Rating of the signal strength of a Wi-Fi connection, see <see cref="WiFi.GetSignalStrength" />.
/// </summary>
public enum WiFiSignalStrength
{
    /// <summary>
    ///     Good for all applications, also voice and video calls.
    /// </summary>
    Good,

    /// <summary>
    ///     Usable, but calls or high rates may suffer.
    /// </summary>
    Fair,

    /// <summary>
    ///     Unreliable: slow, lost packets, disconnects.
    /// </summary>
    Weak
}
