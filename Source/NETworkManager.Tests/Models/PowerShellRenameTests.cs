using System.Linq;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using NETworkManager.Models;
using NETworkManager.Models.Terminal;
using NETworkManager.Settings;
using Xunit;

namespace NETworkManager.Tests.Models;

// TODO (2028): Remove with PowerShellRename
public class PowerShellRenameTests
{
    [Fact]
    public void SettingsKeepTheirValues()
    {
        const string json = """
            {
              "Version": "2026.12.18.0",
              "General_ApplicationList": [
                { "Name": "PowerShell", "IsVisible": false, "IsDefault": false },
                { "Name": "PuTTY", "IsVisible": true, "IsDefault": true }
              ],
              "Appearance_PowerShellModifyGlobalProfile": true,
              "PowerShell_HostHistory": [ "PowerShell", "server-01" ],
              "PowerShell_Command": "Set-Location C:\\",
              "PowerShell_ExecutionPolicy": "Bypass"
            }
            """;

        var settings = SettingsManager.Deserialize(json);

        Assert.Equal([ApplicationName.Terminal, ApplicationName.PuTTY],
            settings.General_ApplicationList.Select(x => x.Name));
        Assert.False(settings.General_ApplicationList[0].IsVisible);
        Assert.True(settings.Appearance_TerminalModifyGlobalProfile);
        Assert.Equal(["PowerShell", "server-01"], settings.Terminal_HostHistory);
        Assert.Equal(@"Set-Location C:\", settings.Terminal_Command);
        Assert.Equal(ExecutionPolicy.Bypass, settings.Terminal_ExecutionPolicy);
    }

    [Fact]
    public void ProfilesKeepTheirValuesAndNames()
    {
        const string json = """
            {
              "Version": 4,
              "Groups": [
                {
                  "Name": "PowerShell",
                  "PowerShell_OverrideCommand": true,
                  "Profiles": [ { "Name": "PowerShell", "Host": "PowerShell_01", "PowerShell_Enabled": true } ]
                }
              ]
            }
            """;

        var group = JsonNode.Parse(PowerShellRename.UpgradeJson(json))!["Groups"]![0]!;
        var profile = group["Profiles"]![0]!;

        Assert.Equal("PowerShell", (string)group["Name"]);
        Assert.True((bool)group["Terminal_OverrideCommand"]);
        Assert.Null(group["PowerShell_OverrideCommand"]);
        Assert.Equal("PowerShell", (string)profile["Name"]);
        Assert.Equal("PowerShell_01", (string)profile["Host"]);
        Assert.True((bool)profile["Terminal_Enabled"]);
    }

    [Theory]
    [InlineData("""{ "Terminal_Command": "ls" }""")]
    [InlineData("""{ "Name": "PowerShell", "IsDefault": true }""")]
    [InlineData("""[ { "Host": "PowerShell_01" } ]""")]
    [InlineData("""{ "Profiles_GroupExpandState": { "Default.json": { "PowerShell_Servers": false } } }""")]
    public void ContentWithoutOldNamesIsNotChanged(string json)
    {
        Assert.Same(json, PowerShellRename.UpgradeJson(json));
    }

    [Fact]
    public void XmlElementsAreRenamed()
    {
        var document = XDocument.Parse(
            "<Groups><Group><Name>PowerShell_01</Name><PowerShell_Enabled>true</PowerShell_Enabled></Group></Groups>");

        PowerShellRename.UpgradeXml(document);

        Assert.Equal("<Groups><Group><Name>PowerShell_01</Name><Terminal_Enabled>true</Terminal_Enabled></Group></Groups>",
            document.ToString(SaveOptions.DisableFormatting));
    }

    [Theory]
    [InlineData("--application:PowerShell")]
    [InlineData("--application:terminal")]
    public void OldNameWorksAsCommandLineParameter(string parameter)
    {
        Assert.Equal(ApplicationName.Terminal, CommandLineManager.Parse([parameter]).Application);
    }
}
