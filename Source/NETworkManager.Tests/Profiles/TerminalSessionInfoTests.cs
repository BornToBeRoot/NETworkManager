using System;
using System.Collections.Generic;
using NETworkManager.Models.Terminal;
using NETworkManager.Profiles;
using NETworkManager.Settings;
using Xunit;
using TerminalProfile = NETworkManager.Profiles.Application.Terminal;

namespace NETworkManager.Tests.Profiles;

public class TerminalSessionInfoTests
{
    private static readonly List<ConsoleInfo> Consoles = ConsoleManager.CreateInitialList(ConsoleManager.Create(
        @"C:\pwsh.exe", @"C:\powershell.exe", @"C:\cmd.exe", @"C:\wsl.exe"));

    private static ProfileInfo Profile(Guid? console = null, string name = null, bool remote = false, bool command = false)
    {
        return new ProfileInfo
        {
            Terminal_OverrideConsole = console != null,
            Terminal_ConsoleId = console ?? Guid.Empty,
            Terminal_ConsoleName = name,
            Terminal_EnableRemoteConsole = remote,
            Terminal_OverrideCommand = command
        };
    }

    private static GroupInfo Group(Guid? console = null, string name = null, bool command = false)
    {
        return new GroupInfo("Group")
        {
            Terminal_OverrideConsole = console != null,
            Terminal_ConsoleId = console ?? Guid.Empty,
            Terminal_ConsoleName = name,
            Terminal_OverrideCommand = command
        };
    }

    [Fact]
    public void ProfileWinsOverGroupAndDefault()
    {
        Assert.Equal(ConsoleManager.CommandPromptId, TerminalProfile.GetConsole(Profile(ConsoleManager.CommandPromptId),
            Group(ConsoleManager.WslId), Consoles).Console.Id);
        Assert.Equal(ConsoleManager.WslId,
            TerminalProfile.GetConsole(Profile(), Group(ConsoleManager.WslId), Consoles).Console.Id);
        Assert.Equal(ConsoleManager.PowerShellId, TerminalProfile.GetConsole(Profile(), Group(), Consoles).Console.Id);
    }

    [Fact]
    public void AConsoleThatIsNotConfiguredIsNeverReplaced()
    {
        var (console, name) = TerminalProfile.GetConsole(Profile(Guid.NewGuid(), "Ubuntu"), Group(), Consoles);

        Assert.Null(console);
        Assert.Equal("Ubuntu", name);

        (console, name) = TerminalProfile.GetConsole(Profile(), Group(Guid.NewGuid(), "Debian"), Consoles);

        Assert.Null(console);
        Assert.Equal("Debian", name);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ARemoteConsoleOrCommandUsesPowerShell(bool remote, bool command)
    {
        Assert.Equal(ConsoleManager.PowerShellId, TerminalProfile.GetConsole(Profile(remote: remote, command: command),
            Group(ConsoleManager.WslId), Consoles).Console.Id);
    }

    [Fact]
    public void TheCommandOfAGroupIsIgnoredWithAnotherConsole()
    {
        Assert.Equal(ConsoleManager.WslId,
            TerminalProfile.GetConsole(Profile(), Group(ConsoleManager.WslId, command: true), Consoles).Console.Id);
    }

    public static TheoryData<Guid?, Guid, bool> GroupCommandLines => new()
    {
        // Same console, also if the profile selects it itself
        { ConsoleManager.WslId, ConsoleManager.WslId, true },
        // Remote console or command of the profile, or its own console
        { ConsoleManager.WslId, ConsoleManager.PowerShellId, false },
        { ConsoleManager.WslId, ConsoleManager.CommandPromptId, false },
        { ConsoleManager.PowerShellId, ConsoleManager.WslId, false },
        // PowerShell and Windows PowerShell have the same arguments
        { ConsoleManager.PowerShellId, ConsoleManager.WindowsPowerShellId, true },
        // Group without an own console
        { null, ConsoleManager.PowerShellId, true },
        { null, ConsoleManager.WslId, false },
        // Console of the group isn't configured
        { new Guid("6f1c5a0e-3b0d-4a53-9a57-0d1c8f0e7aff"), ConsoleManager.PowerShellId, false }
    };

    [Theory]
    [MemberData(nameof(GroupCommandLines))]
    public void TheCommandLineOfAGroupIsOnlyUsedForItsConsole(Guid? groupConsole, Guid console, bool expected)
    {
        Assert.Equal(expected, TerminalProfile.IsCommandLineOfGroupSupported(Group(groupConsole),
            ConsoleManager.Find(Consoles, console, null), Consoles));
    }

    [Fact]
    public void TheCommandLineOfAGroupIsNotUsedWithoutAConsole()
    {
        Assert.False(TerminalProfile.IsCommandLineOfGroupSupported(Group(ConsoleManager.WslId), null, Consoles));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AMissingConsoleOfTheGroupIsNotReplacedByPowerShell(bool remote, bool command)
    {
        Assert.Equal((null, "Ubuntu"), TerminalProfile.GetConsole(Profile(remote: remote, command: command),
            Group(Guid.NewGuid(), "Ubuntu"), Consoles));
    }

    private static SettingsInfo Settings(Guid defaultConsole)
    {
        var consoles = ConsoleManager.Create(@"C:\pwsh.exe", @"C:\powershell.exe", @"C:\cmd.exe", @"C:\wsl.exe");
        ConsoleManager.SetDefault(consoles, ConsoleManager.Find(consoles, defaultConsole, null));

        return new SettingsInfo
        {
            Terminal_Consoles = [.. consoles],
            Terminal_Command = "settings",
            Terminal_AdditionalCommandLine = "-settings",
            Terminal_ExecutionPolicy = ExecutionPolicy.RemoteSigned
        };
    }

    public static TheoryData<Guid, Guid?, Guid?, bool, string> ProfileCommandLines => new()
    {
        // Default, console of the group, console of the profile, remote console
        { ConsoleManager.PowerShellId, null, null, false, "-profile" },
        // For PowerShell if no console is selected
        { ConsoleManager.WslId, null, null, false, null },
        { ConsoleManager.WslId, null, null, true, "-profile" },
        // For the selected console
        { ConsoleManager.PowerShellId, ConsoleManager.WslId, null, false, "-profile" },
        { ConsoleManager.PowerShellId, null, ConsoleManager.WslId, false, "-profile" }
    };

    [Theory]
    [MemberData(nameof(ProfileCommandLines))]
    public void TheCommandLineOfAProfileIsOnlyUsedForItsConsole(Guid defaultConsole, Guid? groupConsole,
        Guid? profileConsole, bool remote, string expected)
    {
        var profile = Profile(profileConsole, remote: remote);
        profile.Terminal_OverrideAdditionalCommandLine = true;
        profile.Terminal_AdditionalCommandLine = "-profile";

        Assert.Equal(expected, TerminalProfile.CreateSessionInfo(profile, Group(groupConsole), Settings(defaultConsole))
            .AdditionalCommandLine);
    }

    [Theory]
    [InlineData("Windows PowerShell", "group", "-group", ExecutionPolicy.Bypass)]
    // Disabled in a group with WSL, but still saved
    [InlineData("WSL", "settings", "-settings", ExecutionPolicy.RemoteSigned)]
    // Not configured: can be PowerShell, but the arguments can also be for another console
    [InlineData("Missing", "group", "-settings", ExecutionPolicy.Bypass)]
    public void APowerShellSessionOnlyUsesTheOptionsOfAPowerShellGroup(string groupConsole, string command,
        string commandLine, ExecutionPolicy executionPolicy)
    {
        var group = Group(Guid.NewGuid(), groupConsole, true);
        group.Terminal_Command = "group";
        group.Terminal_OverrideAdditionalCommandLine = true;
        group.Terminal_AdditionalCommandLine = "-group";
        group.Terminal_OverrideExecutionPolicy = true;
        group.Terminal_ExecutionPolicy = ExecutionPolicy.Bypass;

        var sessionInfo = TerminalProfile.CreateSessionInfo(Profile(ConsoleManager.PowerShellId), group,
            Settings(ConsoleManager.WslId));

        Assert.Equal((command, commandLine, executionPolicy),
            (sessionInfo.Command, sessionInfo.AdditionalCommandLine, sessionInfo.ExecutionPolicy));
    }

    [Fact]
    public void CopiesKeepTheConsole()
    {
        var id = Guid.NewGuid();
        var profile = new ProfileInfo(Profile(id, "Ubuntu"));
        var group = new GroupInfo(Group(id, "Ubuntu"));

        Assert.Equal((true, id, "Ubuntu"),
            (profile.Terminal_OverrideConsole, profile.Terminal_ConsoleId, profile.Terminal_ConsoleName));
        Assert.Equal((true, id, "Ubuntu"),
            (group.Terminal_OverrideConsole, group.Terminal_ConsoleId, group.Terminal_ConsoleName));
    }
}
