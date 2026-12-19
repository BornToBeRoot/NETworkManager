using System;

namespace NETworkManager.Settings;

/// <summary>
///     Backup of the settings file.
/// </summary>
/// <param name="FilePath">Path of the backup file.</param>
/// <param name="Timestamp">Time the backup was created (from the file name).</param>
/// <param name="Version">Version of the settings in the backup.</param>
public record SettingsBackupInfo(string FilePath, DateTime Timestamp, string Version);
