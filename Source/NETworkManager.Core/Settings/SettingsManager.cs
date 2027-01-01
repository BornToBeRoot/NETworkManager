using log4net;
using NETworkManager.Models;
using NETworkManager.Models.Network;
using NETworkManager.Models.Terminal;
using NETworkManager.Utilities;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Xml.Linq;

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
    ///     Checks whether a validated policy / custom path can be used for the settings: its drive or network share is
    ///     available (otherwise creating the folder fails at every start).
    /// </summary>
    /// <param name="path">Validated full path of the folder or <c>null</c>.</param>
    /// <returns><c>true</c> if the folder can be used.</returns>
    private static bool IsUsableSettingsFolder(string path)
    {
        if (path == null)
            return false;

        if (Directory.Exists(Path.GetPathRoot(path)))
            return true;

        Log.Error($"The drive or network share of the settings folder is not available: {path}. Falling back to the next location.");

        // Otherwise the settings of the next location (maybe new ones) are used without a message
        ConfigurationManager.Current.UnavailableSettingsFolderLocation ??= path;

        return false;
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
    ///     and the maximum numbers of backups are kept from the current settings: profiles and backups are not deleted.
    /// </summary>
    public static void Initialize()
    {
        Log.Info("Initializing new settings.");

        var settings = new SettingsInfo
        {
            Version = AssemblyManager.Current.Version.ToString(),
            // No daily backup of the file on the first save: there is none (first start, damaged file moved) or the
            // reset has just created one
            LastBackup = DateTime.Now.Date
        };

        if (Current != null)
            CopySettingsKeptByReset(Current, settings);

        Current = settings;

        SetDefaultLists(Current);

        Save();
    }

    /// <summary>
    ///     Copies the settings that a reset or restore keeps: the location of the profiles and the maximum numbers of
    ///     backups (otherwise the next cleanup deletes the settings / profile backups over the default or older number).
    /// </summary>
    /// <param name="source">Current settings.</param>
    /// <param name="target">New or restored settings.</param>
    private static void CopySettingsKeptByReset(SettingsInfo source, SettingsInfo target)
    {
        target.Profiles_FolderLocation = source.Profiles_FolderLocation;
        target.Settings_MaximumNumberOfBackups = source.Settings_MaximumNumberOfBackups;
        target.Profiles_MaximumNumberOfBackups = source.Profiles_MaximumNumberOfBackups;
    }

    /// <summary>
    ///     Resets the settings: creates a backup of the settings file and initializes new settings (the location of the
    ///     profiles is kept).
    /// </summary>
    public static void Reset()
    {
        var filePath = GetSettingsFilePath();

        if (File.Exists(filePath))
            BackupHelper.Backup(filePath, GetSettingsBackupFolderLocation(), GetNewBackupFileName());

        // The notes of the start (restored from a backup / reset) don't apply any more
        ConfigurationManager.Current.SettingsRestoredFromBackup = null;
        ConfigurationManager.Current.ShowSettingsResetNoteOnStartup = false;

        var previousSettings = Current;

        try
        {
            Initialize();
        }
        catch
        {
            // Not saved (e.g. the file is locked): keep the current settings, otherwise they are replaced when the
            // application is closed
            Current = previousSettings;
            throw;
        }
    }

    /// <summary>
    ///     Sets the default lists of new settings (applications, port profiles, DNS servers, ...). Entries with an ID are
    ///     created once here, not in the property initializers (new IDs on every start would break references).
    /// </summary>
    /// <param name="settings">New settings.</param>
    public static void SetDefaultLists(SettingsInfo settings)
    {
        settings.General_ApplicationList = [.. ApplicationManager.GetDefaultList()];
        settings.IPScanner_CustomCommands = [.. IPScannerCustomCommand.GetDefaultList()];
        settings.PortScanner_PortProfiles = [.. PortProfile.GetDefaultList()];
        settings.PingMonitor_PortProfiles = [.. PingMonitorPortProfile.GetDefaultList()];
        settings.MDNSDiscovery_ServiceTypeProfiles = [.. MDNSServiceTypeProfile.GetDefaultList()];
        settings.DNSLookup_DNSServers = [.. DNSServer.GetDefaultList()];
        settings.SNMP_OidProfiles = [.. SNMPOIDProfile.GetDefaultList()];
        settings.SNTPLookup_SNTPServers = [.. SNTPServer.GetDefaultList()];
        settings.Terminal_Consoles = [.. ConsoleManager.CreateInitialList(ConsoleManager.Detect())];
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
            catch (Exception ex) when (IsFromVersionBeforeMinimum(jsonString))
            {
                // Settings older than the required release can contain values that were removed since (e.g. names of
                // tools): they are not damaged, the version check asks to reset them (or to close the application)
                Log.Warn($"Settings from a version older than {MinimumVersion} can't be loaded: {filePath}", ex);

                Current = ReadSettingsKeptByReset(jsonString);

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

                try
                {
                    if (RestoreNewestBackup())
                        return;

                    ConfigurationManager.Current.ShowSettingsResetNoteOnStartup = true;

                    Initialize();

                    return;
                }
                catch
                {
                    // Not saved (e.g. disk full): put the damaged file back, the next start tries again. Otherwise it
                    // finds no settings file and initializes new settings without a note (the backups aren't used).
                    try
                    {
                        File.Move(corruptedFilePath, filePath);
                    }
                    catch (Exception moveException)
                    {
                        Log.Error($"Could not move the damaged settings file back: {corruptedFilePath}", moveException);
                    }

                    throw;
                }
            }
        }
        // Settings of a version before 2026.2.22.0 (XML) are not converted any more: the version check asks to reset them
        // (or to close the application) like other settings older than the required release
        // TODO (2028): Remove with ReadLegacySettings (XML settings of a version before 2026.2.22.0)
        else if (File.Exists(GetLegacySettingsFilePath()) &&
                 ReadLegacySettings(GetLegacySettingsFilePath()) is { } legacySettings)
        {
            Log.Warn($"Settings of an old version (XML) can't be loaded: {GetLegacySettingsFilePath()}");

            Current = legacySettings;

            return;
        }

        // Initialize new settings if the file does not exist
        Initialize();
    }

    /// <summary>
    ///     Gets the path of the settings file of versions before 2026.2.22.0 (XML).
    /// </summary>
    /// <returns>Path of the legacy settings file.</returns>
    // TODO (2028): Remove with ReadLegacySettings (XML settings of a version before 2026.2.22.0)
    private static string GetLegacySettingsFilePath()
    {
        return Path.Combine(GetSettingsFolderLocation(), $"{SettingsFileName}.xml");
    }

    /// <summary>
    ///     Reads only the version and the settings that are kept by a reset (location of the profiles, maximum numbers of
    ///     backups) of a settings file of a version before 2026.2.22.0 (XML), which can't be upgraded any more.
    /// </summary>
    /// <param name="filePath">Path of the XML settings file.</param>
    /// <returns>Settings with the version and the location of the profiles, <c>null</c> if the file can't be read.</returns>
    // TODO (2028): Remove the reading of XML settings (a version before 2026.2.22.0): this method,
    // GetLegacySettingsFilePath, their use in Load and LoadForReset, "using System.Xml.Linq" and the ReadLegacySettings
    // tests. Settings that old are then initialized as new settings (no question to reset them, a custom location of
    // the profiles is not kept).
    public static SettingsInfo ReadLegacySettings(string filePath)
    {
        try
        {
            var root = XDocument.Load(filePath).Root;
            var version = root?.Element(nameof(SettingsInfo.Version))?.Value;

            if (!Version.TryParse(version, out _))
                return null;

            var settings = new SettingsInfo
            {
                Version = version,
                Profiles_FolderLocation = root.Element(nameof(SettingsInfo.Profiles_FolderLocation))?.Value
            };

            if (int.TryParse(root.Element(nameof(SettingsInfo.Settings_MaximumNumberOfBackups))?.Value,
                    out var settingsBackups))
                settings.Settings_MaximumNumberOfBackups = settingsBackups;

            if (int.TryParse(root.Element(nameof(SettingsInfo.Profiles_MaximumNumberOfBackups))?.Value,
                    out var profilesBackups))
                settings.Profiles_MaximumNumberOfBackups = profilesBackups;

            return settings;
        }
        catch (Exception ex)
        {
            Log.Warn($"Could not read the legacy settings file: {filePath}", ex);

            return null;
        }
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
    ///     Method to serialize the settings to the content of a JSON file.
    /// </summary>
    /// <param name="settings">Settings to serialize.</param>
    /// <returns>Content of the settings file.</returns>
    public static string Serialize(SettingsInfo settings)
    {
        return JsonSerializer.Serialize(settings, JsonOptions);
    }

    /// <summary>
    ///     Loads the settings before they are reset with <c>--reset-settings</c> (after the single instance check): only
    ///     the location of the profiles is kept, a settings file that can't be read is ignored.
    /// </summary>
    public static void LoadForReset()
    {
        _settingsFolderLocation = null;
        _settingsFolderLocation = ResolveSettingsFolderLocation();

        SettingsInfo settings = null;

        try
        {
            if (File.Exists(GetSettingsFilePath()))
                settings = ReadSettingsKeptByReset(File.ReadAllText(GetSettingsFilePath()));
            // TODO (2028): Remove with ReadLegacySettings (XML settings of a version before 2026.2.22.0)
            else if (File.Exists(GetLegacySettingsFilePath()))
                settings = ReadLegacySettings(GetLegacySettingsFilePath());
        }
        catch (Exception ex)
        {
            Log.Warn("Could not read the settings that are kept before the reset.", ex);
        }

        Current = settings ?? new SettingsInfo();

        // Not checked / upgraded, they are reset after the single instance check
        Current.Version = AssemblyManager.Current.Version.ToString();
    }

    /// <summary>
    ///     Reads only the version and the settings that are kept by a reset (location of the profiles, maximum numbers of
    ///     backups) from the content of a settings file, e.g. of an old version that can't be deserialized.
    /// </summary>
    /// <param name="jsonString">Content of the settings file.</param>
    /// <returns>Settings with the values that could be read, the others are the defaults.</returns>
    public static SettingsInfo ReadSettingsKeptByReset(string jsonString)
    {
        var settings = new SettingsInfo
        {
            Version = GetVersion(jsonString),
            Profiles_FolderLocation = GetStringValue(jsonString, nameof(SettingsInfo.Profiles_FolderLocation))
        };

        if (GetIntValue(jsonString, nameof(SettingsInfo.Settings_MaximumNumberOfBackups)) is { } settingsBackups)
            settings.Settings_MaximumNumberOfBackups = settingsBackups;

        if (GetIntValue(jsonString, nameof(SettingsInfo.Profiles_MaximumNumberOfBackups)) is { } profilesBackups)
            settings.Profiles_MaximumNumberOfBackups = profilesBackups;

        return settings;
    }

    /// <summary>
    ///     Method to deserialize the settings from the content of a JSON file.
    /// </summary>
    /// <param name="jsonString">Content of the settings file.</param>
    /// <returns>Settings as <see cref="SettingsInfo" />.</returns>
    /// <exception cref="JsonException">The content is not valid or has no valid version (treated as damaged).</exception>
    public static SettingsInfo Deserialize(string jsonString)
    {
        // TODO (2028): Remove with PowerShellRename (files of a version up to 2026.12.18.1)
        jsonString = PowerShellRename.UpgradeJson(jsonString);

        var settings = JsonSerializer.Deserialize<SettingsInfo>(jsonString, JsonOptions) ??
                       throw new JsonException("The settings file contains no settings (null).");

        // Otherwise asked to reset as settings of an old version ("from version .")
        if (!Version.TryParse(settings.Version, out _))
            throw new JsonException($"The settings file has no valid version: \"{settings.Version}\".");

        return settings;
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
        HostHistoryOptions.Prune(Current.WakeOnLAN_MACAddressHistoryOptions, Current.WakeOnLan_MACAddressHistory);

        // Serialize to file
        var filePath = GetSettingsFilePath();

        var jsonString = Serialize(Current);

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
            BackupHelper.Backup(GetSettingsFilePath(),
                GetSettingsBackupFolderLocation(),
                TimestampHelper.GetTimestampFilename(GetSettingsFileName()));

            // Cleanup old backups
            BackupHelper.CleanupBackups(GetSettingsBackupFolderLocation(),
                GetSettingsFileName(),
                Current.Settings_MaximumNumberOfBackups);

            Current.LastBackup = currentDate;
        }
    }

    /// <summary>
    ///     Checks if a (new) location of the settings already contains a settings file (it is used instead of copying the
    ///     current one).
    /// </summary>
    /// <param name="folderLocation">Location of the settings (environment variables are expanded).</param>
    /// <returns><c>true</c> if the folder contains a settings file.</returns>
    public static bool ContainsSettingsFile(string folderLocation)
    {
        var folder = Path.GetFullPath(Environment.ExpandEnvironmentVariables(folderLocation));

        return File.Exists(Path.Combine(folder, GetSettingsFileName()));
    }

    /// <summary>
    ///     Copies the settings file and its backups into a new location of the settings, unless it already contains a
    ///     settings file (which is used after the restart, with its own backups).
    /// </summary>
    /// <param name="folderLocation">New location of the settings (environment variables are expanded).</param>
    public static void CopySettingsFileTo(string folderLocation)
    {
        var folder = Path.GetFullPath(Environment.ExpandEnvironmentVariables(folderLocation));
        var filePath = Path.Combine(folder, GetSettingsFileName());

        if (ContainsSettingsFile(folder))
        {
            Log.Info($"The new location already contains settings, they are used: {filePath}");
            return;
        }

        Directory.CreateDirectory(folder);

        // A partial copy would be used by the next attempt (the folder already contains settings)
        FileHelper.CopyFileAtomic(GetSettingsFilePath(), filePath);

        Log.Info($"Settings copied to: {filePath}");

        // Best effort: a backup that can't be copied is only missing in the list of backups
        BackupHelper.CopyBackups(GetSettingsBackupFolderLocation(), Path.Combine(folder, BackupFolderName),
            GetSettingsFileName());
    }

    /// <summary>
    ///     Creates a backup of the current settings (saved first, the file can be some minutes old). It counts towards the
    ///     maximum number of backups like the daily backups.
    /// </summary>
    public static void CreateBackup()
    {
        SaveAndBackup();

        BackupHelper.CleanupBackups(GetSettingsBackupFolderLocation(),
            GetSettingsFileName(),
            Current.Settings_MaximumNumberOfBackups);
    }

    /// <summary>
    ///     Saves the current settings and creates a backup of them (without deleting old backups).
    /// </summary>
    private static void SaveAndBackup()
    {
        Save();

        BackupHelper.Backup(GetSettingsFilePath(),
            GetSettingsBackupFolderLocation(),
            GetNewBackupFileName());
    }

    /// <summary>
    ///     Gets the file name of a new backup of the settings. If a backup was already created in this second (e.g. the
    ///     daily backup of the file before the save that came first), it waits for the next second: it isn't overwritten.
    /// </summary>
    /// <returns>File name of the new backup.</returns>
    private static string GetNewBackupFileName()
    {
        var backupFileName = TimestampHelper.GetTimestampFilename(GetSettingsFileName());

        if (!File.Exists(Path.Combine(GetSettingsBackupFolderLocation(), backupFileName)))
            return backupFileName;

        Thread.Sleep(1000 - DateTime.Now.Millisecond);

        return TimestampHelper.GetTimestampFilename(GetSettingsFileName());
    }

    /// <summary>
    ///     Replaces the current settings with a backup and saves them. A backup of the current settings is created first,
    ///     the location of the profiles and the maximum numbers of backups are kept. The application must be restarted afterwards.
    /// </summary>
    /// <param name="backupFilePath">Path of the backup file.</param>
    public static void Restore(string backupFilePath)
    {
        // Read the backup first: nothing is changed if it can't be read
        var settings = Deserialize(File.ReadAllText(backupFilePath));

        // Old backups are deleted only after the restore was saved: the selected backup can be the oldest one
        SaveAndBackup();

        CopySettingsKeptByReset(Current, settings);

        // Otherwise the next save creates another daily backup of the same settings
        settings.LastBackup = Current.LastBackup;

        var previousSettings = Current;

        Current = settings;

        try
        {
            Save();
        }
        catch
        {
            // Not saved (e.g. the file is locked): keep the current settings, otherwise the backup replaces them when
            // the application is closed
            Current = previousSettings;
            throw;
        }

        Log.Info($"Settings restored from the backup: {backupFilePath}");

        // The restore is done, a failing cleanup must not report it as failed (no restart)
        try
        {
            BackupHelper.CleanupBackups(GetSettingsBackupFolderLocation(),
                GetSettingsFileName(),
                Current.Settings_MaximumNumberOfBackups);
        }
        catch (Exception ex)
        {
            Log.Error("Could not delete old backups of the settings after the restore.", ex);
        }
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
    ///     Checks whether the content of a settings file is from a version older than <see cref="MinimumVersion" />
    ///     (only the version is read, the settings may not be readable by this version).
    /// </summary>
    /// <param name="jsonString">Content of the settings file.</param>
    /// <returns><c>true</c> if the settings have a valid version older than the minimum version.</returns>
    public static bool IsFromVersionBeforeMinimum(string jsonString)
    {
        return Version.TryParse(GetVersion(jsonString), out var version) && version < MinimumVersion;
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
            return GetVersion(File.ReadAllText(filePath));
        }
        catch (Exception ex)
        {
            Log.Warn($"Could not read the version of the settings file: {filePath}", ex);

            return null;
        }
    }

    /// <summary>
    ///     Gets only the version from the content of a settings file.
    /// </summary>
    /// <param name="jsonString">Content of the settings file.</param>
    /// <returns>Version of the settings, <c>null</c> if it can't be read.</returns>
    private static string GetVersion(string jsonString)
    {
        return GetStringValue(jsonString, nameof(SettingsInfo.Version));
    }

    /// <summary>
    ///     Gets only one text value from the content of a settings file.
    /// </summary>
    /// <param name="jsonString">Content of the settings file.</param>
    /// <param name="propertyName">Name of the setting.</param>
    /// <returns>Value of the setting, <c>null</c> if it can't be read.</returns>
    private static string GetStringValue(string jsonString, string propertyName)
    {
        return GetValue(jsonString, propertyName, JsonValueKind.String)?.GetString();
    }

    /// <summary>
    ///     Gets only one whole number from the content of a settings file.
    /// </summary>
    /// <param name="jsonString">Content of the settings file.</param>
    /// <param name="propertyName">Name of the setting.</param>
    /// <returns>Value of the setting, <c>null</c> if it can't be read.</returns>
    private static int? GetIntValue(string jsonString, string propertyName)
    {
        return GetValue(jsonString, propertyName, JsonValueKind.Number) is { } value && value.TryGetInt32(out var number)
            ? number
            : null;
    }

    /// <summary>
    ///     Gets only one value from the content of a settings file (without deserializing all settings).
    /// </summary>
    /// <param name="jsonString">Content of the settings file.</param>
    /// <param name="propertyName">Name of the setting.</param>
    /// <param name="valueKind">Expected kind of the value.</param>
    /// <returns>Value of the setting, <c>null</c> if it can't be read or is of another kind.</returns>
    private static JsonElement? GetValue(string jsonString, string propertyName, JsonValueKind valueKind)
    {
        try
        {
            using var document = JsonDocument.Parse(jsonString);

            return document.RootElement.ValueKind == JsonValueKind.Object &&
                   document.RootElement.TryGetProperty(propertyName, out var value) &&
                   value.ValueKind == valueKind
                ? value.Clone()
                : null;
        }
        catch (JsonException)
        {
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
            BackupHelper.Backup(GetSettingsFilePath(),
                GetSettingsBackupFolderLocation(),
                TimestampHelper.GetTimestampFilename(GetSettingsFileName()));

            // Cleanup old backups (also if daily backups are disabled, otherwise every update adds one)
            BackupHelper.CleanupBackups(GetSettingsBackupFolderLocation(),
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

        // The default lists were created by the welcome dialog: settings of a first start where it wasn't confirmed have
        // none (now created with new settings)
        if (Current.WelcomeDialog_Show)
        {
            Log.Info("Welcome dialog not yet confirmed, set the default lists...");

            SetDefaultLists(Current);
        }

        // Terminal (PowerShell before): list of consoles instead of the path of PowerShell, which is the default now (the
        // default lists above don't contain the path)
        if (Current.WelcomeDialog_Show || Current.Terminal_Consoles.Count == 0)
        {
            Log.Info("Create the list of the consoles...");

            // TODO (2028): Remove the old path with PowerShellRename (only the detected consoles)
            var previousFilePath = ConsoleManager.ReplaceStorePath(Current.Terminal_ApplicationFilePath,
                ConsoleManager.GetStoreAlias());

            Current.Terminal_Consoles =
            [
                .. ConsoleManager.CreateInitialList(ConsoleManager.Detect(),
                    File.Exists(previousFilePath) ? previousFilePath : null)
            ];
        }

        // Subnet Calculator: Supernetting was named Wide Subnet, keep the input history (only once, the old lists are
        // removed)
        // TODO (2028): Remove with SettingsInfo.SubnetCalculator_WideSubnet_Subnet1 / _Subnet2
        if (Current.SubnetCalculator_WideSubnet_Subnet1 != null)
        {
            Current.SubnetCalculator_Supernetting_Subnet1 = Current.SubnetCalculator_WideSubnet_Subnet1;
            Current.SubnetCalculator_WideSubnet_Subnet1 = null;
        }

        if (Current.SubnetCalculator_WideSubnet_Subnet2 != null)
        {
            Current.SubnetCalculator_Supernetting_Subnet2 = Current.SubnetCalculator_WideSubnet_Subnet2;
            Current.SubnetCalculator_WideSubnet_Subnet2 = null;
        }
    }
    #endregion
}
