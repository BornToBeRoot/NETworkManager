using log4net;
using NETworkManager.Utilities;
using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NETworkManager.Settings;

/// <summary>
///     Manages local application settings that are stored outside the main settings file.
///     This is used for settings that control where the main settings file is located.
/// </summary>
public static class LocalSettingsManager
{
    #region Variables

    /// <summary>
    ///     Logger for logging.
    /// </summary>
    private static readonly ILog Log = LogManager.GetLogger(typeof(LocalSettingsManager));

    /// <summary>
    ///     Settings file name.
    /// </summary>
    private static string SettingsFileName => "Settings.json";

    /// <summary>
    ///     Settings that are currently loaded.
    /// </summary>
    public static LocalSettingsInfo Current { get; private set; }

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
        var filePath = GetSettingsFilePath();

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

                        return;
                    }
                }
            }
        }

        // Initialize new local settings if file does not exist or loading failed
        Initialize();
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
    }
    #endregion
}
