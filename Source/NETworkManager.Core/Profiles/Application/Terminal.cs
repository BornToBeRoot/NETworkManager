using System;
using System.Collections.Generic;
using NETworkManager.Models.Terminal;
using NETworkManager.Settings;
using NETworkManager.Utilities;

namespace NETworkManager.Profiles.Application;

public static class Terminal
{
    public static TerminalSessionInfo CreateSessionInfo(ProfileInfo profile)
    {
        // Get group info
        var group = ProfileManager.GetGroupByName(profile.Group);

        var settings = SettingsManager.Current;

        var (console, consoleName) = GetConsole(profile, group, settings.Terminal_Consoles);

        // The command, additional command line and execution policy of the settings are for PowerShell
        var isPowerShell = console is { IsPowerShell: true };
        var enableRemoteConsole = isPowerShell && profile.Terminal_EnableRemoteConsole;

        // Another console than the one of the group doesn't know its arguments (e.g. WSL and "-NoProfile")
        var useGroupCommandLine = isPowerShell || (group.Terminal_OverrideConsole && !profile.Terminal_OverrideConsole);

        return new TerminalSessionInfo
        {
            Console = console,
            ConsoleName = consoleName,

            EnableRemoteConsole = enableRemoteConsole,
            Host = profile.Terminal_Host,

            Command = profile.Terminal_OverrideCommand
                ? profile.Terminal_Command
                : group.Terminal_OverrideCommand
                    ? group.Terminal_Command
                    : settings.Terminal_Command,
            AdditionalCommandLine = PlaceholderHelper.Resolve(
                profile.Terminal_OverrideAdditionalCommandLine
                    ? profile.Terminal_AdditionalCommandLine
                    : group.Terminal_OverrideAdditionalCommandLine && useGroupCommandLine
                        ? group.Terminal_AdditionalCommandLine
                        : isPowerShell
                            ? settings.Terminal_AdditionalCommandLine
                            : null,
                (PlaceholderHelper.Host, enableRemoteConsole ? profile.Terminal_Host : profile.Host)),
            ExecutionPolicy = profile.Terminal_OverrideExecutionPolicy
                ? profile.Terminal_ExecutionPolicy
                : group.Terminal_OverrideExecutionPolicy
                    ? group.Terminal_ExecutionPolicy
                    : settings.Terminal_ExecutionPolicy
        };
    }

    /// <summary>
    ///     Creates a session of a console with the default settings.
    /// </summary>
    /// <param name="console">Console to start.</param>
    /// <returns>Session.</returns>
    public static TerminalSessionInfo CreateSessionInfo(ConsoleInfo console)
    {
        var settings = SettingsManager.Current;

        return new TerminalSessionInfo
        {
            Console = console,
            ConsoleName = console.Name,
            Command = settings.Terminal_Command,
            // For PowerShell, other consoles have their own arguments
            AdditionalCommandLine = console.IsPowerShell
                ? PlaceholderHelper.Resolve(settings.Terminal_AdditionalCommandLine, (PlaceholderHelper.Host, null))
                : null,
            ExecutionPolicy = settings.Terminal_ExecutionPolicy
        };
    }

    /// <summary>
    ///     Gets the console of a profile: its own, the one of the group or the default.
    /// </summary>
    /// <param name="profile">Profile.</param>
    /// <param name="group">Group of the profile.</param>
    /// <param name="consoles">Consoles of the settings.</param>
    /// <returns>Console and its name. The console is <c>null</c> if it isn't configured (never silently another one).</returns>
    public static (ConsoleInfo Console, string Name) GetConsole(ProfileInfo profile, GroupInfo group,
        IReadOnlyCollection<ConsoleInfo> consoles)
    {
        if (profile.Terminal_OverrideConsole)
            return Find(profile.Terminal_ConsoleId, profile.Terminal_ConsoleName);

        // A remote console or command needs PowerShell, also if another console is the default
        var requiresPowerShell = profile.Terminal_EnableRemoteConsole || profile.Terminal_OverrideCommand;

        if (group.Terminal_OverrideConsole)
        {
            var groupConsole = Find(group.Terminal_ConsoleId, group.Terminal_ConsoleName);

            if (!requiresPowerShell || groupConsole.Console is null or { IsPowerShell: true })
                return groupConsole;
        }

        // The command of the group is only used without its own console (it can't be edited for e.g. WSL)
        requiresPowerShell |= group.Terminal_OverrideCommand;

        var console = ConsoleManager.GetDefault(consoles, requiresPowerShell);

        return (console, console?.Name ?? (requiresPowerShell ? "PowerShell" : null));

        (ConsoleInfo Console, string Name) Find(Guid id, string name)
        {
            var found = ConsoleManager.Find(consoles, id, name);

            return (found, found?.Name ?? name);
        }
    }
}
