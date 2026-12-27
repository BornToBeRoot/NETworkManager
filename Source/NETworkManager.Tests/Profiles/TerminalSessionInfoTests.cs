using System;
using System.Collections.Generic;
using NETworkManager.Models.Terminal;
using NETworkManager.Profiles;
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
