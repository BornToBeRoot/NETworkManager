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
}
