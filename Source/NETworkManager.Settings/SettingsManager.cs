using log4net;
using NETworkManager.Models;
using NETworkManager.Models.Network;
using NETworkManager.Utilities;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Xml.Serialization;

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
    ///     Legacy XML settings file extension.
    /// </summary>
    [Obsolete("Legacy XML settings are no longer used, but the extension is kept for migration purposes.")]
    private static string LegacySettingsFileExtension => ".xml";

    /// <summary>
    ///     Settings that are currently loaded.
    /// </summary>
    public static SettingsInfo Current { get; private set; }

    /// <summary>
    ///     Indicates if the HotKeys have changed. May need to be reworked if we add more HotKeys.
    /// </summary>
    public static bool HotKeysChanged { get; set; }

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
        // 1. Policy override takes precedence (for IT administrators)
        if (!string.IsNullOrWhiteSpace(PolicyManager.Current?.Settings_FolderLocation))
        {
            var validatedPath = DirectoryHelper.ValidateFolderPath(
                PolicyManager.Current.Settings_FolderLocation,
                "Policy-provided",
                nameof(PolicyInfo.Settings_FolderLocation),
                "next priority");

            if (validatedPath != null)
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

            if (validatedPath != null)
                return validatedPath;
        }

        // 3. Fall back to portable or default location
        if (ConfigurationManager.Current.IsPortable)
            return GetPortableSettingsFolderLocation();
        else
            return GetDefaultSettingsFolderLocation();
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
    ///     Method to get the legacy settings file name.
    /// </summary>
    /// <returns>Legacy settings file name.</returns>
    [Obsolete("Legacy XML settings are no longer used, but the method is kept for migration purposes.")]
    public static string GetLegacySettingsFileName()
    {
        return $"{SettingsFileName}{LegacySettingsFileExtension}";
    }

    /// <summary>
    ///     Method to get the settings file path.
    /// </summary>
    /// <returns>Settings file path.</returns>
    public static string GetSettingsFilePath()
    {
        return Path.Combine(GetSettingsFolderLocation(), GetSettingsFileName());
    }

    /// <summary>
    ///     Method to get the legacy XML settings file path.
    /// </summary>
    /// <returns>Legacy XML settings file path.</returns>
    [Obsolete("Legacy XML settings are no longer used, but the method is kept for migration purposes.")]
    private static string GetLegacySettingsFilePath()
    {
        return Path.Combine(GetSettingsFolderLocation(), GetLegacySettingsFileName());
    }
    #endregion

    #region Initialize, load and save

    /// <summary>
    ///     Initialize new settings (<see cref="SettingsInfo" />) and save them (to a file).
    /// </summary>
    public static void Initialize()
    {
        Log.Info("Initializing new settings.");

        Current = new SettingsInfo
        {
            Version = AssemblyManager.Current.Version.ToString()
        };

        Save();
    }

    /// <summary>
    ///     Method to load the settings (from a file).
    /// </summary>
    public static void Load()
    {
        var filePath = GetSettingsFilePath();
        var legacyFilePath = GetLegacySettingsFilePath();

        // Check if JSON file exists
        if (File.Exists(filePath))
        {
            try
            {
                Log.Info($"Loading settings from: {filePath}");

                Current = DeserializeFromFile(filePath);

                Log.Info("Settings loaded successfully.");

                // Reset change tracking
                Current.SettingsChanged = false;

                // Ping Monitor - port profiles have an internal ID: profiles and groups reference them by it (without one,
                // only the port is saved and a profile shows the port instead of the port profile). Repaired on every
                // load, not only in an upgrade step: settings of a development build (same version) can have port
                // profiles from before the ID.
                foreach (var portProfile in (Current.PingMonitor_PortProfiles ?? []).Where(x => x.Id == Guid.Empty))
                {
                    Log.Info($"Add an ID to the Ping Monitor port profile \"{portProfile.Name}\"...");
                    portProfile.Id = Guid.NewGuid();
                    Current.SettingsChanged = true;
                }

                return;
            }
            catch (Exception ex)
            {
                Log.Error($"Failed to load settings from: {filePath}", ex);

                Backup(filePath,
                    GetSettingsFolderLocation(),
                    $"{TimestampHelper.GetTimestamp()}_corrupted_{Path.GetFileName(filePath)}");

                ConfigurationManager.Current.ShowSettingsResetNoteOnStartup = true;
            }
        }
        // Check if legacy XML file exists and migrate it
        else if (File.Exists(legacyFilePath))
        {
            try
            {
                Log.Info("Legacy XML settings file found. Migrating to JSON format...");

                Current = DeserializeFromXmlFile(legacyFilePath);

                Current.SettingsChanged = false;

                // Save in new JSON format
                Save();

                // Create a backup of the legacy XML file and delete the original
                Backup(legacyFilePath,
                    GetSettingsBackupFolderLocation(),
                    TimestampHelper.GetTimestampFilename(GetLegacySettingsFileName()));

                File.Delete(legacyFilePath);

                Log.Info("Settings migration from XML to JSON completed successfully.");

                return;
            }
            catch (Exception ex)
            {
                Log.Error($"Failed to load legacy settings from: {legacyFilePath}", ex);

                Backup(legacyFilePath,
                    GetSettingsFolderLocation(),
                    $"{TimestampHelper.GetTimestamp()}_corrupted_{Path.GetFileName(legacyFilePath)}");

                ConfigurationManager.Current.ShowSettingsResetNoteOnStartup = true;
            }
        }

        // Initialize new settings if file does not exist or loading failed
        Initialize();
    }

    /// <summary>
    ///     Method to deserialize the settings from a JSON file.
    /// </summary>
    /// <param name="filePath">Path to the settings file.</param>
    /// <returns>Settings as <see cref="SettingsInfo" />.</returns>
    private static SettingsInfo DeserializeFromFile(string filePath)
    {
        var jsonString = File.ReadAllText(filePath);

        var settingsInfo = JsonSerializer.Deserialize<SettingsInfo>(jsonString, JsonOptions);

        return settingsInfo;
    }

    /// <summary>
    ///     Method to deserialize the settings from a legacy XML file.
    /// </summary>
    /// <param name="filePath">Path to the XML settings file.</param>
    /// <returns>Settings as <see cref="SettingsInfo" />.</returns>
    [Obsolete("Legacy XML settings are no longer used, but the method is kept for migration purposes.")]
    private static SettingsInfo DeserializeFromXmlFile(string filePath)
    {
        var xmlSerializer = new XmlSerializer(typeof(SettingsInfo));

        using var fileStream = new FileStream(filePath, FileMode.Open);

        var settingsInfo = xmlSerializer.Deserialize(fileStream) as SettingsInfo;

        return settingsInfo;
    }

    /// <summary>
    ///     Method to save the currently loaded settings (to a file).
    /// </summary>
    public static void Save()
    {
        // Create the directory if it does not exist
        Directory.CreateDirectory(GetSettingsFolderLocation());

        // Create backup before modifying
        CreateDailyBackupIfNeeded();

        // Options of the host histories only for hosts that are still in the history (an entry can be removed from the
        // history list, or the number of stored entries reduced, without a new start)
        HostHistoryOptions.Prune(Current.PingMonitor_HostHistoryOptions, Current.PingMonitor_HostHistory);
        HostHistoryOptions.Prune(Current.PortScanner_HostHistoryOptions, Current.PortScanner_HostHistory);
        HostHistoryOptions.Prune(Current.Traceroute_HostHistoryOptions, Current.Traceroute_HostHistory);
        HostHistoryOptions.Prune(Current.DNSLookup_HostHistoryOptions, Current.DNSLookup_HostHistory);

        // Serialize to file
        var filePath = GetSettingsFilePath();

        var jsonString = JsonSerializer.Serialize(Current, JsonOptions);

        File.WriteAllText(filePath, jsonString);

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

    #endregion

    #region Upgrade

    /// <summary>
    ///     Method to upgrade the settings.
    /// </summary>
    /// <param name="fromVersion">Previous used version.</param>
    /// <param name="toVersion">Target version.</param>
    public static void Upgrade(Version fromVersion, Version toVersion)
    {
        Log.Info($"Start settings upgrade from {fromVersion} to {toVersion}...");

        // Create backup
        Backup(GetSettingsFilePath(),
            GetSettingsBackupFolderLocation(),
            TimestampHelper.GetTimestampFilename(GetSettingsFileName()));

        // 2023.3.7.0
        if (fromVersion < new Version(2023, 3, 7, 0))
            UpgradeTo_2023_3_7_0();

        // 2023.4.26.0
        if (fromVersion < new Version(2023, 4, 26, 0))
            UpgradeTo_2023_4_26_0();

        // 2023.6.27.0
        if (fromVersion < new Version(2023, 6, 27, 0))
            UpgradeTo_2023_6_27_0();

        // 2023.11.28.0
        if (fromVersion < new Version(2023, 11, 28, 0))
            UpgradeTo_2023_11_28_0();

        // 2024.11.11.0
        if (fromVersion < new Version(2024, 11, 11, 0))
            UpgradeTo_2024_11_11_0();

        // 2025.8.11.0
        if (fromVersion < new Version(2025, 8, 11, 0))
            UpgradeTo_2025_8_11_0();

        // 2026.2.22.0
        if (fromVersion < new Version(2026, 2, 22, 0))
            UpgradeTo_2026_2_22_0();

        // 2026.7.7.0
        if (fromVersion < new Version(2026, 7, 7, 0))
            UpgradeTo_2026_7_7_0();

        // 2026.11.15.0
        if (fromVersion < new Version(2026, 11, 15, 0))
            UpgradeTo_2026_11_15_0();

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
    ///     Method to apply changes for version 2023.3.7.0.
    /// </summary>
    private static void UpgradeTo_2023_3_7_0()
    {
        Log.Info("Apply update to 2023.3.7.0...");

        // Add NTP Lookup application
        Log.Info("Add new app \"SNTPLookup\"...");
        Current.General_ApplicationList.Add(ApplicationManager.GetDefaultList()
            .First(x => x.Name == ApplicationName.SNTPLookup));
        Current.SNTPLookup_SNTPServers =
            [.. SNTPServer.GetDefaultList()];

        // Add IP Scanner custom commands
        foreach (var customCommand in from customCommand in IPScannerCustomCommand.GetDefaultList()
                                      let customCommandFound =
                                          Current.IPScanner_CustomCommands.FirstOrDefault(x => x.Name == customCommand.Name)
                                      where customCommandFound == null
                                      select customCommand)
        {
            Log.Info($"Add \"{customCommand.Name}\" to \"IPScanner_CustomCommands\"...");
            Current.IPScanner_CustomCommands.Add(customCommand);
        }

        // Add or update Port Scanner port profiles
        foreach (var portProfile in PortProfile.GetDefaultList())
        {
            var portProfileFound = Current.PortScanner_PortProfiles.FirstOrDefault(x => x.Name == portProfile.Name);

            if (portProfileFound == null)
            {
                Log.Info($"Add \"{portProfile.Name}\" to \"PortScanner_PortProfiles\"...");
                Current.PortScanner_PortProfiles.Add(portProfile);
            }
            else if (!portProfile.Ports.Equals(portProfileFound.Ports))
            {
                Log.Info($"Update \"{portProfile.Name}\" in \"PortScanner_PortProfiles\"...");
                Current.PortScanner_PortProfiles.Remove(portProfileFound);
                Current.PortScanner_PortProfiles.Add(portProfile);
            }
        }

        // Add new DNS lookup profiles
        Log.Info("Init \"DNSLookup_DNSServers_v2\" with default DNS servers...");
        Current.DNSLookup_DNSServers =
            [.. DNSServer.GetDefaultList()];
    }

    /// <summary>
    ///     Method to apply changes for version 2023.4.26.0.
    /// </summary>
    private static void UpgradeTo_2023_4_26_0()
    {
        Log.Info("Apply update to 2023.4.26.0...");

        // Add SNMP OID profiles
        Log.Info("Add SNMP OID profiles...");
        Current.SNMP_OidProfiles = [.. SNMPOIDProfile.GetDefaultList()];
    }

    /// <summary>
    ///     Method to apply changes for version 2023.6.27.0.
    /// </summary>
    private static void UpgradeTo_2023_6_27_0()
    {
        Log.Info("Apply update to 2023.6.27.0...");

        // Update Wake on LAN settings
        Log.Info($"Update \"WakeOnLAN_Port\" to {GlobalStaticConfiguration.WakeOnLAN_Port}");
        Current.WakeOnLAN_Port = GlobalStaticConfiguration.WakeOnLAN_Port;
    }

    /// <summary>
    ///     Method to apply changes for version 2023.11.28.0.
    /// </summary>
    private static void UpgradeTo_2023_11_28_0()
    {
        Log.Info("Apply upgrade to 2023.11.28.0...");

        // First run is required due to the new settings
        Log.Info("Set \"FirstRun\" to true...");
        Current.WelcomeDialog_Show = true;

        // Add IP geolocation application
        Log.Info("Add new app \"IP Geolocation\"...");
        Current.General_ApplicationList.Add(ApplicationManager.GetDefaultList()
            .First(x => x.Name == ApplicationName.IPGeolocation));

        // Add DNS lookup profiles after refactoring
        Log.Info("Init \"DNSLookup_DNSServers\" with default DNS servers...");
        Current.DNSLookup_DNSServers =
            [.. DNSServer.GetDefaultList()];
    }

    /// <summary>
    ///     Method to apply changes for version 2024.11.11.0.
    /// </summary>
    private static void UpgradeTo_2024_11_11_0()
    {
        Log.Info("Apply upgrade to 2024.11.11.0...");

        Log.Info("Reset ApplicationList to default...");
        Current.General_ApplicationList =
            [.. ApplicationManager.GetDefaultList()];
    }

    /// <summary>
    ///     Method to apply changes for version 2025.8.11.0.
    /// </summary>
    private static void UpgradeTo_2025_8_11_0()
    {
        Log.Info("Apply upgrade to 2025.8.11.0...");

        // Add Hosts editor application
        Log.Info("Add new app \"Hosts File Editor\"...");

        Current.General_ApplicationList.Insert(
            ApplicationManager.GetDefaultList().ToList().FindIndex(x => x.Name == ApplicationName.HostsFileEditor),
            ApplicationManager.GetDefaultList().First(x => x.Name == ApplicationName.HostsFileEditor));
    }

    /// <summary>
    ///     Method to apply changes for version 2026.2.22.0.
    /// </summary>
    private static void UpgradeTo_2026_2_22_0()
    {
        Log.Info("Apply upgrade to 2026.2.22.0...");

        // DNS Lookup
        Log.Info("Migrate DNS Lookup settings to new structure...");

#pragma warning disable CS0618 // Type or member is obsolete
        Current.DNSLookup_SelectedDNSServer_v2 = Current.DNSLookup_SelectedDNSServer?.Name;
#pragma warning restore CS0618 // Type or member is obsolete

        Log.Info($"Selected DNS server set to \"{Current.DNSLookup_SelectedDNSServer_v2}\"");

        // AWS Session Manager
        Log.Info("Removing deprecated app \"AWS Session Manager\", if it exists...");

        var appToRemove = Current.General_ApplicationList
            .FirstOrDefault(x => x.Name == ApplicationName.AWSSessionManager);

        if (appToRemove != null)
        {
            if (appToRemove.IsDefault)
            {
                Log.Info("\"AWS Session Manager\" is set as the default app. Setting the new default app to the first visible app...");

                var newDefaultApp = Current.General_ApplicationList.FirstOrDefault(x => x.IsVisible);

                if (newDefaultApp != null)
                {
                    Log.Info($"Set \"{newDefaultApp.Name}\" as the new default app");
                    newDefaultApp.IsDefault = true;
                }
                else
                {
                    Log.Error("No visible app found to set as the new default app.");
                }
            }

            Current.General_ApplicationList.Remove(appToRemove);
        }
    }

    /// <summary>
    ///     Method to apply changes for version 2026.7.7.0.
    /// </summary>
    private static void UpgradeTo_2026_7_7_0()
    {
        Log.Info("Apply upgrade to 2026.7.7.0...");

        // Add Firewall application
        Log.Info($"Add new app {nameof(ApplicationName.Firewall)}.");

        Current.General_ApplicationList.Insert(
            ApplicationManager.GetDefaultList().ToList().FindIndex(x => x.Name == ApplicationName.Firewall),
            ApplicationManager.GetDefaultList().First(x => x.Name == ApplicationName.Firewall));

        // Replace ARPTable with NeighborTable
#pragma warning disable CS0618
        var arpTableEntry = Current.General_ApplicationList.FirstOrDefault(x => x.Name == ApplicationName.ARPTable);
#pragma warning restore CS0618

        if (arpTableEntry != null)
        {
            Log.Info("Replacing obsolete \"ARPTable\" app entry with \"NeighborTable\"...");

            var index = Current.General_ApplicationList.IndexOf(arpTableEntry);
            var neighborTableEntry = ApplicationManager.GetDefaultList().First(x => x.Name == ApplicationName.NeighborTable);

            neighborTableEntry.IsVisible = arpTableEntry.IsVisible;
            neighborTableEntry.IsDefault = arpTableEntry.IsDefault;

            Current.General_ApplicationList[index] = neighborTableEntry;
        }

        // IP Scanner - Custom commands
        Log.Info("Migrating IP Scanner custom command placeholder syntax from \"$$var$$\" to \"{{Var}}\"...");

        foreach (var customCommand in Current.IPScanner_CustomCommands)
        {
            var filePath = customCommand.FilePath;

            if (!string.IsNullOrEmpty(filePath))
            {
                filePath = Regex.Replace(filePath, "\\$\\$ipaddress\\$\\$", "{{IPAddress}}", RegexOptions.IgnoreCase);
                filePath = Regex.Replace(filePath, "\\$\\$hostname\\$\\$", "{{Hostname}}", RegexOptions.IgnoreCase);
            }

            var arguments = customCommand.Arguments;

            if (!string.IsNullOrEmpty(arguments))
            {
                arguments = Regex.Replace(arguments, "\\$\\$ipaddress\\$\\$", "{{IPAddress}}", RegexOptions.IgnoreCase);
                arguments = Regex.Replace(arguments, "\\$\\$hostname\\$\\$", "{{Hostname}}", RegexOptions.IgnoreCase);
            }

            if (filePath == customCommand.FilePath && arguments == customCommand.Arguments)
                continue;

            Log.Info($"Migrated custom command \"{customCommand.Name}\"...");

            customCommand.FilePath = filePath;
            customCommand.Arguments = arguments;
        }
    }

    /// <summary>
    ///     Method to apply changes for version 2026.11.15.0.
    /// </summary>
    private static void UpgradeTo_2026_11_15_0()
    {
        Log.Info("Apply upgrade to 2026.11.15.0...");

        // Add RDAP application
        if (Current.General_ApplicationList.All(x => x.Name != ApplicationName.RDAP))
        {
            Log.Info($"Add new app {nameof(ApplicationName.RDAP)}.");

            var defaultList = ApplicationManager.GetDefaultList().ToList();

            Current.General_ApplicationList.Insert(
                Math.Min(defaultList.FindIndex(x => x.Name == ApplicationName.RDAP),
                    Current.General_ApplicationList.Count),
                defaultList.First(x => x.Name == ApplicationName.RDAP));
        }

        // IP Scanner / Port Scanner - new default concurrency and timeouts (see changelog for why).
        // Only applied if still at an old default (of the last release or of a pre-release of this
        // release), so a deliberately customized value is left alone.
        Log.Info("Update IP Scanner / Port Scanner default concurrency and timeouts, if still unchanged from an old default...");

        if (Current.IPScanner_MaxHostThreads is 256 or 64)
        {
            Log.Info($"Update \"IPScanner_MaxHostThreads\" from {Current.IPScanner_MaxHostThreads} to {GlobalStaticConfiguration.IPScanner_MaxHostThreads}...");
            Current.IPScanner_MaxHostThreads = GlobalStaticConfiguration.IPScanner_MaxHostThreads;
        }
        else if (Current.IPScanner_MaxHostThreads > 256)
        {
            Log.Info($"Update \"IPScanner_MaxHostThreads\" from {Current.IPScanner_MaxHostThreads} to the new maximum 256...");
            Current.IPScanner_MaxHostThreads = 256;
        }

        if (Current.IPScanner_MaxPortThreads is 5 or 4)
        {
            Log.Info($"Update \"IPScanner_MaxPortThreads\" from {Current.IPScanner_MaxPortThreads} to {GlobalStaticConfiguration.IPScanner_MaxPortThreads}...");
            Current.IPScanner_MaxPortThreads = GlobalStaticConfiguration.IPScanner_MaxPortThreads;
        }

        if (Current.PortScanner_MaxHostThreads == 5)
        {
            Log.Info($"Update \"PortScanner_MaxHostThreads\" from 5 to {GlobalStaticConfiguration.PortScanner_MaxHostThreads}...");
            Current.PortScanner_MaxHostThreads = GlobalStaticConfiguration.PortScanner_MaxHostThreads;
        }

        if (Current.PortScanner_MaxPortThreads is 256 or 64)
        {
            Log.Info($"Update \"PortScanner_MaxPortThreads\" from {Current.PortScanner_MaxPortThreads} to {GlobalStaticConfiguration.PortScanner_MaxPortThreads}...");
            Current.PortScanner_MaxPortThreads = GlobalStaticConfiguration.PortScanner_MaxPortThreads;
        }

        // DNS Lookup - DNS servers can be entered by name in a list (e.g. "Google Public DNS; Cloudflare"), where ";"
        // separates the entries: replace it in the names
        foreach (var dnsServer in Current.DNSLookup_DNSServers.Where(x => x.Name?.Contains(';') == true))
        {
            Log.Info($"Replace \";\" in the name of the DNS server \"{dnsServer.Name}\"...");
            dnsServer.Name = dnsServer.Name.Replace(';', ',');
        }

        // DNS Lookup - DNS servers have an internal ID (profiles reference them by it)
        foreach (var dnsServer in Current.DNSLookup_DNSServers.Where(x => x.Id == Guid.Empty))
        {
            Log.Info($"Add an ID to the DNS server \"{dnsServer.Name}\"...");
            dnsServer.Id = Guid.NewGuid();
        }

        // Port Scanner - port profiles have an internal ID (profiles reference them by it)
        foreach (var portProfile in Current.PortScanner_PortProfiles.Where(x => x.Id == Guid.Empty))
        {
            Log.Info($"Add an ID to the port profile \"{portProfile.Name}\"...");
            portProfile.Id = Guid.NewGuid();
        }

        // Port Scanner - port profiles can be entered by name in the ports input (e.g. "Webserver; 8080"), where ";"
        // separates the entries: replace it in the names
        foreach (var portProfile in Current.PortScanner_PortProfiles.Where(x => x.Name?.Contains(';') == true))
        {
            Log.Info($"Replace \";\" in the name of the port profile \"{portProfile.Name}\"...");
            portProfile.Name = portProfile.Name.Replace(';', ',');
        }

        // Port Scanner - new setting "Adjust threads automatically" (default on). Customized threads (not the
        // defaults after the update above) are kept: automatic off, so they still apply.
        if (Current.PortScanner_AutoAdjustThreads &&
            (Current.PortScanner_MaxHostThreads != GlobalStaticConfiguration.PortScanner_MaxHostThreads ||
             Current.PortScanner_MaxPortThreads != GlobalStaticConfiguration.PortScanner_MaxPortThreads))
        {
            Log.Info("Disable \"PortScanner_AutoAdjustThreads\", the threads were customized...");
            Current.PortScanner_AutoAdjustThreads = false;
        }

        if (Current.IPScanner_ICMPTimeout == 4000)
        {
            Log.Info($"Update \"IPScanner_ICMPTimeout\" from 4000 to {GlobalStaticConfiguration.IPScanner_ICMPTimeout}...");
            Current.IPScanner_ICMPTimeout = GlobalStaticConfiguration.IPScanner_ICMPTimeout;
        }

        if (Current.IPScanner_PortScanTimeout == 4000)
        {
            Log.Info($"Update \"IPScanner_PortScanTimeout\" from 4000 to {GlobalStaticConfiguration.IPScanner_PortScanTimeout}...");
            Current.IPScanner_PortScanTimeout = GlobalStaticConfiguration.IPScanner_PortScanTimeout;
        }

        if (Current.IPScanner_NetBIOSTimeout == 4000)
        {
            Log.Info($"Update \"IPScanner_NetBIOSTimeout\" from 4000 to {GlobalStaticConfiguration.IPScanner_NetBIOSTimeout}...");
            Current.IPScanner_NetBIOSTimeout = GlobalStaticConfiguration.IPScanner_NetBIOSTimeout;
        }

        if (Current.PortScanner_Timeout == 4000)
        {
            Log.Info($"Update \"PortScanner_Timeout\" from 4000 to {GlobalStaticConfiguration.PortScanner_Timeout}...");
            Current.PortScanner_Timeout = GlobalStaticConfiguration.PortScanner_Timeout;
        }

        // Old defaults (until 2026.7.7.0 and of the pre-releases since 2026.9.7.0)
        if (Current.IPScanner_PortScanPorts is "22; 53; 80; 139; 389; 636; 443; 445; 3389"
            or "22; 53; 80; 135; 139; 389; 636; 443; 445; 3389; 9100")
        {
            Log.Info($"Update \"IPScanner_PortScanPorts\" to \"{GlobalStaticConfiguration.IPScanner_PortScanPorts}\"...");
            Current.IPScanner_PortScanPorts = GlobalStaticConfiguration.IPScanner_PortScanPorts;
        }

        // ICMP buffer - .NET's Ping throws for more than 65500 bytes, the settings allowed up to 65535
        if (Current.IPScanner_ICMPBuffer > GlobalStaticConfiguration.ICMPBufferMaximum)
        {
            Log.Info($"Update \"IPScanner_ICMPBuffer\" from {Current.IPScanner_ICMPBuffer} to {GlobalStaticConfiguration.ICMPBufferMaximum}...");
            Current.IPScanner_ICMPBuffer = GlobalStaticConfiguration.ICMPBufferMaximum;
        }

        if (Current.PingMonitor_Buffer > GlobalStaticConfiguration.ICMPBufferMaximum)
        {
            Log.Info($"Update \"PingMonitor_Buffer\" from {Current.PingMonitor_Buffer} to {GlobalStaticConfiguration.ICMPBufferMaximum}...");
            Current.PingMonitor_Buffer = GlobalStaticConfiguration.ICMPBufferMaximum;
        }

        if (Current.Traceroute_Buffer > GlobalStaticConfiguration.ICMPBufferMaximum)
        {
            Log.Info($"Update \"Traceroute_Buffer\" from {Current.Traceroute_Buffer} to {GlobalStaticConfiguration.ICMPBufferMaximum}...");
            Current.Traceroute_Buffer = GlobalStaticConfiguration.ICMPBufferMaximum;
        }

        // Add new Port Scanner port profiles
        foreach (var portProfile in PortProfile.GetDefaultList())
        {
            var portProfileFound =
                Current.PortScanner_PortProfiles.FirstOrDefault(x => x.Name == portProfile.Name);

            if (portProfileFound != null)
                continue;

            Log.Info($"Add \"{portProfile.Name}\" to \"PortScanner_PortProfiles\"...");
            Current.PortScanner_PortProfiles.Add(portProfile);
        }
        
        // Migrate custom DNS servers from a semicolon-separated string (no port) to a list of ServerConnectionInfo
#pragma warning disable CS0618
        if (!string.IsNullOrEmpty(Current.Network_CustomDNSServer))
        {
            Log.Info("Migrate custom DNS servers to new structure...");

            Current.Network_CustomDNSServers =
            [
                .. Current
                    .Network_CustomDNSServer
                    .Split(';')
                    .Select(server => server.Trim())
                    .Where(server => server.Length > 0)
                    .Select(server => new ServerConnectionInfo(server, 53, TransportProtocol.Udp))
            ];

            Current.Network_CustomDNSServer = string.Empty; // Clear the old property to avoid multiple migrations with pre-release versions
        }
#pragma warning restore CS0618
    }

    /// <summary>
    ///     Method to apply changes for the latest version.
    /// </summary>
    /// <param name="version">Latest version.</param>
    private static void UpgradeToLatest(Version version)
    {
        Log.Info($"Apply upgrade to {version}...");

        // Add mDNS Discovery application
        if (Current.General_ApplicationList.All(x => x.Name != ApplicationName.MDNSDiscovery))
        {
            Log.Info($"Add new app {nameof(ApplicationName.MDNSDiscovery)}.");

            var defaultList = ApplicationManager.GetDefaultList().ToList();

            Current.General_ApplicationList.Insert(
                Math.Min(defaultList.FindIndex(x => x.Name == ApplicationName.MDNSDiscovery),
                    Current.General_ApplicationList.Count),
                defaultList.First(x => x.Name == ApplicationName.MDNSDiscovery));
        }

        // Replace DiscoveryProtocol with LLDPCDPCapture
#pragma warning disable CS0618
        var discoveryProtocolEntry =
            Current.General_ApplicationList.FirstOrDefault(x => x.Name == ApplicationName.DiscoveryProtocol);
#pragma warning restore CS0618

        if (discoveryProtocolEntry != null)
        {
            Log.Info("Replacing obsolete \"DiscoveryProtocol\" app entry with \"LLDPCDPCapture\"...");

            var index = Current.General_ApplicationList.IndexOf(discoveryProtocolEntry);
            var lldpCdpCaptureEntry =
                ApplicationManager.GetDefaultList().First(x => x.Name == ApplicationName.LLDPCDPCapture);

            lldpCdpCaptureEntry.IsVisible = discoveryProtocolEntry.IsVisible;
            lldpCdpCaptureEntry.IsDefault = discoveryProtocolEntry.IsDefault;

            Current.General_ApplicationList[index] = lldpCdpCaptureEntry;
        }

        // mDNS Discovery - Add the missing default service type profiles (like the port profiles of the Port Scanner)
        foreach (var profile in MDNSServiceTypeProfile.GetDefaultList().Where(profile =>
                     MDNSServiceTypeProfile.FindByName(Current.MDNSDiscovery_ServiceTypeProfiles, profile.Name) == null))
        {
            Log.Info($"Add \"{profile.Name}\" to \"MDNSDiscovery_ServiceTypeProfiles\"...");
            Current.MDNSDiscovery_ServiceTypeProfiles.Add(profile);
        }

        // Ping Monitor - Add the missing default port profiles (TCP checks). Added here and on the first start (not by the
        // initializer of the setting), so their IDs are saved once and profiles / groups can refer to them. Like the
        // mDNS block above: move it into the dated UpgradeTo_<version> of the release, otherwise deleted / renamed
        // defaults come back with every update.
        foreach (var portProfile in PingMonitorPortProfile.GetDefaultList().Where(portProfile =>
                     PingMonitorPortProfile.FindByName(Current.PingMonitor_PortProfiles, portProfile.Name) == null))
        {
            Log.Info($"Add \"{portProfile.Name}\" to \"PingMonitor_PortProfiles\"...");
            Current.PingMonitor_PortProfiles.Add(portProfile);
        }

        // RDAP - the timeout is set in seconds (before: milliseconds). The old minimum (1000 ms) is above the new
        // maximum (60 s), so only a value in milliseconds is converted (runs safely with every update until the release).
        if (Current.RDAP_Timeout > 60)
        {
            var timeout = TimeoutHelper.MillisecondsToSeconds(Current.RDAP_Timeout, 1, 60);

            Log.Info($"Convert \"RDAP_Timeout\" from {Current.RDAP_Timeout} ms to {timeout} s...");
            Current.RDAP_Timeout = timeout;
        }

        // SNMP - the timeout is set in seconds in "SNMP_Timeout_v2" (before: milliseconds in "SNMP_Timeout"). The old
        // ranges overlap (100 - 900000 ms, 1 - 900 s), so the old setting is set to 0 after the conversion (runs safely
        // with every update until the release).
#pragma warning disable CS0618
        if (Current.SNMP_Timeout > 0)
        {
            var timeout = TimeoutHelper.MillisecondsToSeconds(Current.SNMP_Timeout, 1, 900);

            Log.Info($"Convert \"SNMP_Timeout\" from {Current.SNMP_Timeout} ms to \"SNMP_Timeout_v2\" {timeout} s...");
            Current.SNMP_Timeout_v2 = timeout;
            Current.SNMP_Timeout = 0;
        }
#pragma warning restore CS0618
    }
    #endregion
}
