using System;
using System.Linq;
using System.Text.Json.Nodes;
using System.Xml.Linq;

namespace NETworkManager.Models.Terminal;

/// <summary>
///     The tool "Terminal" was named "PowerShell" up to version 2026.12.18.1: renames the old names in the content of
///     settings and profile files before they are read (otherwise the values are lost and the settings can't be read).
/// </summary>
// TODO (2028): Remove the upgrade of PowerShell to Terminal (files of a version up to 2026.12.18.1): this class, its use in
// SettingsManager.Deserialize, ProfileManager (DeserializeFromJson, DeserializeFromXmlStream) and CommandLineManager,
// SettingsInfo.Terminal_ApplicationFilePath, the parameter previousFilePath of ConsoleManager.CreateInitialList (with
// IsStorePowerShell) and the tests. The Terminal settings of files that old are then lost, and a settings file with
// PowerShell in the application list can't be read.
public static class PowerShellRename
{
    /// <summary>
    ///     Old name of the tool, e.g. in the list of the applications or as command line parameter.
    /// </summary>
    public const string OldApplicationName = "PowerShell";

    private const string OldPrefix = "PowerShell_";
    private const string NewPrefix = "Terminal_";

    /// <summary>
    ///     Renames the old names in the content of a JSON file (settings or profiles).
    /// </summary>
    /// <param name="jsonString">Content of the file.</param>
    /// <returns>Content with the new names, the unchanged content if it has no old names.</returns>
    /// <exception cref="System.Text.Json.JsonException">The content is not valid.</exception>
    public static string UpgradeJson(string jsonString)
    {
        if (!jsonString.Contains(OldApplicationName, StringComparison.Ordinal))
            return jsonString;

        var root = JsonNode.Parse(jsonString);

        return RenameProperties(root) ? root.ToJsonString() : jsonString;
    }

    /// <summary>
    ///     Renames the old names in a profile file of an old version (XML).
    /// </summary>
    /// <param name="document">Content of the file.</param>
    public static void UpgradeXml(XDocument document)
    {
        foreach (var element in document.Descendants()
                     .Where(x => x.Name.LocalName.StartsWith(OldPrefix, StringComparison.Ordinal)).ToList())
            element.Name = element.Name.Namespace + (NewPrefix + element.Name.LocalName[OldPrefix.Length..]);
    }

    private static bool RenameProperties(JsonNode node)
    {
        var isChanged = false;

        switch (node)
        {
            case JsonArray array:
                foreach (var item in array)
                    isChanged |= RenameProperties(item);

                break;
            case JsonObject obj:
                foreach (var (name, value) in obj.ToList())
                {
                    // Only the names of the tools in the list: a host or profile can be named "PowerShell" too
                    if (name == "General_ApplicationList" && value is JsonArray applications)
                    {
                        foreach (var application in applications.OfType<JsonObject>()
                                     .Where(x => x["Name"]?.ToString() == OldApplicationName))
                        {
                            application["Name"] = nameof(ApplicationName.Terminal);
                            isChanged = true;
                        }

                        continue;
                    }

                    // The names of the profile groups are the keys
                    if (name == "Profiles_GroupExpandState")
                        continue;

                    var newName = GetNewName(name);

                    if (newName != null)
                    {
                        obj.Remove(name);
                        obj.TryAdd(newName, value);
                        isChanged = true;
                    }

                    isChanged |= RenameProperties(value);
                }

                break;
        }

        return isChanged;
    }

    private static string GetNewName(string name)
    {
        if (name == "Appearance_PowerShellModifyGlobalProfile")
            return "Appearance_TerminalModifyGlobalProfile";

        return name.StartsWith(OldPrefix, StringComparison.Ordinal) ? NewPrefix + name[OldPrefix.Length..] : null;
    }
}
