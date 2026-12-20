using System;
using System.IO;
using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class DirectoryHelperTests
{
    private static string Validate(string path)
    {
        return DirectoryHelper.ValidateFolderPath(path, "Test", "Test_FolderLocation", "default location");
    }

    [Fact]
    public void ValidateFolderPathReturnsTheFullPathWithoutTrailingSeparator()
    {
        var folder = Path.Combine(Path.GetTempPath(), "NETworkManager", "Settings");

        Assert.Equal(folder, Validate(folder + Path.DirectorySeparatorChar));
    }

    [Fact]
    public void ValidateFolderPathExpandsEnvironmentVariables()
    {
        Environment.SetEnvironmentVariable("NETWORKMANAGER_TEST_FOLDER", Path.GetTempPath());

        Assert.Equal(Path.Combine(Path.GetTempPath(), "Settings"),
            Validate(Path.Combine("%NETWORKMANAGER_TEST_FOLDER%", "Settings")));
    }

    [Theory]
    [InlineData("Settings")]
    [InlineData("%NETWORKMANAGER_UNKNOWN_VARIABLE%")]
    public void ValidateFolderPathRejectsARelativePath(string path)
    {
        Assert.Null(Validate(path));
    }

    [Fact]
    public void ValidateFolderPathRejectsAFile()
    {
        var filePath = Path.GetTempFileName();

        try
        {
            Assert.Null(Validate(filePath));
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    [Fact]
    public void IsSameFolderIgnoresCaseAndTrailingSeparator()
    {
        var folder = Path.Combine(Path.GetTempPath(), "NETworkManager", "Settings");

        Assert.True(DirectoryHelper.IsSameFolder(folder, folder + Path.DirectorySeparatorChar));
        Assert.True(DirectoryHelper.IsSameFolder(folder.ToUpperInvariant(), folder));
        Assert.True(DirectoryHelper.IsSameFolder(Path.Combine(folder, "..", "Settings"), folder));
    }

    [Fact]
    public void IsSameFolderExpandsEnvironmentVariables()
    {
        Environment.SetEnvironmentVariable("NETWORKMANAGER_TEST_FOLDER", Path.GetTempPath());

        Assert.True(DirectoryHelper.IsSameFolder(Path.Combine("%NETWORKMANAGER_TEST_FOLDER%", "Profiles"),
            Path.Combine(Path.GetTempPath(), "Profiles")));
    }

    [Theory]
    [InlineData("Profiles")]
    [InlineData("")]
    [InlineData(null)]
    public void IsSameFolderIsFalseForOtherOrInvalidFolders(string otherPath)
    {
        var folder = Path.Combine(Path.GetTempPath(), "NETworkManager", "Settings");

        Assert.False(DirectoryHelper.IsSameFolder(folder, otherPath is null ? null : Path.Combine(folder, "..", otherPath)));
    }
}
