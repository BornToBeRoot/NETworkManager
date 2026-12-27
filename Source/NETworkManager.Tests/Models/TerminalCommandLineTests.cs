using NETworkManager.Models.Terminal;
using Xunit;
using ConsoleTerminal = NETworkManager.Models.Terminal.Terminal;

namespace NETworkManager.Tests.Models;

public class TerminalCommandLineTests
{
    private static TerminalSessionInfo Session(string path, string arguments = null)
    {
        return new TerminalSessionInfo
        {
            Console = new ConsoleInfo(ConsoleManager.PowerShellId, "Console", path, arguments),
            ExecutionPolicy = ExecutionPolicy.RemoteSigned
        };
    }

    [Fact]
    public void PowerShellWithoutCommand()
    {
        Assert.Equal("-NoExit -ExecutionPolicy RemoteSigned",
            ConsoleTerminal.BuildCommandLine(Session(@"C:\pwsh.exe")));
    }

    [Fact]
    public void PowerShellRemoteConsole()
    {
        var session = Session(@"C:\pwsh.exe", "-NoLogo");
        session.EnableRemoteConsole = true;
        session.Host = "server01.borntoberoot.net";
        session.Command = "ignored";
        session.AdditionalCommandLine = "-NoProfile";

        Assert.Equal("-NoExit -ExecutionPolicy RemoteSigned -NoLogo -NoProfile " +
                     "-Command \"Enter-PSSession -ComputerName server01.borntoberoot.net\"",
            ConsoleTerminal.BuildCommandLine(session));
    }

    [Theory]
    [InlineData("Get-Date", "-Command \". {Get-Date}\"")]
    [InlineData("Write-Host \"a b\"", "-Command \". {Write-Host \\\"a b\\\"}\"")]
    [InlineData("cd \"C:\\\"", "-Command \". {cd \\\"C:\\\\\\\"}\"")]
    public void PowerShellCommandIsEscaped(string command, string expected)
    {
        var session = Session(@"C:\pwsh.exe");
        session.Command = command;

        Assert.EndsWith(expected, ConsoleTerminal.BuildCommandLine(session));
    }

    [Fact]
    public void OtherConsolesOnlyGetTheirArguments()
    {
        var session = Session(@"C:\Windows\System32\wsl.exe", "~");
        session.Command = "Get-Date";
        session.AdditionalCommandLine = "-d Ubuntu";

        Assert.Equal("~ -d Ubuntu", ConsoleTerminal.BuildCommandLine(session));

        session.EnableRemoteConsole = true;

        Assert.Equal("~ -d Ubuntu", ConsoleTerminal.BuildCommandLine(session));
    }
}
