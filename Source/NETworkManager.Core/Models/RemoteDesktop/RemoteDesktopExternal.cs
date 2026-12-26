using System.Collections.Generic;

namespace NETworkManager.Models.RemoteDesktop;

/// <summary>
///     Remote desktop session in the Remote Desktop Connection of Windows (mstsc.exe).
/// </summary>
public static class RemoteDesktopExternal
{
    /// <summary>
    ///     File name of the Remote Desktop Connection.
    /// </summary>
    public const string FileName = "mstsc.exe";

    /// <summary>
    ///     Get the command line arguments to connect to the host of a session.
    /// </summary>
    /// <param name="sessionInfo">Session to connect to.</param>
    /// <returns>List of arguments.</returns>
    public static List<string> GetArguments(RemoteDesktopSessionInfo sessionInfo)
    {
        // An IPv6 address needs brackets to separate the port
        var host = sessionInfo.Hostname.Contains(':') ? $"[{sessionInfo.Hostname}]" : sessionInfo.Hostname;

        List<string> arguments = [$"/v:{host}:{sessionInfo.Port}"];

        if (sessionInfo.AdminSession)
            arguments.Add("/admin");

        return arguments;
    }
}
