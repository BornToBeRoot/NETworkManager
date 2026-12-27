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
        return CreateSessionInfo(profile, ProfileManager.GetGroupByName(profile.Group), SettingsManager.Current);
    }

    /// <summary>
    ///     Creates the session of a profile from its values, the ones of the group and the settings.
    /// </summary>
    /// <param name="profile">Profile.</param>
    /// <param name="group">Group of the profile.</param>
    /// <param name="settings">Settings.</param>
    /// <returns>Session, without a console if the one of the profile or group isn't configured.</returns>
    public static TerminalSessionInfo CreateSessionInfo(ProfileInfo profile, GroupInfo group, SettingsInfo settings)
    {
        var (console, consoleName) = GetConsole(profile, group, settings.Terminal_Consoles);

        // The command, additional command line and execution policy of the settings are for PowerShell
        var isPowerShell = console is { IsPowerShell: true };
        var enableRemoteConsole = isPowerShell && profile.Terminal_EnableRemoteConsole;

        var useGroupCommandLine = IsCommandLineOfGroupSupported(group, console, settings.Terminal_Consoles);

        // Disabled in a group with e.g. WSL, but still saved. A console that isn't configured can be PowerShell.
        var useGroupPowerShellOptions = !group.Terminal_OverrideConsole ||
                                        ConsoleManager.Find(settings.Terminal_Consoles, group.Terminal_ConsoleId,
                                            group.Terminal_ConsoleName) is null or { IsPowerShell: true };

        // Without a selected console, the arguments are for PowerShell (another default doesn't know e.g. "-NoProfile")
        var useProfileCommandLine =
            isPowerShell || profile.Terminal_OverrideConsole || group.Terminal_OverrideConsole;

        return new TerminalSessionInfo
        {
            Console = console,
            ConsoleName = consoleName,

            EnableRemoteConsole = enableRemoteConsole,
            Host = profile.Terminal_Host,

            Command = profile.Terminal_OverrideCommand
                ? profile.Terminal_Command
                : group.Terminal_OverrideCommand && useGroupPowerShellOptions
                    ? group.Terminal_Command
                    : settings.Terminal_Command,
            AdditionalCommandLine = PlaceholderHelper.Resolve(
                profile.Terminal_OverrideAdditionalCommandLine && useProfileCommandLine
                    ? profile.Terminal_AdditionalCommandLine
                    : group.Terminal_OverrideAdditionalCommandLine && useGroupCommandLine
                        ? group.Terminal_AdditionalCommandLine
                        : isPowerShell
                            ? settings.Terminal_AdditionalCommandLine
                            : null,
                (PlaceholderHelper.Host, enableRemoteConsole ? profile.Terminal_Host : profile.Host)),
            ExecutionPolicy = profile.Terminal_OverrideExecutionPolicy
                ? profile.Terminal_ExecutionPolicy
                : group.Terminal_OverrideExecutionPolicy && useGroupPowerShellOptions
                    ? group.Terminal_ExecutionPolicy
                    : settings.Terminal_ExecutionPolicy
        };
    }

    /// <summary>
    ///     Checks if the additional command line of a group is for the console of the session: another console doesn't
    ///     know it (e.g. PowerShell and "-d Ubuntu", or WSL and "-NoProfile").
    /// </summary>
    /// <param name="group">Group of the profile.</param>
    /// <param name="console">Console of the session, <c>null</c> if it isn't configured.</param>
    /// <param name="consoles">Consoles of the settings.</param>
    /// <returns><c>true</c> if the additional command line of the group can be used.</returns>
    public static bool IsCommandLineOfGroupSupported(GroupInfo group, ConsoleInfo console,
        IReadOnlyCollection<ConsoleInfo> consoles)
    {
        if (console == null)
            return false;

        // Without an own console, it is for PowerShell like the one of the settings
        if (!group.Terminal_OverrideConsole)
            return console.IsPowerShell;

        var groupConsole = ConsoleManager.Find(consoles, group.Terminal_ConsoleId, group.Terminal_ConsoleName);

        return groupConsole != null &&
               (groupConsole.Id == console.Id || (groupConsole.IsPowerShell && console.IsPowerShell));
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
