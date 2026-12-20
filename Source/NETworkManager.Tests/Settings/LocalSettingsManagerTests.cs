using System;
using System.IO;
using NETworkManager.Settings;
using Xunit;

namespace NETworkManager.Tests.Settings;

// TODO (2028): Remove with LocalSettingsManager.DeleteLegacyWindowSettings (user.config before 2026.12.19.0)
public class LocalSettingsManagerTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"NETworkManager.Tests.{Guid.NewGuid()}");

    public LocalSettingsManagerTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }

    private string WriteFile(string relativePath)
    {
        var filePath = Path.Combine(_folder, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        File.WriteAllText(filePath, "<configuration />");

        return filePath;
    }

    [Fact]
    public void DeleteLegacyWindowSettingsDeletesTheFoldersOfTheUserConfig()
    {
        WriteFile(@"NETworkManager_Url_abc/2026.11.15.0/user.config");
        WriteFile(@"NETworkManager_Url_abc/2026.12.18.0/user.config");
        WriteFile(@"NETworkManager.exe_StrongName_def/2026.12.18.0/user.config");

        Assert.Equal(2, LocalSettingsManager.DeleteLegacyWindowSettings(_folder, "NETworkManager"));
        Assert.False(Directory.Exists(Path.Combine(_folder, "NETworkManager_Url_abc")));
        Assert.False(Directory.Exists(Path.Combine(_folder, "NETworkManager.exe_StrongName_def")));
    }

    [Fact]
    public void DeleteLegacyWindowSettingsKeepsOtherFilesAndFolders()
    {
        // A folder with another file, the folder of another application, the files of NETworkManager
        var otherFile = WriteFile(@"NETworkManager_Url_abc/2026.12.18.0/notes.txt");
        WriteFile(@"NETworkManager_Url_abc/2026.12.18.0/user.config");
        var otherApplication = WriteFile(@"Other_Url_abc/1.0.0.0/user.config");
        var localSettings = WriteFile("LocalSettings.json");
        var puttyLog = WriteFile(@"PuTTY_Log/host.log");

        Assert.Equal(0, LocalSettingsManager.DeleteLegacyWindowSettings(_folder, "NETworkManager"));
        Assert.True(File.Exists(otherFile));
        Assert.True(File.Exists(Path.Combine(_folder, @"NETworkManager_Url_abc/2026.12.18.0/user.config")));
        Assert.True(File.Exists(otherApplication));
        Assert.True(File.Exists(localSettings));
        Assert.True(File.Exists(puttyLog));
    }

    [Fact]
    public void DeleteLegacyWindowSettingsWithoutFolder()
    {
        Assert.Equal(0,
            LocalSettingsManager.DeleteLegacyWindowSettings(Path.Combine(_folder, "Missing"), "NETworkManager"));
    }
}
