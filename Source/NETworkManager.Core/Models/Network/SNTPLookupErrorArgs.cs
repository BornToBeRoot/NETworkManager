using System;

namespace NETworkManager.Models.Network;

/// <summary>
///     Contains the information of an error in a <see cref="SNTPLookup" />.
/// </summary>
/// <param name="server">SNTP server as entered.</param>
/// <param name="ipEndPoint">IP endpoint of the server, null if it could not be resolved.</param>
/// <param name="error">Reason of the error.</param>
/// <param name="errorMessage">
///     Message of <see cref="SNTPLookupError.DNS" /> and <see cref="SNTPLookupError.Other" />, otherwise null.
/// </param>
public class SNTPLookupErrorArgs(string server, string ipEndPoint, SNTPLookupError error, string errorMessage = null)
    : EventArgs
{
    /// <summary>
    ///     SNTP server as entered.
    /// </summary>
    public string Server { get; } = server;

    /// <summary>
    ///     IP endpoint of the server, null if it could not be resolved.
    /// </summary>
    public string IPEndPoint { get; } = ipEndPoint;

    /// <summary>
    ///     Reason of the error.
    /// </summary>
    public SNTPLookupError Error { get; } = error;

    /// <summary>
    ///     Message of <see cref="SNTPLookupError.DNS" /> and <see cref="SNTPLookupError.Other" />, otherwise null.
    /// </summary>
    public string ErrorMessage { get; } = errorMessage;
}
