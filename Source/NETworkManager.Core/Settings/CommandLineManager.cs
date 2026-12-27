using System;
using System.Linq;
using NETworkManager.Models;
using NETworkManager.Models.Terminal;

namespace NETworkManager.Settings;

public static class CommandLineManager
{
    private const string ParameterIdentifier = "--";
    private const char ValueSplitIdentifier = ':';

    static CommandLineManager()
    {
        // The first parameter is the path of the .exe
        Current = Parse(Environment.GetCommandLineArgs().Skip(1).ToArray());
    }

    /// <summary>
    ///     Parses the command line parameters. A wrong parameter (unknown, missing or invalid value) shows the help with
    ///     the parameters.
    /// </summary>
    /// <param name="parameters">Command line parameters (without the path of the .exe).</param>
    /// <returns>Parsed command line parameters.</returns>
    public static CommandLineInfo Parse(string[] parameters)
    {
        var info = new CommandLineInfo();

        foreach (var parameter in parameters)
        {
            var param = parameter.Split(ValueSplitIdentifier, 2);
            var value = param.Length > 1 ? param[1] : null;

            if (param[0].Equals(ParameterHelp, StringComparison.InvariantCultureIgnoreCase))
            {
                info.Help = true;
            } // Autostart
            else if (param[0].Equals(ParameterAutostart, StringComparison.InvariantCultureIgnoreCase))
            {
                info.Autostart = true;
            } // Reset Settings
            else if (param[0].Equals(ParameterResetSettings, StringComparison.InvariantCultureIgnoreCase))
            {
                info.ResetSettings = true;
            } // Restart
            else if (param[0].Equals(ParameterRestartPid, StringComparison.InvariantCultureIgnoreCase) &&
                     int.TryParse(value, out var restartPid))
            {
                info.RestartPid = restartPid;
            } // Application (by name, not by number)
            else if (param[0].Equals(ParameterApplication, StringComparison.InvariantCultureIgnoreCase) &&
                     Enum.GetNames<ApplicationName>().FirstOrDefault(name =>
                             name != nameof(ApplicationName.None) &&
                             name.Equals(value, StringComparison.OrdinalIgnoreCase)) is { } applicationName)
            {
                info.Application = Enum.Parse<ApplicationName>(applicationName);
            }
            // TODO (2028): Remove with PowerShellRename (files of a version up to 2026.12.18.1): old name of the tool, e.g. in a shortcut
            else if (param[0].Equals(ParameterApplication, StringComparison.InvariantCultureIgnoreCase) &&
                     PowerShellRename.OldApplicationName.Equals(value, StringComparison.OrdinalIgnoreCase))
            {
                info.Application = ApplicationName.Terminal;
            } // Screenshot mode
            else if (param[0].Equals(ParameterScreenshot, StringComparison.InvariantCultureIgnoreCase))
            {
                info.Screenshot = true;
            }
            else
            {
                info.WrongParameter = string.Join(" ", parameters);
                info.Help = true;

                return info;
            }
        }

        return info;
    }

    // Public 
    public static string ParameterHelp => $"{ParameterIdentifier}help";
    public static string ParameterResetSettings => $"{ParameterIdentifier}reset-settings";
    public static string ParameterApplication => $"{ParameterIdentifier}application";

    // Internal use only
    public static string ParameterAutostart => $"{ParameterIdentifier}autostart";
    public static string ParameterRestartPid => $"{ParameterIdentifier}restart-pid";

    // Documentation (screenshots)
    public static string ParameterScreenshot => $"{ParameterIdentifier}screenshot";

    public static CommandLineInfo Current { get; }

    public static string GetParameterWithSplitIdentifier(string parameter)
    {
        return $"{parameter}{ValueSplitIdentifier}";
    }
}
