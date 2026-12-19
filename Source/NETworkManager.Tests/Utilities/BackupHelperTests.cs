using System;
using System.IO;
using System.Linq;
using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class BackupHelperTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"NETworkManager.Tests.{Guid.NewGuid()}");

    private string Source => Path.Combine(_folder, "Source");

    private string Destination => Path.Combine(_folder, "Destination", "Backups");

    public BackupHelperTests()
    {
        Directory.CreateDirectory(Source);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }

    [Fact]
    public void GetBackupsToDeleteReturnsTheOldestBackupsOverTheMaximum()
    {
        string[] fileNames =
        [
            "20261216100000_Settings.json",
            "20261218100000_Settings.json",
            "20261217100000_Settings.json",
            "20261215100000_Settings.json"
        ];

        Assert.Equal(["20261216100000_Settings.json", "20261215100000_Settings.json"],
            BackupHelper.GetBackupsToDelete(fileNames, "Settings.json", 2));
    }

    [Fact]
    public void GetBackupsToDeleteReturnsNothingUpToTheMaximum()
    {
        Assert.Empty(BackupHelper.GetBackupsToDelete(["20261218100000_Settings.json"], "Settings.json", 1));
    }

    [Fact]
    public void GetBackupsToDeleteCountsBackupsWithAnyExtension()
    {
        // A profile file can be encrypted (.encrypted) or not (.json)
        string[] fileNames = ["20261218100000_Default.encrypted", "20261217100000_Default.json"];

        Assert.Equal(["20261217100000_Default.json"], BackupHelper.GetBackupsToDelete(fileNames, "Default.encrypted", 1));
    }

    [Fact]
    public void GetBackupsToDeleteIgnoresOtherFiles()
    {
        string[] fileNames =
        [
            "20261218100000_Settings.json",
            "20261217100000_Profiles.json",
            "Settings.json",
            "notes.txt",
            "2026121810_Settings.json"
        ];

        Assert.Empty(BackupHelper.GetBackupsToDelete(fileNames, "Settings.json", 1));
    }

    [Fact]
    public void GetBackupsToDeleteIgnoresBackupsOfFilesWithASimilarName()
    {
        // Backups of the profile files "My_Default" and "Work.Default" are not backups of "Default"
        string[] fileNames =
        [
            "20261218100000_Default.json",
            "20261217100000_My_Default.json",
            "20261216100000_Work.Default.json"
        ];

        Assert.Empty(BackupHelper.GetBackupsToDelete(fileNames, "Default.json", 1));
    }

    [Fact]
    public void CopyBackupsCopiesOnlyTheBackupsOfTheFile()
    {
        File.WriteAllText(Path.Combine(Source, "20261218100000_Settings.json"), "a");
        File.WriteAllText(Path.Combine(Source, "20261217100000_Settings.xml"), "b");

        // Not a backup of the settings (another file, the settings file itself, a temporary file)
        File.WriteAllText(Path.Combine(Source, "20261218100000_Default.json"), "c");
        File.WriteAllText(Path.Combine(Source, "Settings.json"), "d");
        File.WriteAllText(Path.Combine(Source, "20261216100000_Settings.json.tmp"), "e");

        Assert.Equal(2, BackupHelper.CopyBackups(Source, Destination, "Settings.json"));
        Assert.Equal(["20261217100000_Settings.xml", "20261218100000_Settings.json"],
            Directory.GetFiles(Destination).Select(Path.GetFileName).Order());
        Assert.Equal("a", File.ReadAllText(Path.Combine(Destination, "20261218100000_Settings.json")));
    }

    [Fact]
    public void CopyBackupsKeepsAnExistingBackup()
    {
        File.WriteAllText(Path.Combine(Source, "20261218100000_Settings.json"), "new");
        File.WriteAllText(Path.Combine(Source, "20261217100000_Settings.json"), "a");
        Directory.CreateDirectory(Destination);
        File.WriteAllText(Path.Combine(Destination, "20261218100000_Settings.json"), "existing");

        Assert.Equal(1, BackupHelper.CopyBackups(Source, Destination, "Settings.json"));
        Assert.Equal("existing", File.ReadAllText(Path.Combine(Destination, "20261218100000_Settings.json")));
        Assert.True(File.Exists(Path.Combine(Destination, "20261217100000_Settings.json")));
    }

    [Fact]
    public void CopyBackupsWithoutBackupsCreatesNoFolder()
    {
        Assert.Equal(0, BackupHelper.CopyBackups(Path.Combine(_folder, "Missing"), Destination, "Settings.json"));
        Assert.Equal(0, BackupHelper.CopyBackups(Source, Destination, "Settings.json"));
        Assert.False(Directory.Exists(Destination));
    }
}
