using System;
using System.IO;
using System.Text;

namespace NETworkManager.Utilities;

/// <summary>
///     Methods to write files.
/// </summary>
public static class FileHelper
{
    /// <summary>
    ///     Writes the text (UTF-8 without BOM, like <see cref="File.WriteAllText(string, string)" />) to the file, see
    ///     <see cref="WriteAllBytesAtomic" />.
    /// </summary>
    /// <param name="path">Path of the file.</param>
    /// <param name="content">Text to write.</param>
    public static void WriteAllTextAtomic(string path, string content)
    {
        WriteAllBytesAtomic(path, Encoding.UTF8.GetBytes(content));
    }

    /// <summary>
    ///     Copies a file to a temporary file next to the destination first and then renames it: a copy that fails half way
    ///     (e.g. disk full, network share lost) leaves no incomplete file behind.
    /// </summary>
    /// <param name="sourcePath">Path of the file to copy.</param>
    /// <param name="destinationPath">Path of the copy (must not exist).</param>
    public static void CopyFileAtomic(string sourcePath, string destinationPath)
    {
        var tempPath = destinationPath + ".tmp";

        try
        {
            File.Copy(sourcePath, tempPath, true);
            File.Move(tempPath, destinationPath);
        }
        catch
        {
            try
            {
                File.Delete(tempPath);
            }
            catch (Exception)
            {
                // Ignore, the original exception is more relevant
            }

            throw;
        }
    }

    /// <summary>
    ///     Writes the content to a temporary file next to the file first and then replaces the file with it. The file is
    ///     never left half written, e.g. when the application is terminated or the power fails while writing. A symbolic
    ///     link is kept, its target is replaced (a hard link is replaced by a file).
    /// </summary>
    /// <param name="path">Path of the file.</param>
    /// <param name="content">Content to write.</param>
    public static void WriteAllBytesAtomic(string path, byte[] content)
    {
        // Replace the target of a symbolic link (e.g. into a synced folder), not the link itself
        if (File.Exists(path))
            path = File.ResolveLinkTarget(path, true)?.FullName ?? path;

        var tempPath = path + ".tmp";

        try
        {
            using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(content);

                // On the disk before the file is replaced
                stream.Flush(true);
            }

            File.Move(tempPath, path, true);
        }
        catch
        {
            // Don't leave the temporary file behind, the file itself is unchanged
            try
            {
                File.Delete(tempPath);
            }
            catch (Exception)
            {
                // Ignore, the original exception is more relevant
            }

            throw;
        }
    }
}
