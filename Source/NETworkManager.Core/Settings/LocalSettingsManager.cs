using log4net;
using NETworkManager.Utilities;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NETworkManager.Settings;

/// <summary>
///     Manages local application settings that are stored outside the main settings file: the location of the main
///     settings file and settings of this device (e.g. the position of the main window).
/// </summary>
public static class LocalSettingsManager
{
    #region Variables

    /// <summary>
    ///     Logger for logging.
    /// </summary>
    private static readonly ILog Log = LogManager.GetLogger(typeof(LocalSettingsManager));

    /// <summary>
    ///     Settings file name (not "Settings.json" like the settings: the folder can be used as location of the settings).
    /// </summary>
    private static string SettingsFileName => "LocalSettings.json";

    /// <summary>
    ///     File name of the local settings before 2026.12.19.0 (renamed when they are loaded). Remove when
    ///     <see cref="SettingsManager.MinimumVersion" /> is 2026.12.19.0 or later (every user has run a version with the
    ///     rename then).
    /// </summary>
    // TODO (2028): Remove the rename of the old local settings file (this property and its use in Load)
    private static string LegacySettingsFileName => "Settings.json";

    /// <summary>
    ///     Settings that are currently loaded.
    /// </summary>
    public static LocalSettingsInfo Current { get; private set; }

    /// <summary>
    ///     The file couldn't be read (e.g. locked by another program) and the default values are used: it's not
    ///     overwritten when the application is closed (the custom location of the settings in it would be lost), only when
    ///     the location of the settings is changed.
    /// </summary>
    public static bool IsReadOnly { get; private set; }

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

    #region Methods

    /// <summary>
    ///     Method to get the path of the settings folder.
    /// </summary>
    /// <returns>Path to the settings folder.</returns>
    public static string GetSettingsFolderLocation()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AssemblyManager.Current.Name);
    }

    /// <summary>
    ///     Method to get the settings file path
    /// </summary>
    /// <returns>Settings file path.</returns>
    private static string GetSettingsFilePath()
    {
        return Path.Combine(
            GetSettingsFolderLocation(),
            SettingsFileName);
    }

    /// <summary>
    ///     Initialize new settings (<see cref="SettingsInfo" />) and save them (to a file).
    /// </summary>
    private static void Initialize()
    {
        Log.Info("Initializing new local settings.");

        Current = new LocalSettingsInfo();

        // Only the location of the settings: the defaults also work without a file
        try
        {
            Save();
        }
        catch (Exception ex)
        {
            Log.Error("Could not save the new local settings.", ex);
        }
    }

    /// <summary>
    ///     Method to load the settings from a file.
    /// </summary>
    public static void Load()
    {
        // TODO (2028): Remove the cleanup of the old user.config (see DeleteLegacyWindowSettings)
        DeleteLegacyWindowSettings(GetSettingsFolderLocation(), AssemblyManager.Current.Name);

        var filePath = GetSettingsFilePath();

        // Rename the file of a version before 2026.12.19.0 (it would be used as settings file if the folder is selected as
        // location of the settings)
        // TODO (2028): Remove the rename of the old local settings file (see LegacySettingsFileName)
        var legacyFilePath = Path.Combine(GetSettingsFolderLocation(), LegacySettingsFileName);

        if (!File.Exists(filePath) && File.Exists(legacyFilePath))
        {
            try
            {
                File.Move(legacyFilePath, filePath);

                Log.Info($"Local settings file renamed to: {filePath}");
            }
            catch (Exception ex)
            {
                // E.g. locked by another program: read the old file for this session
                Log.Error($"Could not rename the local settings file: {legacyFilePath}", ex);

                filePath = legacyFilePath;
            }
        }

        if (File.Exists(filePath))
        {
            Log.Info($"Loading local settings from: {filePath}");

            string jsonString;

            try
            {
                jsonString = File.ReadAllText(filePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Don't overwrite the file (e.g. locked by another program), a custom settings location in it would be
                // lost: use the default values for this session
                Log.Error($"Could not read local settings from: {filePath}. Using the default values for this session.", ex);

                Current = new LocalSettingsInfo();
                IsReadOnly = true;

                ConfigurationManager.Current.ShowLocalSettingsNoteOnStartup = true;

                return;
            }

            // Treat empty or JSON "null" as "no settings" instead of crashing
            if (string.IsNullOrWhiteSpace(jsonString))
            {
                Log.Info("Local settings file is empty, initializing new local settings.");
            }
            else
            {
                try
                {
                    Current = JsonSerializer.Deserialize<LocalSettingsInfo>(jsonString, JsonOptions) ?? new LocalSettingsInfo();

                    Log.Info("Local settings loaded successfully.");

                    // Reset change tracking
                    Current.SettingsChanged = false;

                    return;
                }
                catch (Exception ex)
                {
                    Log.Error($"Failed to load local settings from: {filePath}", ex);

                    // Show a note, a custom settings location stored in the file is lost
                    ConfigurationManager.Current.ShowLocalSettingsNoteOnStartup = true;

                    // Keep the damaged file
                    try
                    {
                        var corruptedFilePath = Path.Combine(GetSettingsFolderLocation(),
                            $"{TimestampHelper.GetTimestamp()}_corrupted_{SettingsFileName}");

                        File.Move(filePath, corruptedFilePath, true);

                        Log.Info($"Local settings file moved to: {corruptedFilePath}");
                    }
                    catch (Exception moveException)
                    {
                        // E.g. opened by another program: don't overwrite it, use the default values for this session
                        Log.Error($"Could not move the local settings file: {filePath}", moveException);

                        Current = new LocalSettingsInfo();
                        IsReadOnly = true;

                        return;
                    }
                }
            }
        }

        // Initialize new local settings if file does not exist or loading failed
        Initialize();
    }

    /// <summary>
    ///     Deletes the folders of the .NET user.config of versions before 2026.12.19.0, in which MahApps saved the
    ///     position of the main window (now in the local settings): <c>&lt;application name&gt;*_Url_*</c> or
    ///     <c>*_StrongName_*</c> folders in the folder of the local settings. Only folders with nothing but user.config
    ///     files are deleted, every deleted file and folder is logged. Errors are only logged.
    /// </summary>
    /// <param name="folderLocation">Folder of the local settings.</param>
    /// <param name="applicationName">Name of the application (start of the folder names).</param>
    /// <returns>Number of deleted folders.</returns>
    // TODO (2028): Remove the cleanup of the old user.config (this method, its use in Load and its tests)
    public static int DeleteLegacyWindowSettings(string folderLocation, string applicationName)
    {
        string[] folders;

        try
        {
            if (!Directory.Exists(folderLocation))
                return 0;

            folders =
            [
                .. Directory.GetDirectories(folderLocation, $"{applicationName}*").Where(folder =>
                    Path.GetFileName(folder).Contains("_Url_", StringComparison.OrdinalIgnoreCase) ||
                    Path.GetFileName(folder).Contains("_StrongName_", StringComparison.OrdinalIgnoreCase))
            ];
        }
        catch (Exception ex)
        {
            Log.Error($"Could not search for the old window settings (user.config) in: {folderLocation}", ex);
            return 0;
        }

        var deletedFolders = 0;

        foreach (var folder in folders)
        {
            try
            {
                var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);

                // Not created by MahApps: keep it
                if (files.Any(file => !string.Equals(Path.GetFileName(file), "user.config",
                        StringComparison.OrdinalIgnoreCase)))
                {
                    Log.Warn($"Old window settings not deleted, the folder contains other files: {folder}");
                    continue;
                }

                foreach (var file in files)
                {
                    File.Delete(file);
                    Log.Info($"Old window settings deleted: {file}");
                }

                // Deepest folders first, not recursive: a folder that isn't empty (e.g. a new file) fails and is kept
                foreach (var subfolder in Directory.GetDirectories(folder, "*", SearchOption.AllDirectories)
                             .OrderByDescending(subfolder => subfolder.Length).Append(folder))
                {
                    Directory.Delete(subfolder);
                    Log.Info($"Old window settings folder deleted: {subfolder}");
                }

                deletedFolders++;
            }
            catch (Exception ex)
            {
                Log.Error($"Could not delete the old window settings: {folder}", ex);
            }
        }

        return deletedFolders;
    }

    /// <summary>
    ///     Method to save the current settings to a file.
    /// </summary>
    public static void Save()
    {
        // Create the directory if it does not exist
        Directory.CreateDirectory(GetSettingsFolderLocation());

        // Serialize to file
        var filePath = GetSettingsFilePath();

        var jsonString = JsonSerializer.Serialize(Current, JsonOptions);
        FileHelper.WriteAllTextAtomic(filePath, jsonString);

        Log.Info($"Local settings saved to {filePath}");

        // Reset change tracking
        Current.SettingsChanged = false;
        IsReadOnly = false;
    }
    #endregion
}
