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
        var nameWithoutExtension = Path.GetFileNameWithoutExtension(fileName);

        return
        [
            .. fileNames
                .Where(name => TimestampHelper.IsTimestampedFilename(name) && name[14] == '_' &&
                               string.Equals(Path.GetFileNameWithoutExtension(name[15..]), nameWithoutExtension,
                                   StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(TimestampHelper.ExtractTimestampFromFilename)
                .Skip(maxBackupFiles)
        ];
    }
}
