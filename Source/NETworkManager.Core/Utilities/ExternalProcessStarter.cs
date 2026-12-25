using System;
using System.Diagnostics;
using log4net;

namespace NETworkManager.Utilities;

/// <summary>
/// Provides helper methods for starting external processes and opening URLs.
/// </summary>
public static class ExternalProcessStarter
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(ExternalProcessStarter));

    /// <summary>
    ///     Open a url with the default browser.
    /// </summary>
    /// <param name="url">Url like: https://github.com/BornToBeRoot</param>
    public static void OpenUrl(string url)
    {
        try
        {
            // Without "cmd", which would expand variables like %CD% in the url.
            using var process = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            // E.g. no default browser
            Log.Error($"Could not open {url}.", ex);
        }
    }

    /// <summary>
    /// Starts an external process by filename.
    /// </summary>
    /// <param name="filename">The name or path of the executable to run (e.g. "WF.msc").</param>
    /// <param name="asAdmin">If <c>true</c>, the process is started with elevated privileges via UAC.</param>
    public static void RunProcess(string filename, bool asAdmin = false)
    {
        RunProcess(filename, null, asAdmin);
    }

    /// <summary>
    /// Starts an external process by filename with optional arguments.
    /// </summary>
    /// <param name="filename">The name or path of the executable to run.</param>
    /// <param name="arguments">Optional command-line arguments to pass to the process.</param>
    /// <param name="asAdmin">If <c>true</c>, the process is started with elevated privileges via UAC.</param>
    public static void RunProcess(string filename, string arguments, bool asAdmin = false)
    {
        ProcessStartInfo info = new()
        {
            FileName = filename,
            UseShellExecute = true
        };

        if (!string.IsNullOrEmpty(arguments))
            info.Arguments = arguments;

        if (asAdmin)
            info.Verb = "runas";

        Process.Start(info);
    }
}