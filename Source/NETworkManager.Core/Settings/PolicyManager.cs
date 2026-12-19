using log4net;
using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NETworkManager.Settings;

/// <summary>
///     Manager for system-wide policies that are loaded from a config.json file 
///     in the application directory. These policies override user settings.
/// </summary>
public static class PolicyManager
{
    #region Variables

    /// <summary>
    ///     Logger for logging.
    /// </summary>
    private static readonly ILog Log = LogManager.GetLogger(typeof(PolicyManager));

    /// <summary>
    ///     Config file name.
    /// </summary>
    private static string ConfigFileName => "config.json";

    /// <summary>
    ///     System-wide policies that are currently loaded.
    /// </summary>
    public static PolicyInfo Current { get; private set; }

    /// <summary>
    ///     JSON serializer options for consistent serialization/deserialization.
    /// </summary>
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // Written by hand by administrators: allow comments and a trailing comma
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() }
    };

    #endregion

    #region Methods

    /// <summary>
    ///     Method to get the config file path in the application directory.
    /// </summary>
    /// <returns>Config file path.</returns>
    private static string GetConfigFilePath()
    {
        return Path.Combine(AssemblyManager.Current.Location, ConfigFileName);
    }

    /// <summary>
    ///     Method to load the system-wide policies from config.json file in the application directory.
    /// </summary>
    public static void Load()
    {
        var filePath = GetConfigFilePath();

        // Check if config file exists
        if (File.Exists(filePath))
        {
            try
            {
                Log.Info($"Loading system-wide policies from: {filePath}");

                var jsonString = File.ReadAllText(filePath);

                // Treat empty or JSON "null" as "no policies" instead of crashing
                if (string.IsNullOrWhiteSpace(jsonString))
                {
                    Current = new PolicyInfo();

                    Log.Info("Config file is empty, no system-wide policies loaded.");
                }
                else
                {
                    Current = Deserialize(jsonString);

                    Log.Info("System-wide policies loaded successfully.");

                    // Log enabled settings
                    Log.Info($"System-wide policy - Appearance_Animations: {Current.Appearance_Animations?.ToString() ?? "Not set"}");
                    Log.Info($"System-wide policy - Update_CheckForUpdatesAtStartup: {Current.Update_CheckForUpdatesAtStartup?.ToString() ?? "Not set"}");
                    Log.Info($"System-wide policy - Profiles_FolderLocation: {Current.Profiles_FolderLocation ?? "Not set"}");
                    Log.Info($"System-wide policy - Settings_FolderLocation: {Current.Settings_FolderLocation ?? "Not set"}");
                }
            }
            catch (Exception ex)
            {
                Log.Error($"Failed to load system-wide policies from: {filePath}", ex);
                Current = new PolicyInfo();
            }
        }
        else
        {
            Log.Debug($"No system-wide policy file found at: {filePath}");
            Current = new PolicyInfo();
        }
    }

    /// <summary>
    ///     Method to deserialize the system-wide policies from the content of a config.json file.
    /// </summary>
    /// <param name="jsonString">Content of the config file.</param>
    /// <returns>Policies, empty for JSON <c>null</c>.</returns>
    public static PolicyInfo Deserialize(string jsonString)
    {
        return JsonSerializer.Deserialize<PolicyInfo>(jsonString, JsonOptions) ?? new PolicyInfo();
    }

    #endregion
}
