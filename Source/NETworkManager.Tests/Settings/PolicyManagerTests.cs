using System.Text.Json;
using NETworkManager.Settings;
using Xunit;

namespace NETworkManager.Tests.Settings;

public class PolicyManagerTests
{
    [Fact]
    public void ReadsAllPolicies()
    {
        var policies = PolicyManager.Deserialize("""
            {
              "Appearance_Animations": false,
              "Profiles_FolderLocation": "\\\\Server\\Shared\\NETworkManager\\Profiles",
              "Settings_FolderLocation": "%UserProfile%\\NETworkManager\\Settings",
              "Update_CheckForUpdatesAtStartup": false
            }
            """);

        Assert.False(policies.Appearance_Animations);
        Assert.Equal(@"\\Server\Shared\NETworkManager\Profiles", policies.Profiles_FolderLocation);
        Assert.Equal(@"%UserProfile%\NETworkManager\Settings", policies.Settings_FolderLocation);
        Assert.False(policies.Update_CheckForUpdatesAtStartup);
    }

    [Fact]
    public void AllowsTrailingCommaAndComments()
    {
        var policies = PolicyManager.Deserialize("""
            {
              // Managed by IT
              "Update_CheckForUpdatesAtStartup": false, /* no update check */
            }
            """);

        Assert.False(policies.Update_CheckForUpdatesAtStartup);
        Assert.Null(policies.Appearance_Animations);
    }

    [Fact]
    public void ReadsJsonNullAsNoPolicies()
    {
        var policies = PolicyManager.Deserialize("null");

        Assert.Null(policies.Settings_FolderLocation);
    }

    [Fact]
    public void ThrowsForWrongType()
    {
        Assert.Throws<JsonException>(() => PolicyManager.Deserialize("""{ "Appearance_Animations": "Off" }"""));
    }
}
