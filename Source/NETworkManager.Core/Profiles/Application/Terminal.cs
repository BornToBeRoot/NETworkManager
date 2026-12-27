using NETworkManager.Models.Terminal;
using NETworkManager.Settings;
using NETworkManager.Utilities;

namespace NETworkManager.Profiles.Application;

public class Terminal
{
    public static TerminalSessionInfo CreateSessionInfo(ProfileInfo profile)
    {
        // Get group info
        var group = ProfileManager.GetGroupByName(profile.Group);

        return new TerminalSessionInfo
        {
            EnableRemoteConsole = profile.Terminal_EnableRemoteConsole,
            Host = profile.Terminal_Host,

            Command = profile.Terminal_OverrideCommand
                ? profile.Terminal_Command
                : group.Terminal_OverrideCommand
                    ? group.Terminal_Command
                    : SettingsManager.Current.Terminal_Command,
            AdditionalCommandLine = PlaceholderHelper.Resolve(
                profile.Terminal_OverrideAdditionalCommandLine
                    ? profile.Terminal_AdditionalCommandLine
                    : group.Terminal_OverrideAdditionalCommandLine
                        ? group.Terminal_AdditionalCommandLine
                        : SettingsManager.Current.Terminal_AdditionalCommandLine,
                (PlaceholderHelper.Host, profile.Host)),
            ExecutionPolicy = profile.Terminal_OverrideExecutionPolicy
                ? profile.Terminal_ExecutionPolicy
                : group.Terminal_OverrideExecutionPolicy
                    ? group.Terminal_ExecutionPolicy
                    : SettingsManager.Current.Terminal_ExecutionPolicy
        };
    }
}