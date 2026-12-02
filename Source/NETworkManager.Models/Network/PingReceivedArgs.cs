using System;

namespace NETworkManager.Models.Network;

/// <summary>
///     Contains the result of a check of a <see cref="HostMonitor" />.
/// </summary>
public class PingReceivedArgs : EventArgs
{
    /// <summary>
    ///     Creates a new instance of <see cref="PingReceivedArgs" /> with the given <see cref="PingInfo" />.
    /// </summary>
    /// <param name="args">Result of the check.</param>
    /// <param name="errorMessage">Message if the check failed with an error (e.g. no network), otherwise null.</param>
    /// <param name="error">Error of the failed check (e.g. to show a localized message), otherwise null.</param>
    public PingReceivedArgs(PingInfo args, string errorMessage = null, Exception error = null)
    {
        Args = args;
        ErrorMessage = errorMessage;
        Error = error;
    }

    /// <summary>
    ///     Ping information.
    /// </summary>
    public PingInfo Args { get; }

    /// <summary>
    ///     Message if the check failed with an error (status <see cref="System.Net.NetworkInformation.IPStatus.Unknown" />),
    ///     otherwise null.
    /// </summary>
    public string ErrorMessage { get; }

    /// <summary>
    ///     Error of the failed check, otherwise null.
    /// </summary>
    public Exception Error { get; }
}
