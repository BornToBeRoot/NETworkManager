namespace NETworkManager.Models.Terminal;

/// <summary>
///     Class to store information about a session of the Terminal.
/// </summary>
public class TerminalSessionInfo
{
    /// <summary>
    ///     Console to start, <c>null</c> if the console of the profile or group isn't configured.
    /// </summary>
    public ConsoleInfo Console { get; set; }

    /// <summary>
    ///     Name of the console, also if it isn't configured.
    /// </summary>
    public string ConsoleName { get; set; }

    /// <summary>
    ///     Enable the remote console (PowerShell).
    /// </summary>
    public bool EnableRemoteConsole { get; set; }

    /// <summary>
    ///     Host to connect to.
    /// </summary>
    public string Host { get; set; }

    /// <summary>
    ///     Command to execute (PowerShell).
    /// </summary>
    public string Command { get; set; }

    /// <summary>
    ///     Additional command line arguments.
    /// </summary>
    public string AdditionalCommandLine { get; set; }

    /// <summary>
    ///     Execution policy to use (PowerShell).
    /// </summary>
    public ExecutionPolicy ExecutionPolicy { get; set; }
}
