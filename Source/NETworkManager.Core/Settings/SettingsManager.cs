using log4net;
using NETworkManager.Utilities;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NETworkManager.Settings;

public static class SettingsManager
{
    #region Variables

    /// <summary>
    ///     Logger for logging.
    /// </summary>
    private static readonly ILog Log = LogManager.GetLogger(typeof(SettingsManager));

    /// <summary>
    ///     Settings directory name.
    /// </summary>
    private static string SettingsFolderName => "Settings";

    /// <summary>
    ///     Settings backups directory name.
    /// </summary>
    private static string BackupFolderName => "Backups";

    /// <summary>
    ///     Settings file name.
    /// </summary>
    private static string SettingsFileName => "Settings";

    /// <summary>
    ///     Settings file extension.
    /// </summary>
    private static string SettingsFileExtension => ".json";

    /// <summary>
    ///     Settings folder resolved when the settings were loaded (used for the whole session).
    /// </summary>
    private static string _settingsFolderLocation;

    /// <summary>
    ///     Settings that are currently loaded.
    /// </summary>
    public static SettingsInfo Current { get; private set; }

    /// <summary>
    ///     JSON serializer options for consistent serialization/deserialization.
    /// </summary>
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Converters = { new JsonStringEnumConverter() }
    };

    #endregion

    #region Settings location, default paths and file names

    /// <summary>
    ///     Method to get the path of the settings folder.
    ///     Priority:
    ///     1. Policy override (for IT administrators)
    ///     2. Custom user-configured path (not available in portable mode)
    ///     3. Portable (same directory as the application) or default location (Documents folder)
    /// </summary>
    /// <returns>Path to the settings folder.</returns>
    public static string GetSettingsFolderLocation()
    {
        return _settingsFolderLocation ?? ResolveSettingsFolderLocation();
    }

    /// <summary>
    ///     Resolves the path of the settings folder, see <see cref="GetSettingsFolderLocation" />.
    /// </summary>
    /// <returns>Path to the settings folder.</returns>
    private static string ResolveSettingsFolderLocation()
    {
        // 1. Policy override takes precedence (for IT administrators)
        if (!string.IsNullOrWhiteSpace(PolicyManager.Current?.Settings_FolderLocation))
        {
            var validatedPath = DirectoryHelper.ValidateFolderPath(
                PolicyManager.Current.Settings_FolderLocation,
                "Policy-provided",
                nameof(PolicyInfo.Settings_FolderLocation),
                "next priority");

            if (IsUsableSettingsFolder(validatedPath))
                return validatedPath;
        }

        // 2. Custom user-configured path (not available in portable mode)
        if (!ConfigurationManager.Current.IsPortable &&
            !string.IsNullOrWhiteSpace(LocalSettingsManager.Current?.Settings_FolderLocation))
        {
            var validatedPath = DirectoryHelper.ValidateFolderPath(
                LocalSettingsManager.Current.Settings_FolderLocation,
                "Custom",
                nameof(LocalSettingsInfo.Settings_FolderLocation),
                "default location");

            if (IsUsableSettingsFolder(validatedPath))
                return validatedPath;
        }

        // 3. Fall back to portable or default location
        if (ConfigurationManager.Current.IsPortable)
            return GetPortableSettingsFolderLocation();
        else
            return GetDefaultSettingsFolderLocation();
    }

    /// <summary>
    ///     Checks whether a validated policy / custom path can be used for the settings: it's not the folder of the local
    ///     settings and its drive or network share is available (otherwise creating the folder fails at every start).
    /// </summary>
    /// <param name="path">Validated full path of the folder or <c>null</c>.</param>
    /// <returns><c>true</c> if the folder can be used.</returns>
    private static bool IsUsableSettingsFolder(string path)
    {
        if (path == null || IsLocalSettingsFolder(path))
            return false;

        if (Directory.Exists(Path.GetPathRoot(path)))
            return true;

        Log.Error($"The drive or network share of the settings folder is not available: {path}. Falling back to the next location.");

        return false;
    }

    /// <summary>
    ///     Checks whether the path is the folder of the local settings (<see cref="LocalSettingsManager" />), which can't
    ///     be used for the settings: both files are named Settings.json.
    /// </summary>
    /// <param name="path">Path of a folder (environment variables are expanded).</param>
    /// <returns><c>true</c> if the path is the folder of the local settings.</returns>
    public static bool IsLocalSettingsFolder(string path)
    {
        try
        {
            var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Environment.ExpandEnvironmentVariables(path)));

            var localSettingsFolder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(LocalSettingsManager.GetSettingsFolderLocation()));

            if (!string.Equals(fullPath, localSettingsFolder, StringComparison.OrdinalIgnoreCase))
                return false;

            Log.Warn($"The folder of the local settings can't be used for the settings: {path}");

            return true;
        }
        catch (Exception)
        {
            // Not a valid path, checked by the validation of the path
            return false;
        }
    }

    /// <summary>
    ///     Method to get the default settings folder location in the user's Documents directory.
    /// </summary>
    /// <returns>Path to the default settings folder location.</returns>
    public static string GetDefaultSettingsFolderLocation()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            AssemblyManager.Current.Name, SettingsFolderName);
    }

    /// <summary>
    ///     Method to get the portable settings folder location (in the same directory as the application).
    /// </summary>  
    /// <returns>Path to the portable settings folder location.</returns>
    public static string GetPortableSettingsFolderLocation()
    {
        return Path.Combine(AssemblyManager.Current.Location, SettingsFolderName);
    }

    /// <summary>
    ///     Method to get the path of the settings backup folder.
    /// </summary>
    /// <returns>Path to the settings backup folder.</returns>
    public static string GetSettingsBackupFolderLocation()
    {
        return Path.Combine(GetSettingsFolderLocation(), BackupFolderName);
    }

    /// <summary>
    ///     Method to get the settings file name.
    /// </summary>
    /// <returns>Settings file name.</returns>
    public static string GetSettingsFileName()
    {
        return $"{SettingsFileName}{SettingsFileExtension}";
    }

    /// <summary>
    ///     Method to get the settings file path.
    /// </summary>
    /// <returns>Settings file path.</returns>
    public static string GetSettingsFilePath()
    {
        return Path.Combine(GetSettingsFolderLocation(), GetSettingsFileName());
    }
    #endregion

    #region Initialize, load and save

    /// <summary>
    ///     Initialize new settings (<see cref="SettingsInfo" />) and save them (to a file). The location of the profiles
    ///     is kept from the current settings: profiles are not reset.
    /// </summary>
    public static void Initialize()
    {
        Log.Info("Initializing new settings.");

        Current = new SettingsInfo
        {
            Version = AssemblyManager.Current.Version.ToString(),
            Profiles_FolderLocation = Current?.Profiles_FolderLocation
        };

        Save();
    }

    /// <summary>
    ///     Method to load the settings (from a file). A file that can't be read (e.g. locked by another program) throws:
    ///     the settings are not reset.
    /// </summary>
    public static void Load()
    {
        // Resolve the folder once for the session: if a network share becomes available (or unavailable) later, the
        // settings are still saved where they were loaded from
        _settingsFolderLocation = null;
        _settingsFolderLocation = ResolveSettingsFolderLocation();

        var filePath = GetSettingsFilePath();

        // Check if the settings file exists
        if (File.Exists(filePath))
        {
            Log.Info($"Loading settings from: {filePath}");

            var jsonString = File.ReadAllText(filePath);

            try
            {
                Current = Deserialize(jsonString);

                Log.Info("Settings loaded successfully.");

                // Reset change tracking
                Current.SettingsChanged = false;

                return;
            }
            catch (Exception ex)
            {
                Log.Error($"Failed to load settings from: {filePath}", ex);

                // Move the file instead of copying it, otherwise the next daily backup copies it into the backups (as the
                // newest backup) and the rotation deletes the oldest good one
                var corruptedFilePath = Path.Combine(GetSettingsFolderLocation(),
                    $"{TimestampHelper.GetTimestamp()}_corrupted_{GetSettingsFileName()}");

                File.Move(filePath, corruptedFilePath, true);

                Log.Info($"Settings file moved to: {corruptedFilePath}");

                if (RestoreNewestBackup())
                    return;

                ConfigurationManager.Current.ShowSettingsResetNoteOnStartup = true;
            }
        }

        // Initialize new settings if file does not exist or loading failed
        Initialize();
    }

    /// <summary>
    ///     Restores the newest backup that can be read (and used by this version) as current settings and saves them.
    /// </summary>
    /// <returns><c>true</c> if a backup was restored.</returns>
    private static bool RestoreNewestBackup()
    {
        foreach (var backup in GetBackups())
        {
            try
            {
                Current = Deserialize(File.ReadAllText(backup.FilePath));
            }
            catch (Exception ex)
            {
                Log.Warn($"Could not restore the settings from the backup: {backup.FilePath}", ex);
                continue;
            }

            Log.Info($"Settings restored from the backup: {backup.FilePath}");

            ConfigurationManager.Current.SettingsRestoredFromBackup = backup.Timestamp;

            Save();

            return true;
        }

        return false;
    }

    /// <summary>
    ///     Method to deserialize the settings from the content of a JSON file.
    /// </summary>
    /// <param name="jsonString">Content of the settings file.</param>
    /// <returns>Settings as <see cref="SettingsInfo" />.</returns>
    private static SettingsInfo Deserialize(string jsonString)
    {
        return JsonSerializer.Deserialize<SettingsInfo>(jsonString, JsonOptions) ??
               throw new JsonException("The settings file contains no settings (null).");
    }

    /// <summary>
    ///     Method to save the currently loaded settings (to a file).
    /// </summary>
    public static void Save()
    {
        // Create the directory if it does not exist
        Directory.CreateDirectory(GetSettingsFolderLocation());

        // Create backup before modifying (a failing backup doesn't prevent saving the settings)
        try
        {
            CreateDailyBackupIfNeeded();
        }
        catch (Exception ex)
        {
            Log.Error("Could not create the daily backup of the settings.", ex);
        }

        // Options of the host histories only for hosts that are still in the history (an entry can be removed from the
        // history list, or the number of stored entries reduced, without a new start)
        HostHistoryOptions.Prune(Current.PingMonitor_HostHistoryOptions, Current.PingMonitor_HostHistory);
        HostHistoryOptions.Prune(Current.PortScanner_HostHistoryOptions, Current.PortScanner_HostHistory);
        HostHistoryOptions.Prune(Current.Traceroute_HostHistoryOptions, Current.Traceroute_HostHistory);
        HostHistoryOptions.Prune(Current.DNSLookup_HostHistoryOptions, Current.DNSLookup_HostHistory);

        // Serialize to file
        var filePath = GetSettingsFilePath();

        var jsonString = JsonSerializer.Serialize(Current, JsonOptions);

        FileHelper.WriteAllTextAtomic(filePath, jsonString);

        Log.Info($"Settings saved to {filePath}");

        // Reset change tracking
        Current.SettingsChanged = false;
    }
    #endregion

    #region Backup
    /// <summary>
    /// Creates a backup of the settings file if a backup has not already been created for the current day.
    /// </summary>
    /// <remarks>This method checks whether a backup for the current date exists and, if not, creates a new
    /// backup of the settings file. It also removes old backups according to the configured maximum number of backups.
    /// If the settings file does not exist, no backup is created and a warning is logged. This method is intended to be
    /// called as part of a daily maintenance routine.</remarks>
    private static void CreateDailyBackupIfNeeded()
    {
        // Skip if daily backups are disabled
        if (!Current.Settings_IsDailyBackupEnabled)
        {
            Log.Info("Daily backups are disabled. Skipping backup creation...");
            return;
        }

        // Skip if settings file doesn't exist yet
        if (!File.Exists(GetSettingsFilePath()))
        {
            Log.Warn("Settings file does not exist yet. Skipping backup creation...");
            return;
        }

        // Create backup if needed
        var currentDate = DateTime.Now.Date;
        var lastBackupDate = Current.LastBackup.Date;

        if (lastBackupDate < currentDate)
        {
            Log.Info("Creating daily backup of settings...");

            // Create backup
            Backup(GetSettingsFilePath(),
                GetSettingsBackupFolderLocation(),
                TimestampHelper.GetTimestampFilename(GetSettingsFileName()));

            // Cleanup old backups
            CleanupBackups(GetSettingsBackupFolderLocation(),
                GetSettingsFileName(),
                Current.Settings_MaximumNumberOfBackups);

            Current.LastBackup = currentDate;
        }
    }

    /// <summary>
    /// Deletes older backup files in the specified folder to ensure that only the most recent backups, up to the
    /// specified maximum, are retained.
    /// </summary>
    /// <remarks>This method removes the oldest backup files first, keeping only the most recent backups as
    /// determined by the timestamp in the filename. It is intended to prevent excessive accumulation of backup files and manage
    /// disk space usage.</remarks>
    /// <param name="backupFolderPath">The full path to the directory containing the backup files to be managed. Cannot be null or empty.</param>
    /// <param name="settingsFileName">The file name pattern used to identify backup files for cleanup.</param>
    /// <param name="maxBackupFiles">The maximum number of backup files to retain. Must be greater than zero.</param>
    private static void CleanupBackups(string backupFolderPath, string settingsFileName, int maxBackupFiles)
    {
        // Extract settings name without extension to match all backup files regardless of extension
        // (e.g., "Settings" matches "2025-01-19_Settings.json", "2025-01-19_Settings.xml")
        var settingsNameWithoutExtension = Path.GetFileNameWithoutExtension(settingsFileName);

        // Get all backup files for settings (any extension) sorted by timestamp (newest first)
        var backupFiles = Directory.GetFiles(backupFolderPath)
            .Where(f =>
            {
                var fileName = Path.GetFileName(f);

                // Check if it's a timestamped backup and contains the settings name
                return TimestampHelper.IsTimestampedFilename(fileName) &&
                       fileName.Contains($"_{settingsNameWithoutExtension}.");
            })
            .OrderByDescending(f => TimestampHelper.ExtractTimestampFromFilename(Path.GetFileName(f)))
            .ToList();

        if (backupFiles.Count > maxBackupFiles)
            Log.Info($"Cleaning up old backup files for {settingsNameWithoutExtension}... Found {backupFiles.Count} backups, keeping the most recent {maxBackupFiles}.");

        // Delete oldest backups until the maximum number is reached
        while (backupFiles.Count > maxBackupFiles)
        {
            var fileToDelete = backupFiles.Last();

            File.Delete(fileToDelete);

            backupFiles.RemoveAt(backupFiles.Count - 1);

            Log.Info($"Backup deleted: {fileToDelete}");
        }
    }

    /// <summary>
    /// Creates a backup of the specified settings file in the given backup folder with the provided backup file name.
    /// </summary>
    /// <param name="filePath">The full path to the settings file to back up. Cannot be null or empty.</param>
    /// <param name="backupFolderPath">The directory path where the backup file will be stored. If the directory does not exist, it will be created.</param>
    /// <param name="backupFileName">The name to use for the backup file within the backup folder. Cannot be null or empty.</param>
    private static void Backup(string filePath, string backupFolderPath, string backupFileName)
    {
        // Create the backup directory if it does not exist
        Directory.CreateDirectory(backupFolderPath);

        // Create the backup file path
        var backupFilePath = Path.Combine(backupFolderPath, backupFileName);

        // Copy the current settings file to the backup location
        File.Copy(filePath, backupFilePath, true);

        Log.Info($"Backup created: {backupFilePath}");
    }

    /// <summary>
    ///     Copies the settings file into a new location of the settings, unless it already contains a settings file (which
    ///     is used after the restart).
    /// </summary>
    /// <param name="folderLocation">New location of the settings (environment variables are expanded).</param>
    public static void CopySettingsFileTo(string folderLocation)
    {
        var folder = Path.GetFullPath(Environment.ExpandEnvironmentVariables(folderLocation));
        var filePath = Path.Combine(folder, GetSettingsFileName());

        if (File.Exists(filePath))
        {
            Log.Info($"The new location already contains settings, they are used: {filePath}");
            return;
        }

        Directory.CreateDirectory(folder);

        File.Copy(GetSettingsFilePath(), filePath);

        Log.Info($"Settings copied to: {filePath}");
    }

    /// <summary>
    ///     Creates a backup of the current settings (saved first, the file can be some minutes old). It counts towards the
    ///     maximum number of backups like the daily backups.
    /// </summary>
    public static void CreateBackup()
    {
        Save();

        Backup(GetSettingsFilePath(),
            GetSettingsBackupFolderLocation(),
            TimestampHelper.GetTimestampFilename(GetSettingsFileName()));

        CleanupBackups(GetSettingsBackupFolderLocation(),
            GetSettingsFileName(),
            Current.Settings_MaximumNumberOfBackups);
    }

    /// <summary>
    ///     Replaces the current settings with a backup and saves them. A backup of the current settings is created first,
    ///     the location of the profiles is kept. The application must be restarted afterwards.
    /// </summary>
    /// <param name="backupFilePath">Path of the backup file.</param>
    public static void Restore(string backupFilePath)
    {
        // Read the backup first: nothing is changed if it can't be read (and the rotation can't delete it)
        var settings = Deserialize(File.ReadAllText(backupFilePath));

        CreateBackup();

        settings.Profiles_FolderLocation = Current.Profiles_FolderLocation;

        // Otherwise the next save creates another daily backup of the same settings
        settings.LastBackup = Current.LastBackup;

        Current = settings;

        Save();

        Log.Info($"Settings restored from the backup: {backupFilePath}");
    }

    /// <summary>
    ///     Gets the backups of the settings that can be restored with this version, newest first.
    /// </summary>
    /// <returns>Backups that can be restored.</returns>
    public static List<SettingsBackupInfo> GetBackups()
    {
        return GetBackups(GetSettingsBackupFolderLocation(), AssemblyManager.Current.Version);
    }

    /// <summary>
    ///     Gets the backups (<c>&lt;timestamp&gt;_Settings.json</c>) in the folder that can be restored with the version
    ///     of the application (see <see cref="IsRestorable" />), newest first.
    /// </summary>
    /// <param name="backupFolderPath">Folder with the backups.</param>
    /// <param name="applicationVersion">Version of the application.</param>
    /// <returns>Backups that can be restored.</returns>
    public static List<SettingsBackupInfo> GetBackups(string backupFolderPath, Version applicationVersion)
    {
        if (!Directory.Exists(backupFolderPath))
            return [];

        return
        [
            .. Directory.GetFiles(backupFolderPath)
                .Select(filePath => (FilePath: filePath, FileName: Path.GetFileName(filePath)))
                .Where(file => TimestampHelper.IsTimestampedFilename(file.FileName) &&
                               file.FileName[14..] == $"_{GetSettingsFileName()}")
                .Select(file => new SettingsBackupInfo(file.FilePath,
                    TimestampHelper.ExtractTimestampFromFilename(file.FileName), ReadVersion(file.FilePath)))
                .Where(backup => IsRestorable(backup.Version, applicationVersion))
                .OrderByDescending(backup => backup.Timestamp)
        ];
    }

    /// <summary>
    ///     Checks whether settings of the given version can be restored: they can be upgraded (see
    ///     <see cref="IsUpgradeable" />) and are not newer than the application (they could contain values this version
    ///     can't read).
    /// </summary>
    /// <param name="version">Version of the settings.</param>
    /// <param name="applicationVersion">Version of the application.</param>
    /// <returns><c>true</c> if the settings can be restored.</returns>
    public static bool IsRestorable(string version, Version applicationVersion)
    {
        return IsUpgradeable(version) && Version.Parse(version) <= applicationVersion;
    }

    /// <summary>
    ///     Reads only the version of a settings file.
    /// </summary>
    /// <param name="filePath">Path of the settings file.</param>
    /// <returns>Version of the settings, <c>null</c> if the file can't be read.</returns>
    private static string ReadVersion(string filePath)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(filePath));

            return document.RootElement.ValueKind == JsonValueKind.Object &&
                   document.RootElement.TryGetProperty(nameof(SettingsInfo.Version), out var version) &&
                   version.ValueKind == JsonValueKind.String
                ? version.GetString()
                : null;
        }
        catch (Exception ex)
        {
            Log.Warn($"Could not read the version of the settings file: {filePath}", ex);

            return null;
        }
    }

    #endregion

    #region Upgrade

    /// <summary>
    ///     Last required release: the upgrade steps up to this version are removed, settings of older versions can't be
    ///     upgraded (they have to be started with this version once).
    /// </summary>
    public static Version MinimumVersion { get; } = new(2026, 12, 18, 0);

    /// <summary>
    ///     Checks whether settings of the given version can be upgraded (or are up to date): the version is valid and not
    ///     older than <see cref="MinimumVersion" />.
    /// </summary>
    /// <param name="version">Version of the settings (<see cref="SettingsInfo.Version" />).</param>
    /// <returns><c>true</c> if the settings can be used.</returns>
    public static bool IsUpgradeable(string version)
    {
        return Version.TryParse(version, out var parsedVersion) && parsedVersion >= MinimumVersion;
    }

    /// <summary>
    ///     Method to upgrade the settings.
    /// </summary>
    /// <param name="fromVersion">Previous used version.</param>
    /// <param name="toVersion">Target version.</param>
    public static void Upgrade(Version fromVersion, Version toVersion)
    {
        Log.Info($"Start settings upgrade from {fromVersion} to {toVersion}...");

        // Create backup (a failing backup doesn't prevent the upgrade)
        try
        {
            Backup(GetSettingsFilePath(),
                GetSettingsBackupFolderLocation(),
                TimestampHelper.GetTimestampFilename(GetSettingsFileName()));

            // Cleanup old backups (also if daily backups are disabled, otherwise every update adds one)
            CleanupBackups(GetSettingsBackupFolderLocation(),
                GetSettingsFileName(),
                Current.Settings_MaximumNumberOfBackups);
        }
        catch (Exception ex)
        {
            Log.Error("Could not create a backup of the settings before the upgrade.", ex);
        }

        // Latest
        if (fromVersion < toVersion)
            UpgradeToLatest(toVersion);

        // Update to the latest version and save
        Current.UpgradeDialog_Show = true;
        Current.Version = toVersion.ToString();

        Save();

        Log.Info("Settings upgrade finished!");
    }

    /// <summary>
    ///     Method to apply changes for the latest version. Runs with every update until the next release: move its blocks
    ///     into a dated method UpgradeTo_<version> at the release (otherwise e.g. deleted default entries come back with
    ///     every update). Settings older than <see cref="MinimumVersion" /> are not upgraded.
    /// </summary>
    /// <param name="version">Latest version.</param>
    private static void UpgradeToLatest(Version version)
    {
        Log.Info($"Apply upgrade to {version}...");
    }
    #endregion
}
