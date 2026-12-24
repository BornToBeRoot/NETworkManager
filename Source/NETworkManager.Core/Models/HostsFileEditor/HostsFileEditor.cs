using log4net;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NETworkManager.Models.HostsFileEditor;

public static class HostsFileEditor
{
    #region Events

    public static event EventHandler HostsFileChanged;

    private static void OnHostsFileChanged()
    {
        Log.Debug("OnHostsFileChanged - Hosts file changed.");
        HostsFileChanged?.Invoke(null, EventArgs.Empty);
    }

    #endregion

    #region Variables

    private static readonly ILog Log = LogManager.GetLogger(typeof(HostsFileEditor));

    private static readonly FileSystemWatcher HostsFileWatcher;

    /// <summary>
    /// Path to the hosts folder.
    /// </summary>
    private static string HostsFolderPath => Path.Combine(Environment.SystemDirectory, "drivers", "etc");

    /// <summary>
    /// Path to the hosts file.
    /// </summary>
    public static string HostsFilePath => Path.Combine(HostsFolderPath, "hosts");

    /// <summary>
    /// Identifier for the hosts file backup.
    /// </summary>
    private static string HostsFileBackupIdentifier => "hosts_backup_NETworkManager";

    /// <summary>
    /// Number of backups to keep.
    /// </summary>
    private static int HostsFileBackupsToKeep => 5;

    #endregion

    #region Constructor

    static HostsFileEditor()
    {
        // Create a file system watcher to monitor changes to the hosts file
        try
        {
            Log.Debug("HostsFileEditor - Creating file system watcher for hosts file...");

            // Create the file system watcher
            HostsFileWatcher = new FileSystemWatcher();
            HostsFileWatcher.Path = Path.GetDirectoryName(HostsFilePath) ??
                                    throw new InvalidOperationException("Hosts file path is invalid.");
            HostsFileWatcher.Filter = Path.GetFileName(HostsFilePath) ??
                                      throw new InvalidOperationException("Hosts file name is invalid.");
            HostsFileWatcher.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName;

            // Maybe fired twice. This is a known bug/feature.
            // See: https://stackoverflow.com/questions/1764809/filesystemwatcher-changed-event-is-raised-twice
            HostsFileWatcher.Changed += (_, _) => OnHostsFileChanged();

            // Programs that replace the file (write a temporary file and rename it)
            HostsFileWatcher.Created += (_, _) => OnHostsFileChanged();
            HostsFileWatcher.Renamed += (_, _) => OnHostsFileChanged();

            // Enable the file system watcher
            HostsFileWatcher.EnableRaisingEvents = true;

            Log.Debug("HostsFileEditor - File system watcher for hosts file created.");
        }
        catch (Exception ex)
        {
            Log.Error("Failed to create file system watcher for hosts file.", ex);
        }
    }

    #endregion

    #region Methods

    /// <summary>
    /// Gets the entries from the hosts file asynchronously.
    /// </summary>
    /// <returns>All entries from the hosts file and the state of the file when it was read (see
    /// <see cref="GetFileState"/>).</returns>
    public static Task<(List<HostsFileEntry> Entries, (DateTime LastWriteTime, long Length) FileState)>
        GetHostsFileEntriesAsync()
    {
        return Task.Run(() =>
        {
            // Before reading, so a change while reading is detected
            var fileState = GetFileState();

            var (text, _) = HostsFileContent.Decode(File.ReadAllBytes(HostsFilePath));

            return (HostsFileContent.Parse(HostsFileContent.SplitLines(text)), fileState);
        });
    }

    /// <summary>
    /// Gets the last write time and size of the hosts file, to check if it was changed since it was loaded. The time alone
    /// is not enough, two writes right after each other can have the same one.
    /// </summary>
    /// <returns>State of the file, the default value if the file doesn't exist or on an error.</returns>
    public static (DateTime LastWriteTime, long Length) GetFileState()
    {
        try
        {
            var file = new FileInfo(HostsFilePath);

            return file.Exists ? (file.LastWriteTimeUtc, file.Length) : default;
        }
        catch (Exception ex)
        {
            Log.Error($"GetFileState - Failed to get the state of the hosts file: {HostsFilePath}", ex);
            return default;
        }
    }

    /// <summary>
    /// Enable multiple hosts file entries asynchronously.
    /// </summary>
    /// <param name="entries">Entries to enable.</param>
    /// <returns><see cref="HostsFileEntryModifyResult.Success"/> if entries were enabled successfully, otherwise an error result.</returns>
    public static Task<HostsFileEntryModifyResult> EnableEntriesAsync(IReadOnlyList<HostsFileEntry> entries)
    {
        return ChangeLinesAsync(lines => HostsFileContent.Modify(lines, entries,
            e => new HostsFileEntry(true, e.IPAddress, e.Hostname, e.Comment)));
    }

    /// <summary>
    /// Disable multiple hosts file entries asynchronously.
    /// </summary>
    /// <param name="entries">Entries to disable.</param>
    /// <returns><see cref="HostsFileEntryModifyResult.Success"/> if entries were disabled successfully, otherwise an error result.</returns>
    public static Task<HostsFileEntryModifyResult> DisableEntriesAsync(IReadOnlyList<HostsFileEntry> entries)
    {
        return ChangeLinesAsync(lines => HostsFileContent.Modify(lines, entries,
            e => new HostsFileEntry(false, e.IPAddress, e.Hostname, e.Comment)));
    }

    /// <summary>
    /// Edit the comment for multiple hosts file entries asynchronously.
    /// </summary>
    /// <param name="entries">Entries to update.</param>
    /// <param name="comment">The new comment to apply.</param>
    /// <returns><see cref="HostsFileEntryModifyResult.Success"/> if entries were edited successfully, otherwise an error result.</returns>
    public static Task<HostsFileEntryModifyResult> EditCommentAsync(IReadOnlyList<HostsFileEntry> entries, string comment)
    {
        return ChangeLinesAsync(lines => HostsFileContent.Modify(lines, entries,
            e => new HostsFileEntry(e.IsEnabled, e.IPAddress, e.Hostname, comment)));
    }

    /// <summary>
    /// Edit a hosts file entry asynchronously.
    /// </summary>
    /// <param name="entry">Entry to edit.</param>
    /// <param name="newEntry">New entry to replace the old one.</param>
    /// <returns><see cref="HostsFileEntryModifyResult.Success"/> if the entry was edited successfully, otherwise an error result.</returns>
    public static Task<HostsFileEntryModifyResult> EditEntryAsync(HostsFileEntry entry, HostsFileEntry newEntry)
    {
        return ChangeLinesAsync(lines => HostsFileContent.Modify(lines, [entry], _ => newEntry));
    }

    /// <summary>
    /// Add a hosts file entry asynchronously.
    /// </summary>
    /// <param name="entry">Entry to add.</param>
    /// <param name="insertAfter">Optional entry after which the new entry is inserted (e.g. the source entry
    /// when copying). If <see langword="null"/> or not found, the entry is added at the end of the hosts file.</param>
    /// <returns><see cref="HostsFileEntryModifyResult.Success"/> if the entry was added successfully, otherwise an error result.</returns>
    public static Task<HostsFileEntryModifyResult> AddEntryAsync(HostsFileEntry entry, HostsFileEntry insertAfter = null)
    {
        return ChangeLinesAsync(lines => HostsFileContent.Add(lines, entry, insertAfter));
    }

    /// <summary>
    /// Delete multiple hosts file entries asynchronously.
    /// </summary>
    /// <param name="entries">Entries to delete.</param>
    /// <returns><see cref="HostsFileEntryModifyResult.Success"/> if entries were deleted successfully, otherwise an error result.</returns>
    public static Task<HostsFileEntryModifyResult> DeleteEntriesAsync(IReadOnlyList<HostsFileEntry> entries)
    {
        return ChangeLinesAsync(lines => HostsFileContent.Delete(lines, entries));
    }

    /// <summary>
    /// Reads the hosts file, changes its lines and writes it (after a backup) if something was changed.
    /// </summary>
    /// <param name="change">Function that returns the new lines, <see langword="null"/> if an entry was not found.</param>
    private static Task<HostsFileEntryModifyResult> ChangeLinesAsync(Func<List<string>, List<string>> change)
    {
        return Task.Run(() => ChangeLines(change));
    }

    private static HostsFileEntryModifyResult ChangeLines(Func<List<string>, List<string>> change)
    {
        byte[] oldBytes;

        try
        {
            oldBytes = File.ReadAllBytes(HostsFilePath);
        }
        catch (Exception ex)
        {
            Log.Error($"ChangeLines - Failed to read hosts file: {HostsFilePath}", ex);
            return HostsFileEntryModifyResult.ReadError;
        }

        var (text, encoding) = HostsFileContent.Decode(oldBytes);
        var lines = HostsFileContent.SplitLines(text);
        var newLines = change(lines);

        if (newLines == null)
        {
            Log.Warn("ChangeLines - Entry not found in hosts file.");
            return HostsFileEntryModifyResult.NotFound;
        }

        if (newLines.SequenceEqual(lines))
        {
            Log.Debug("ChangeLines - No changes required.");
            return HostsFileEntryModifyResult.Success;
        }

        // Create a backup of the hosts file before making changes
        if (!CreateBackup())
            return HostsFileEntryModifyResult.BackupError;

        var newBytes = HostsFileContent.Encode(string.Concat(newLines.Select(x => x + Environment.NewLine)), encoding);

        try
        {
            Log.Debug($"ChangeLines - Writing changes to hosts file: {HostsFilePath}");

            // Not changed if this throws (e.g. in use by another program or read-only)
            using var stream = new FileStream(HostsFilePath, FileMode.Open, FileAccess.Write, FileShare.Read, 0);

            try
            {
                WriteContent(stream, newBytes);
            }
            catch
            {
                // Restore the old content (e.g. the disk is full). The file is still open, so changes of other programs
                // can't be overwritten.
                WriteContent(stream, oldBytes);
                throw;
            }
        }
        catch (Exception ex)
        {
            Log.Error($"ChangeLines - Failed to write changes to hosts file: {HostsFilePath}", ex);
            return HostsFileEntryModifyResult.WriteError;
        }

        return HostsFileEntryModifyResult.Success;
    }

    /// <summary>
    /// Replaces the content of the file.
    /// </summary>
    private static void WriteContent(FileStream stream, byte[] bytes)
    {
        stream.Position = 0;
        stream.Write(bytes);
        stream.SetLength(bytes.Length);
    }

    /// <summary>
    /// Create a daily backup of the hosts file (before making a change) and delete old ones.
    /// </summary>
    private static bool CreateBackup()
    {
        var backupPath = Path.Combine(HostsFolderPath, $"{HostsFileBackupIdentifier}_{DateTime.Now:yyyyMMdd}");

        try
        {
            if (File.Exists(backupPath))
                return true;

            Log.Debug($"CreateBackup - Creating new backup file: {backupPath}");
            File.Copy(HostsFilePath, backupPath);
        }
        catch (Exception ex)
        {
            Log.Error($"CreateBackup - Failed to create backup file: {backupPath}", ex);
            return false;
        }

        // The backup was created, an error while deleting old ones doesn't matter
        DeleteOldBackups();

        return true;
    }

    /// <summary>
    /// Deletes old backups (see <see cref="HostsFileBackupsToKeep"/>).
    /// </summary>
    private static void DeleteOldBackups()
    {
        List<string> filePaths;

        try
        {
            filePaths = HostsFileContent.GetBackupsToDelete(Directory.GetFiles(HostsFolderPath),
                HostsFileBackupIdentifier, HostsFileBackupsToKeep);
        }
        catch (Exception ex)
        {
            Log.Error($"DeleteOldBackups - Failed to get backup files: {HostsFolderPath}", ex);
            return;
        }

        foreach (var filePath in filePaths)
        {
            try
            {
                Log.Debug($"DeleteOldBackups - Deleting old backup file: {filePath}");
                File.Delete(filePath);
            }
            catch (Exception ex)
            {
                Log.Error($"DeleteOldBackups - Failed to delete old backup file: {filePath}", ex);
            }
        }
    }

    #endregion
}
