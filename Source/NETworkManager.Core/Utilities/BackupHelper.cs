using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using log4net;

namespace NETworkManager.Utilities;

/// <summary>
///     Creates timestamped backups of a file (<c>yyyyMMddHHmmss_&lt;file name&gt;</c>) and deletes the oldest ones (used
///     for the settings and the profiles).
/// </summary>
public static class BackupHelper
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(BackupHelper));

    /// <summary>
    ///     Creates a backup of the file in the backup folder (created if it does not exist).
    /// </summary>
    /// <param name="filePath">Path of the file to back up.</param>
    /// <param name="backupFolderPath">Folder of the backups.</param>
    /// <param name="backupFileName">File name of the backup.</param>
    public static void Backup(string filePath, string backupFolderPath, string backupFileName)
    {
        Directory.CreateDirectory(backupFolderPath);

        var backupFilePath = Path.Combine(backupFolderPath, backupFileName);

        File.Copy(filePath, backupFilePath, true);

        Log.Info($"Backup created: {backupFilePath}");
    }

    /// <summary>
    ///     Deletes the oldest backups of a file in the backup folder, so that only the most recent ones are kept.
    /// </summary>
    /// <param name="backupFolderPath">Folder of the backups.</param>
    /// <param name="fileName">Name of the file the backups were created of (backups with any extension count).</param>
    /// <param name="maxBackupFiles">Maximum number of backups to keep.</param>
    public static void CleanupBackups(string backupFolderPath, string fileName, int maxBackupFiles)
    {
        if (!Directory.Exists(backupFolderPath))
        {
            Log.Error($"Backup directory does not exist: {backupFolderPath}. Cannot cleanup old backups.");
            return;
        }

        var backupFilesToDelete = GetBackupsToDelete(Directory.GetFiles(backupFolderPath).Select(Path.GetFileName),
            fileName, maxBackupFiles);

        if (backupFilesToDelete.Count > 0)
            Log.Info($"Cleaning up old backup files for {fileName}... Keeping the most recent {maxBackupFiles}.");

        foreach (var backupFileName in backupFilesToDelete)
        {
            var backupFilePath = Path.Combine(backupFolderPath, backupFileName);

            File.Delete(backupFilePath);

            Log.Info($"Backup deleted: {backupFilePath}");
        }
    }

    /// <summary>
    ///     Gets the backups of a file that exceed the maximum number of backups (the oldest ones).
    /// </summary>
    /// <param name="fileNames">File names in the backup folder.</param>
    /// <param name="fileName">Name of the file the backups were created of (backups with any extension count, e.g.
    ///     <c>Default.json</c> and <c>Default.encrypted</c>).</param>
    /// <param name="maxBackupFiles">Maximum number of backups to keep.</param>
    /// <returns>File names of the backups to delete, oldest last.</returns>
    public static List<string> GetBackupsToDelete(IEnumerable<string> fileNames, string fileName, int maxBackupFiles)
    {
        return
        [
            .. fileNames
                .Where(name => IsBackupOf(name, fileName))
                .OrderByDescending(TimestampHelper.ExtractTimestampFromFilename)
                .Skip(maxBackupFiles)
        ];
    }

    /// <summary>
    ///     Copies the backups of a file into another backup folder (created if needed), e.g. into a new location of the
    ///     settings. Best effort: a backup that can't be copied is skipped (logged), an existing backup with the same name
    ///     is not overwritten.
    /// </summary>
    /// <param name="backupFolderPath">Folder of the backups.</param>
    /// <param name="destinationFolderPath">Folder the backups are copied to.</param>
    /// <param name="fileName">Name of the file the backups were created of (backups with any extension are copied).</param>
    /// <returns>Number of copied backups.</returns>
    public static int CopyBackups(string backupFolderPath, string destinationFolderPath, string fileName)
    {
        string[] backupFilePaths;

        try
        {
            if (!Directory.Exists(backupFolderPath))
                return 0;

            backupFilePaths =
                [.. Directory.GetFiles(backupFolderPath).Where(path => IsBackupOf(Path.GetFileName(path), fileName))];

            if (backupFilePaths.Length == 0)
                return 0;

            Directory.CreateDirectory(destinationFolderPath);
        }
        catch (Exception ex)
        {
            Log.Error($"Could not copy the backups of {fileName} to: {destinationFolderPath}", ex);
            return 0;
        }

        var copied = 0;

        foreach (var backupFilePath in backupFilePaths)
        {
            var destinationPath = Path.Combine(destinationFolderPath, Path.GetFileName(backupFilePath));

            try
            {
                if (File.Exists(destinationPath))
                    continue;

                // A partial copy would be listed as a backup
                FileHelper.CopyFileAtomic(backupFilePath, destinationPath);
                copied++;
            }
            catch (Exception ex)
            {
                Log.Error($"Could not copy the backup: {backupFilePath}", ex);
            }
        }

        Log.Info($"{copied} backups of {fileName} copied to: {destinationFolderPath}");

        return copied;
    }

    /// <summary>
    ///     Checks whether a file name is a backup of the file (<c>yyyyMMddHHmmss_&lt;file name&gt;</c>, any extension, e.g.
    ///     <c>Default.json</c> and <c>Default.encrypted</c>).
    /// </summary>
    /// <param name="name">File name in the backup folder.</param>
    /// <param name="fileName">Name of the file the backups were created of.</param>
    /// <returns><c>true</c> if it is a backup of the file.</returns>
    private static bool IsBackupOf(string name, string fileName)
    {
        return TimestampHelper.IsTimestampedFilename(name) && name[14] == '_' &&
               string.Equals(Path.GetFileNameWithoutExtension(name[15..]), Path.GetFileNameWithoutExtension(fileName),
                   StringComparison.OrdinalIgnoreCase);
    }
}
