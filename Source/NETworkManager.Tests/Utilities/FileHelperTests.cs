using System;
using System.IO;
using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class FileHelperTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"NETworkManager.Tests.{Guid.NewGuid()}");

    public FileHelperTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }

    [Fact]
    public void WritesANewFile()
    {
        var path = Path.Combine(_folder, "Settings.json");

        FileHelper.WriteAllTextAtomic(path, "{ \"Version\": \"2026.12.19.0\" }");

        Assert.Equal("{ \"Version\": \"2026.12.19.0\" }", File.ReadAllText(path));
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void ReplacesAnExistingFile()
    {
        var path = Path.Combine(_folder, "Settings.json");
        File.WriteAllText(path, "old content that is longer than the new one");

        FileHelper.WriteAllTextAtomic(path, "new");

        Assert.Equal("new", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(_folder));
    }

    [Fact]
    public void WritesUtf8WithoutBom()
    {
        var path = Path.Combine(_folder, "Settings.json");

        FileHelper.WriteAllTextAtomic(path, "ä");

        Assert.Equal([0xC3, 0xA4], File.ReadAllBytes(path));
    }

    [Fact]
    public void KeepsTheFileAndRemovesTheTemporaryFileOnError()
    {
        // The target is a folder: the temporary file is written, replacing the target fails
        var path = Path.Combine(_folder, "Folder");
        Directory.CreateDirectory(path);

        Assert.ThrowsAny<Exception>(() => FileHelper.WriteAllBytesAtomic(path, [1, 2, 3]));

        Assert.True(Directory.Exists(path));
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void ReplacesTheTargetOfASymbolicLink()
    {
        var target = Path.Combine(_folder, "Synced", "Default.json");
        var link = Path.Combine(_folder, "Default.json");
        Directory.CreateDirectory(Path.Combine(_folder, "Synced"));
        File.WriteAllText(target, "old");

        try
        {
            File.CreateSymbolicLink(link, target);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            // Windows without developer mode / administrator rights
            Assert.Skip("Symbolic links can't be created.");
        }

        FileHelper.WriteAllTextAtomic(link, "new");

        Assert.NotNull(new FileInfo(link).LinkTarget);
        Assert.Equal("new", File.ReadAllText(target));
        Assert.False(File.Exists(target + ".tmp"));
    }

    [Fact]
    public void CopiesAFile()
    {
        var source = Path.Combine(_folder, "Settings.json");
        var destination = Path.Combine(_folder, "Copy", "Settings.json");
        File.WriteAllText(source, "settings");
        Directory.CreateDirectory(Path.Combine(_folder, "Copy"));

        FileHelper.CopyFileAtomic(source, destination);

        Assert.Equal("settings", File.ReadAllText(destination));
        Assert.Single(Directory.GetFiles(Path.Combine(_folder, "Copy")));
    }

    [Fact]
    public void CopyLeavesNoFileOnError()
    {
        var source = Path.Combine(_folder, "Settings.json");
        File.WriteAllText(source, "settings");

        // The destination exists as a folder: the temporary copy is written, renaming it fails
        var destination = Path.Combine(_folder, "Folder");
        Directory.CreateDirectory(destination);

        Assert.ThrowsAny<Exception>(() => FileHelper.CopyFileAtomic(source, destination));

        Assert.False(File.Exists(destination + ".tmp"));
        Assert.Single(Directory.GetFiles(_folder));
    }
}
