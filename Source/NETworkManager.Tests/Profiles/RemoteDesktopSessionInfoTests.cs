using System;
using System.Linq;
using System.Reflection;
using NETworkManager.Models.RemoteDesktop;
using NETworkManager.Profiles;
using NETworkManager.Utilities;
using Xunit;
using RemoteDesktopProfile = NETworkManager.Profiles.Application.RemoteDesktop;

namespace NETworkManager.Tests.Profiles;

/// <summary>
///     Options of a remote desktop session: profile, then group, otherwise the default settings.
/// </summary>
public class RemoteDesktopSessionInfoTests
{
    /// <summary>
    ///     Override option and option (without "RemoteDesktop_"), option of the session, values of the profile and group
    ///     (the default is neither of them).
    /// </summary>
    public static TheoryData<string, string, string, object, object> Options => new()
    {
        { "OverrideAdminSession", "AdminSession", "AdminSession", true, true },
        { "OverridePort", "Port", "Port", 3390, 3391 },
        { "OverrideDisplay", "AdjustScreenAutomatically", "AdjustScreenAutomatically", true, true },
        { "OverrideDisplay", "UseCurrentViewSize", "UseCurrentViewSize", true, true },
        { "OverrideDisplay", "ScreenWidth", "DesktopWidth", 1024, 1366 },
        { "OverrideDisplay", "ScreenHeight", "DesktopHeight", 700, 900 },
        { "OverrideColorDepth", "ColorDepth", "ColorDepth", 16, 24 },
        { "OverrideViewOnly", "ViewOnly", "ViewOnly", true, true },
        { "OverrideCredSspSupport", "EnableCredSspSupport", "EnableCredSspSupport", true, true },
        { "OverrideAuthenticationLevel", "AuthenticationLevel", "AuthenticationLevel", 1u, 3u },
        { "OverrideGatewayServer", "EnableGatewayServer", "EnableGatewayServer", true, true },
        { "OverrideGatewayServer", "GatewayServerHostname", "GatewayServerHostname", "profile", "group" },
        {
            "OverrideGatewayServer", "GatewayServerBypassLocalAddresses", "GatewayServerBypassLocalAddresses",
            true, true
        },
        {
            "OverrideGatewayServer", "GatewayServerLogonMethod", "GatewayServerLogonMethod",
            GatewayUserSelectedCredsSource.Smartcard, GatewayUserSelectedCredsSource.Any
        },
        {
            "OverrideGatewayServer", "GatewayServerShareCredentialsWithRemoteComputer", "GatewayServerShareCredentialsWithRemoteComputer",
            true, true
        },
        { "OverrideGatewayServer", "UseGatewayServerCredentials", "UseGatewayServerCredentials", true, true },
        { "OverrideGatewayServer", "GatewayServerUsername", "GatewayServerUsername", "profile", "group" },
        { "OverrideGatewayServer", "GatewayServerDomain", "GatewayServerDomain", "profile", "group" },
        {
            "OverrideAudioRedirectionMode", "AudioRedirectionMode", "AudioRedirectionMode",
            AudioRedirectionMode.PlayOnRemoteComputer, AudioRedirectionMode.DoNotPlay
        },
        {
            "OverrideAudioCaptureRedirectionMode", "AudioCaptureRedirectionMode", "AudioCaptureRedirectionMode",
            AudioCaptureRedirectionMode.DoNotRecord, AudioCaptureRedirectionMode.DoNotRecord
        },
        {
            "OverrideApplyWindowsKeyCombinations", "KeyboardHookMode", "KeyboardHookMode",
            KeyboardHookMode.OnTheRemoteComputer, KeyboardHookMode.OnTheRemoteComputer
        },
        { "OverrideRedirectClipboard", "RedirectClipboard", "RedirectClipboard", true, true },
        { "OverrideRedirectDevices", "RedirectDevices", "RedirectDevices", true, true },
        { "OverrideRedirectDrives", "RedirectDrives", "RedirectDrives", true, true },
        { "OverrideRedirectPorts", "RedirectPorts", "RedirectPorts", true, true },
        { "OverrideRedirectSmartcards", "RedirectSmartCards", "RedirectSmartCards", true, true },
        { "OverrideRedirectPrinters", "RedirectPrinters", "RedirectPrinters", true, true },
        { "OverridePersistentBitmapCaching", "PersistentBitmapCaching", "PersistentBitmapCaching", true, true },
        {
            "OverrideReconnectIfTheConnectionIsDropped", "ReconnectIfTheConnectionIsDropped", "ReconnectIfTheConnectionIsDropped",
            true, true
        },
        {
            "OverrideNetworkConnectionType", "NetworkConnectionType", "NetworkConnectionType",
            NetworkConnectionType.LAN, NetworkConnectionType.WAN
        },
        { "OverrideNetworkConnectionType", "DesktopBackground", "DesktopBackground", true, true },
        { "OverrideNetworkConnectionType", "FontSmoothing", "FontSmoothing", true, true },
        { "OverrideNetworkConnectionType", "DesktopComposition", "DesktopComposition", true, true },
        {
            "OverrideNetworkConnectionType", "ShowWindowContentsWhileDragging", "ShowWindowContentsWhileDragging",
            true, true
        },
        { "OverrideNetworkConnectionType", "MenuAndWindowAnimation", "MenuAndWindowAnimation", true, true },
        { "OverrideNetworkConnectionType", "VisualStyles", "VisualStyles", true, true }
    };

    [Theory]
    [MemberData(nameof(Options))]
    public void Option_ProfileThenGroupThenDefault(string overrideOption, string option, string sessionOption,
        object profileValue, object groupValue)
    {
        // An option that is not overridden has no effect
        Assert.Equal(GetDefault(sessionOption), Resolve(false, false, profileValue));

        Assert.Equal(groupValue, Resolve(false, true, profileValue));
        Assert.Equal(profileValue, Resolve(true, false, profileValue));
        Assert.Equal(profileValue, Resolve(true, true, profileValue));

        // A profile can also turn off an option of the group
        if (profileValue is bool)
            Assert.Equal(false, Resolve(true, true, false));

        return;

        object Resolve(bool profileOverrides, bool groupOverrides, object value)
        {
            var profile = new ProfileInfo();
            var group = new GroupInfo("Group");

            Set(profile, overrideOption, profileOverrides);
            Set(profile, option, value);
            Set(group, overrideOption, groupOverrides);
            Set(group, option, groupValue);

            var info = new RemoteDesktopSessionInfo();

            RemoteDesktopProfile.Apply(info, profile, group);

            return Get(info, sessionOption);
        }
    }

    [Theory]
    [InlineData(false, 1280, 768)]
    [InlineData(true, 1111, 999)]
    public void Display_FixedOrCustomScreenSize(bool useCustomScreenSize, int width, int height)
    {
        var profile = new ProfileInfo
        {
            RemoteDesktop_OverrideDisplay = true,
            RemoteDesktop_UseCustomScreenSize = useCustomScreenSize,
            RemoteDesktop_ScreenWidth = 1280,
            RemoteDesktop_ScreenHeight = 768,
            RemoteDesktop_CustomScreenWidth = 1111,
            RemoteDesktop_CustomScreenHeight = 999
        };

        var info = new RemoteDesktopSessionInfo();

        RemoteDesktopProfile.Apply(info, profile, new GroupInfo("Group"));

        Assert.Equal(width, info.DesktopWidth);
        Assert.Equal(height, info.DesktopHeight);
    }

    [Theory]
    [InlineData(true, true, "profile")]
    [InlineData(true, false, "profile")]
    [InlineData(false, true, "group")]
    [InlineData(false, false, null)]
    public void Credentials_ProfileThenGroup(bool profileCredentials, bool groupCredentials, string expected)
    {
        var profile = new ProfileInfo
        {
            RemoteDesktop_Host = "server-01",
            RemoteDesktop_UseCredentials = profileCredentials,
            RemoteDesktop_Username = "profile",
            RemoteDesktop_Domain = "profile",
            RemoteDesktop_Password = SecureStringHelper.ConvertToSecureString("profile")
        };

        var group = new GroupInfo("Group")
        {
            RemoteDesktop_UseCredentials = groupCredentials,
            RemoteDesktop_Username = "group",
            RemoteDesktop_Domain = "group",
            RemoteDesktop_Password = SecureStringHelper.ConvertToSecureString("group")
        };

        var info = new RemoteDesktopSessionInfo();

        RemoteDesktopProfile.Apply(info, profile, group);

        Assert.Equal("server-01", info.Hostname);
        Assert.Equal(expected != null, info.UseCredentials);
        Assert.Equal(expected, info.Username);
        Assert.Equal(expected, info.Domain);
        Assert.Equal(expected, info.Password == null ? null : SecureStringHelper.ConvertToString(info.Password));
    }

    [Theory]
    [InlineData(typeof(ProfileInfo))]
    [InlineData(typeof(GroupInfo))]
    public void CopiesKeepAllOptions(Type type)
    {
        var properties = type.GetProperties().Where(x => x.Name.StartsWith("RemoteDesktop_") && x.CanWrite).ToList();

        Assert.NotEmpty(properties);

        // One after the other, so that the source of a value is unique
        foreach (var property in properties)
        {
            var original = Create();
            var value = GetOtherValue(property.PropertyType, property.GetValue(original));

            property.SetValue(original, value);

            var copy = Activator.CreateInstance(type, original);

            Assert.True(Equals(value, property.GetValue(copy)), property.Name);
        }

        return;

        object Create()
        {
            return type == typeof(ProfileInfo) ? new ProfileInfo() : new GroupInfo("Group");
        }
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void Upgrade_AdminSessionIsKept(int version, bool expected)
    {
        var data = Upgrade(version,
            new GroupInfo("Group") { RemoteDesktop_AdminSession = true },
            new ProfileInfo { RemoteDesktop_AdminSession = true });

        var group = data.Groups.Single();

        Assert.Equal(expected, group.RemoteDesktop_OverrideAdminSession);
        Assert.Equal(expected, group.Profiles.Single().RemoteDesktop_OverrideAdminSession);
    }

    [Fact]
    public void Upgrade_AdminSessionThatIsOffIsNotOverridden()
    {
        var group = Upgrade(3, new GroupInfo("Group"), new ProfileInfo()).Groups.Single();

        Assert.False(group.RemoteDesktop_OverrideAdminSession);
        Assert.False(group.Profiles.Single().RemoteDesktop_OverrideAdminSession);
    }

    [Theory]
    [InlineData(3, false, true)]
    [InlineData(3, true, false)]
    [InlineData(4, false, false)]
    public void Upgrade_CredSspIsOnUnlessOverridden(int version, bool isOverridden, bool expected)
    {
        var data = Upgrade(version,
            new GroupInfo("Group")
            {
                RemoteDesktop_OverrideCredSspSupport = isOverridden, RemoteDesktop_EnableCredSspSupport = false
            },
            new ProfileInfo
            {
                RemoteDesktop_OverrideCredSspSupport = isOverridden, RemoteDesktop_EnableCredSspSupport = false
            });

        var group = data.Groups.Single();

        Assert.Equal(expected, group.RemoteDesktop_EnableCredSspSupport);
        Assert.Equal(expected, group.Profiles.Single().RemoteDesktop_EnableCredSspSupport);
    }

    private static ProfileFileData Upgrade(int version, GroupInfo group, ProfileInfo profile)
    {
        group.Profiles.Add(profile);

        var data = new ProfileFileData { Version = version };

        data.Groups.Add(group);
        data.Upgrade();

        return data;
    }

    private static object GetOtherValue(Type type, object value)
    {
        if (type == typeof(bool))
            return !(bool)value;

        if (type == typeof(int))
            return (int)value + 1;

        if (type == typeof(uint))
            return (uint)value + 1;

        if (type == typeof(string))
            return "other";

        if (type.IsEnum)
            return Enum.GetValues(type).Cast<object>().First(x => !Equals(x, value));

        return SecureStringHelper.ConvertToSecureString("other");
    }

    private static object GetDefault(string sessionOption)
    {
        return Get(new RemoteDesktopSessionInfo(), sessionOption);
    }

    private static object Get(object instance, string name)
    {
        return GetProperty(instance, name).GetValue(instance);
    }

    private static void Set(object instance, string option, object value)
    {
        GetProperty(instance, $"RemoteDesktop_{option}").SetValue(instance, value);
    }

    private static PropertyInfo GetProperty(object instance, string name)
    {
        return instance.GetType().GetProperty(name) ?? throw new ArgumentException($"{name} not found.", nameof(name));
    }
}
