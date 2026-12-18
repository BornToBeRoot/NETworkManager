namespace NETworkManager.Models.Network;

/// <summary>
///     How the text of the content check of the HTTP check is matched.
/// </summary>
public enum HttpContentMode
{
    /// <summary>
    ///     The text must be found (e.g. a text of the real page).
    /// </summary>
    Contains,

    /// <summary>
    ///     The text must not be found (e.g. "Maintenance" of a maintenance page with status 200).
    /// </summary>
    NotContains
}
