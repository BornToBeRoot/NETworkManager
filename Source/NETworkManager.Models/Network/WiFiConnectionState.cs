namespace NETworkManager.Models.Network;

/// <summary>
///     State of the current Wi-Fi connection, see <see cref="WiFi.GetCurrentConnection" />.
/// </summary>
public enum WiFiConnectionState
{
    /// <summary>
    ///     A Wi-Fi adapter is connected.
    /// </summary>
    Connected,

    /// <summary>
    ///     There are Wi-Fi adapters, but none is connected (e.g. the computer uses a cable).
    /// </summary>
    NotConnected,

    /// <summary>
    ///     A Wi-Fi adapter is (re)connecting, e.g. while it roams to another access point.
    /// </summary>
    Connecting,

    /// <summary>
    ///     There is no Wi-Fi adapter.
    /// </summary>
    NoAdapter,

    /// <summary>
    ///     The access to the Wi-Fi adapter is denied (location permission, Windows 11 24H2+).
    /// </summary>
    AccessDenied,

    /// <summary>
    ///     The connection could not be read (logged).
    /// </summary>
    Error
}
