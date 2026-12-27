using System;
using System.Collections.Generic;
using System.Linq;
using NETworkManager.Models.Terminal;
using Xunit;

namespace NETworkManager.Tests.Models;

public class ConsoleManagerTests
{
    private const string Pwsh = @"C:\Program Files\PowerShell\7\pwsh.exe";
    private const string PwshAlias = @"C:\Users\me\AppData\Local\Microsoft\WindowsApps\pwsh.exe";
    private const string PwshStore = @"C:\Program Files\WindowsApps\Microsoft.PowerShell_7.4.1.0_x64__8wekyb3d8bbwe\pwsh.exe";
    private const string WindowsPowerShell = @"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe";
    private const string Cmd = @"C:\Windows\System32\cmd.exe";
    private const string Wsl = @"C:\Windows\System32\wsl.exe";

    private static List<ConsoleInfo> All => ConsoleManager.Create(Pwsh, WindowsPowerShell, Cmd, Wsl);

    [Theory]
    [InlineData(Pwsh, true, true)]
    [InlineData(@"C:\WINDOWS\POWERSHELL.EXE", true, true)]
    [InlineData(Cmd, true, false)]
    [InlineData(Wsl, true, false)]
    [InlineData(@"C:\Windows\wt.exe", false, false)]
    [InlineData(@"C:\pwsh.exe\other.exe", false, false)]
    [InlineData("", false, false)]
    [InlineData(null, false, false)]
    public void ChecksTheFileName(string path, bool isSupported, bool isPowerShell)
    {
        Assert.Equal(isSupported, ConsoleManager.IsSupported(path));
        Assert.Equal(isPowerShell, ConsoleManager.IsPowerShell(path));
    }

    [Fact]
    public void CreateSkipsConsolesThatAreNotInstalled()
    {
        var consoles = ConsoleManager.Create(null, WindowsPowerShell, Cmd, null);

        Assert.Equal([ConsoleManager.WindowsPowerShellId, ConsoleManager.CommandPromptId], consoles.Select(x => x.Id));
    }

    [Fact]
    public void InitialListHasPowerShellAsDefault()
    {
        var consoles = ConsoleManager.CreateInitialList(All);

        Assert.Equal(ConsoleManager.PowerShellId, Assert.Single(consoles, x => x.IsDefault).Id);
    }

    [Fact]
    public void InitialListWithoutConsolesIsEmpty()
    {
        Assert.Empty(ConsoleManager.CreateInitialList([]));
    }

    // TODO (2028): Remove with PowerShellRename
    [Fact]
    public void InitialListKeepsThePreviousConsoleAsDefault()
    {
        var consoles = ConsoleManager.CreateInitialList(All, WindowsPowerShell.ToUpperInvariant());

        Assert.Equal(4, consoles.Count);
        Assert.Equal(ConsoleManager.WindowsPowerShellId, Assert.Single(consoles, x => x.IsDefault).Id);
    }

    // TODO (2028): Remove with PowerShellRename
    [Fact]
    public void InitialListAddsAPreviousConsoleInAnotherFolder()
    {
        var consoles = ConsoleManager.CreateInitialList(All, @"D:\Tools\pwsh.exe");
        var defaultConsole = Assert.Single(consoles, x => x.IsDefault);

        Assert.Equal(5, consoles.Count);
        Assert.Equal(@"D:\Tools\pwsh.exe", defaultConsole.FilePath);
        Assert.Equal("PowerShell (2)", defaultConsole.Name);
        Assert.NotEqual(Guid.Empty, defaultConsole.Id);
    }

    // TODO (2028): Remove with PowerShellRename
    [Fact]
    public void InitialListReplacesTheVersionedPathOfTheStore()
    {
        var consoles = ConsoleManager.CreateInitialList(ConsoleManager.Create(PwshAlias, WindowsPowerShell, Cmd, null),
            ConsoleManager.ReplaceStorePath(PwshStore, PwshAlias));

        Assert.Equal(3, consoles.Count);
        Assert.Equal(PwshAlias, Assert.Single(consoles, x => x.IsDefault).FilePath);
    }

    // TODO (2028): Remove with PowerShellRename
    [Theory]
    [InlineData(Pwsh)]
    [InlineData(PwshAlias)]
    [InlineData(null)]
    public void OnlyThePathOfTheStoreIsReplaced(string filePath)
    {
        Assert.Equal(filePath, ConsoleManager.ReplaceStorePath(filePath, PwshAlias));
    }

    // TODO (2028): Remove with PowerShellRename
    [Theory]
    [InlineData(PwshAlias, PwshAlias)]
    [InlineData(null, PwshStore)]
    public void InitialListKeepsTheStoreNextToAnotherInstallation(string storeAlias, string expected)
    {
        var consoles = ConsoleManager.CreateInitialList(All, ConsoleManager.ReplaceStorePath(PwshStore, storeAlias));

        Assert.Equal(5, consoles.Count);
        Assert.Equal(expected, Assert.Single(consoles, x => x.IsDefault).FilePath);
    }

    [Fact]
    public void MissingConsolesAreFoundByIdAndPath()
    {
        ConsoleInfo[] consoles =
        [
            new(ConsoleManager.PowerShellId, "Renamed", @"D:\pwsh.exe"),
            new(Guid.NewGuid(), "My cmd", Cmd),
            // A second entry with own arguments doesn't replace the detected one
            new(Guid.NewGuid(), "Ubuntu", Wsl, "-d Ubuntu")
        ];

        Assert.Equal([ConsoleManager.WindowsPowerShellId, ConsoleManager.WslId],
            ConsoleManager.GetMissing(consoles, All).Select(x => x.Id));
    }

    [Fact]
    public void DefaultIsTheFirstPowerShellIfItIsRequired()
    {
        var consoles = All;
        ConsoleManager.SetDefault(consoles, consoles[3]);

        Assert.Equal(ConsoleManager.WslId, ConsoleManager.GetDefault(consoles).Id);
        Assert.Equal(ConsoleManager.PowerShellId, ConsoleManager.GetDefault(consoles, true).Id);
        Assert.Null(ConsoleManager.GetDefault([consoles[3]], true));
        Assert.Null(ConsoleManager.GetDefault([]));
    }

    [Fact]
    public void GetsTheEditedConsole()
    {
        var consoles = All;
        var wsl = consoles[3];
        var edited = new ConsoleInfo(wsl.Id, "Ubuntu", @"D:\wsl.exe", "~ -d Ubuntu");
        consoles[3] = edited;

        Assert.Same(edited, ConsoleManager.GetCurrent(consoles, wsl));

        // Deleted, or changed to another program
        consoles.RemoveAt(3);
        Assert.Same(wsl, ConsoleManager.GetCurrent(consoles, wsl));

        foreach (var filePath in new[] { @"C:\pwsh.exe", @"C:\cmd.exe" })
        {
            var other = new ConsoleInfo(wsl.Id, "WSL", filePath);
            Assert.Same(wsl, ConsoleManager.GetCurrent([other], wsl));
        }

        // PowerShell and Windows PowerShell have the same arguments
        var windowsPowerShell = new ConsoleInfo(consoles[0].Id, "PowerShell", @"C:\powershell.exe");
        Assert.Same(windowsPowerShell, ConsoleManager.GetCurrent([windowsPowerShell], consoles[0]));
    }

    [Fact]
    public void AnEditedConsoleOnlyKeepsAFixedIdForTheSameProgram()
    {
        var consoles = All;
        var wsl = consoles[3];
        var custom = new ConsoleInfo(Guid.NewGuid(), "Custom", Wsl);

        Assert.Equal(wsl.Id, ConsoleManager.GetEditedId(wsl, @"D:\WSL.exe"));
        Assert.Equal(custom.Id, ConsoleManager.GetEditedId(custom, Cmd));

        // Detected again after it was changed to another program
        consoles[3] = new ConsoleInfo(ConsoleManager.GetEditedId(wsl, Cmd), "WSL", Cmd, "/k");
        Assert.NotEqual(wsl.Id, consoles[3].Id);
        Assert.Equal(ConsoleManager.WslId, Assert.Single(ConsoleManager.GetMissing(consoles, All)).Id);
    }

    [Fact]
    public void FindsByIdThenByName()
    {
        var consoles = All;

        Assert.Equal(ConsoleManager.WslId, ConsoleManager.Find(consoles, ConsoleManager.WslId, "PowerShell").Id);
        Assert.Equal(ConsoleManager.WslId, ConsoleManager.Find(consoles, Guid.NewGuid(), "wsl").Id);
        Assert.Null(ConsoleManager.Find(consoles, Guid.NewGuid(), "Ubuntu"));
        Assert.Null(ConsoleManager.Find(consoles, Guid.Empty, null));
    }

    [Fact]
    public void SelectionKeepsAConsoleThatIsNotConfigured()
    {
        var id = Guid.NewGuid();
        var (consoles, selected) = ConsoleManager.GetSelection(All, id, "Ubuntu");

        Assert.Equal(5, consoles.Count);
        Assert.Contains(selected, consoles);
        Assert.Equal((id, "Ubuntu", null), (selected.Id, selected.Name, selected.FilePath));
    }

    [Fact]
    public void SelectionIsTheDefaultWithoutASavedConsole()
    {
        var all = ConsoleManager.CreateInitialList(All);
        var (consoles, selected) = ConsoleManager.GetSelection(all, Guid.Empty, null);

        Assert.Equal(4, consoles.Count);
        Assert.Equal(ConsoleManager.PowerShellId, selected.Id);
    }
}
