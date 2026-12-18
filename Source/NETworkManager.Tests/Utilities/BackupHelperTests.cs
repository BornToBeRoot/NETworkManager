using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class BackupHelperTests
{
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
}
