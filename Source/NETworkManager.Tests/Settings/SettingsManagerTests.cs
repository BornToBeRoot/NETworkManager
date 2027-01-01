using System;
using System.IO;
using System.Linq;
using NETworkManager.Settings;
using Xunit;

namespace NETworkManager.Tests.Settings;

public class SettingsManagerTests : IDisposable
{
    private static readonly Version ApplicationVersion = new(2026, 12, 19, 0);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"NETworkManager.Tests.{Guid.NewGuid()}");

    public SettingsManagerTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }

    private void WriteFile(string fileName, string content)
    {
        File.WriteAllText(Path.Combine(_folder, fileName), content);
    }

    [Theory]
    [InlineData("2026.12.18.0", true)]
    [InlineData("2026.12.19.0", true)]
    [InlineData("2027.1.10.0", true)]
    [InlineData("2026.12.17.0", false)]
    [InlineData("2026.11.15.0", false)]
    [InlineData("2023.3.7.0", false)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("not a version", false)]
    public void IsUpgradeable(string version, bool expected)
    {
        Assert.Equal(expected, SettingsManager.IsUpgradeable(version));
    }

    [Theory]
    [InlineData("2026.12.18.0", true)]
    [InlineData("2026.12.19.0", true)]
    [InlineData("2026.12.20.0", false)]
    [InlineData("2027.1.10.0", false)]
    [InlineData("2026.12.17.0", false)]
    [InlineData(null, false)]
    [InlineData("not a version", false)]
    public void IsRestorable(string version, bool expected)
    {
        Assert.Equal(expected, SettingsManager.IsRestorable(version, ApplicationVersion));
    }

    [Fact]
    public void GetBackupsReturnsTheRestorableBackupsNewestFirst()
    {
        WriteFile("20261218100000_Settings.json", """{ "Version": "2026.12.18.0" }""");
        WriteFile("20261219100000_Settings.json", """{ "Version": "2026.12.19.0", "WelcomeDialog_Show": false }""");

        // Newer than the application, older than the required release, damaged, no settings
        WriteFile("20261220100000_Settings.json", """{ "Version": "2027.1.1.0" }""");
        WriteFile("20261101100000_Settings.json", """{ "Version": "2026.11.1.0" }""");
        WriteFile("20261217100000_Settings.json", """{ "Version": "2026.12.18.0", """);
        WriteFile("20261216100000_Settings.json", "null");
        WriteFile("20261215100000_Settings.json", """{ "Version": 2026 }""");

        // Not a backup of the settings
        WriteFile("Settings.json", """{ "Version": "2026.12.19.0" }""");
        WriteFile("20261214100000_corrupted_Settings.json", """{ "Version": "2026.12.19.0" }""");
        WriteFile("20261213100000_Settings.json.tmp", """{ "Version": "2026.12.19.0" }""");

        var backups = SettingsManager.GetBackups(_folder, ApplicationVersion);

        Assert.Equal(["20261219100000_Settings.json", "20261218100000_Settings.json"],
            backups.Select(backup => Path.GetFileName(backup.FilePath)));
        Assert.Equal(new DateTime(2026, 12, 19, 10, 0, 0), backups[0].Timestamp);
        Assert.Equal("2026.12.19.0", backups[0].Version);
    }

    [Fact]
    public void GetBackupsReturnsNothingWithoutFolder()
    {
        Assert.Empty(SettingsManager.GetBackups(Path.Combine(_folder, "Backups"), ApplicationVersion));
    }

    [Fact]
    public void SetDefaultListsSetsTheListsWithIds()
    {
        var settings = new SettingsInfo();

        SettingsManager.SetDefaultLists(settings);

        Assert.NotEmpty(settings.General_ApplicationList);
        Assert.NotEmpty(settings.IPScanner_CustomCommands);
        Assert.NotEmpty(settings.PortScanner_PortProfiles);
        Assert.NotEmpty(settings.PingMonitor_PortProfiles);
        Assert.NotEmpty(settings.MDNSDiscovery_ServiceTypeProfiles);
        Assert.NotEmpty(settings.DNSLookup_DNSServers);
        Assert.NotEmpty(settings.SNMP_OidProfiles);
        Assert.NotEmpty(settings.SNTPLookup_SNTPServers);

        // Changes of the lists mark the settings as changed (the collections are hooked)
        settings.SettingsChanged = false;
        settings.PortScanner_PortProfiles.RemoveAt(0);

        Assert.True(settings.SettingsChanged);
    }

    [Fact]
    public void SerializeAndDeserializeKeepAllSettings()
    {
        // Every setting must survive a save and load (e.g. a new type without a parameterless constructor or setter)
        var settings = new SettingsInfo { Version = "2026.12.19.0", Profiles_FolderLocation = @"D:\Profiles" };
        SettingsManager.SetDefaultLists(settings);

        var json = SettingsManager.Serialize(settings);
        var deserialized = SettingsManager.Deserialize(json);

        Assert.Equal(json, SettingsManager.Serialize(deserialized));
        Assert.Equal(@"D:\Profiles", deserialized.Profiles_FolderLocation);
    }

    [Fact]
    public void OldSubnetCalculatorHistoryIsReadButNotWrittenAsNull()
    {
        // A previous version that reads the upgraded file would use null instead of its empty list and crash
        Assert.DoesNotContain("SubnetCalculator_WideSubnet_",
            SettingsManager.Serialize(new SettingsInfo { Version = "2027.1.1.0" }));

        // Still read for the upgrade
        var settings = SettingsManager.Deserialize(
            "{ \"Version\": \"2026.12.27.0\", \"SubnetCalculator_WideSubnet_Subnet1\": [ \"10.0.0.0/24\" ] }");

        Assert.Equal(["10.0.0.0/24"], settings.SubnetCalculator_WideSubnet_Subnet1);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{ \"Version\": ")]
    [InlineData("{}")]
    [InlineData("{ \"WelcomeDialog_Show\": false }")]
    [InlineData("{ \"Version\": \"\" }")]
    [InlineData("{ \"Version\": \"not a version\" }")]
    public void DeserializeThrowsForAFileWithoutSettings(string json)
    {
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => SettingsManager.Deserialize(json));
    }

    [Fact]
    public void SettingsBeforeTheMinimumVersionWithRemovedValuesAreDetected()
    {
        // 2026.11.15.0 and older still have "DiscoveryProtocol" (removed) in the application list: they can't be
        // deserialized, but must be recognized as old settings (asked to reset), not as a damaged file
        const string json = """
            {
              "Version": "2026.11.15.0",
              "General_ApplicationList": [ { "Name": "DiscoveryProtocol", "IsVisible": true, "IsDefault": false } ]
            }
            """;

        Assert.ThrowsAny<System.Text.Json.JsonException>(() => SettingsManager.Deserialize(json));
        Assert.True(SettingsManager.IsFromVersionBeforeMinimum(json));
    }

    // TODO (2028): Remove with SettingsManager.ReadLegacySettings (XML settings of a version before 2026.2.22.0)
    [Fact]
    public void ReadLegacySettingsReadsTheVersionAndTheProfilesLocation()
    {
        WriteFile("Settings.xml", """
            <?xml version="1.0" encoding="utf-8"?>
            <SettingsInfo xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema">
              <Version>2025.10.18.0</Version>
              <Profiles_FolderLocation>D:\Profiles</Profiles_FolderLocation>
              <Settings_MaximumNumberOfBackups>30</Settings_MaximumNumberOfBackups>
              <Profiles_MaximumNumberOfBackups>60</Profiles_MaximumNumberOfBackups>
              <WelcomeDialog_Show>false</WelcomeDialog_Show>
            </SettingsInfo>
            """);

        var settings = SettingsManager.ReadLegacySettings(Path.Combine(_folder, "Settings.xml"));

        Assert.Equal("2025.10.18.0", settings.Version);
        Assert.Equal(@"D:\Profiles", settings.Profiles_FolderLocation);
        Assert.Equal(30, settings.Settings_MaximumNumberOfBackups);
        Assert.Equal(60, settings.Profiles_MaximumNumberOfBackups);
        Assert.False(SettingsManager.IsUpgradeable(settings.Version));
    }

    [Fact]
    public void ReadSettingsKeptByResetReadsThemFromSettingsThatCantBeDeserialized()
    {
        const string json = """
            {
              "Version": "2026.11.15.0",
              "Profiles_FolderLocation": "D:\\Profiles",
              "Settings_MaximumNumberOfBackups": 30,
              "Profiles_MaximumNumberOfBackups": 60,
              "General_ApplicationList": [ { "Name": "DiscoveryProtocol", "IsVisible": true, "IsDefault": false } ]
            }
            """;

        var settings = SettingsManager.ReadSettingsKeptByReset(json);

        Assert.Equal("2026.11.15.0", settings.Version);
        Assert.Equal(@"D:\Profiles", settings.Profiles_FolderLocation);
        Assert.Equal(30, settings.Settings_MaximumNumberOfBackups);
        Assert.Equal(60, settings.Profiles_MaximumNumberOfBackups);
    }

    [Theory]
    [InlineData("""{ "Version": "2026.11.15.0", "Settings_MaximumNumberOfBackups": "30" }""")]
    [InlineData("""{ "Version": "2026.11.15.0" }""")]
    [InlineData("""{ "Version": "2026.11.15.0", """)]
    [InlineData("")]
    public void ReadSettingsKeptByResetUsesTheDefaultsForMissingValues(string json)
    {
        var settings = SettingsManager.ReadSettingsKeptByReset(json);

        Assert.Equal(GlobalStaticConfiguration.Settings_MaximumNumberOfBackups, settings.Settings_MaximumNumberOfBackups);
        Assert.Equal(GlobalStaticConfiguration.Profiles_MaximumNumberOfBackups, settings.Profiles_MaximumNumberOfBackups);
        Assert.Null(settings.Profiles_FolderLocation);
    }

    // TODO (2028): Remove with SettingsManager.ReadLegacySettings (XML settings of a version before 2026.2.22.0)
    [Theory]
    [InlineData("<SettingsInfo><Version>2025.10.18.0</Version>")]
    [InlineData("<SettingsInfo><WelcomeDialog_Show>false</WelcomeDialog_Show></SettingsInfo>")]
    [InlineData("<SettingsInfo><Version>not a version</Version></SettingsInfo>")]
    [InlineData("")]
    public void ReadLegacySettingsReturnsNullForDamagedFiles(string xml)
    {
        WriteFile("Settings.xml", xml);

        Assert.Null(SettingsManager.ReadLegacySettings(Path.Combine(_folder, "Settings.xml")));
    }

    [Theory]
    [InlineData("""{ "Version": "2026.12.18.0" }""")]
    [InlineData("""{ "Version": "not a version" }""")]
    [InlineData("""{ "Version": "2026.11.15.0", """)]
    [InlineData("")]
    public void IsFromVersionBeforeMinimumIsFalseForCurrentOrDamagedSettings(string json)
    {
        Assert.False(SettingsManager.IsFromVersionBeforeMinimum(json));
    }

    [Fact]
    public void ContainsSettingsFile()
    {
        Assert.False(SettingsManager.ContainsSettingsFile(_folder));
        Assert.False(SettingsManager.ContainsSettingsFile(Path.Combine(_folder, "Missing")));

        // Only the settings file counts (not a backup or the local settings)
        WriteFile("20261219100000_Settings.json", "{}");
        WriteFile("LocalSettings.json", "{}");

        Assert.False(SettingsManager.ContainsSettingsFile(_folder));

        WriteFile(SettingsManager.GetSettingsFileName(), "{}");

        Assert.True(SettingsManager.ContainsSettingsFile(_folder));
    }
}
