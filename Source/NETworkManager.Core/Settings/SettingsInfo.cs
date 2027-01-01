using DnsClient;
using Lextm.SharpSnmpLib.Messaging;
using NETworkManager.Models;
using NETworkManager.Models.Appearance;
using NETworkManager.Models.Export;
using NETworkManager.Models.Network;
using NETworkManager.Models.Terminal;
using NETworkManager.Models.PuTTY;
using NETworkManager.Models.RDAP;
using NETworkManager.Models.RemoteDesktop;
using NETworkManager.Utilities;
using NETworkManager.Utilities.ActiveDirectory;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

// ReSharper disable InconsistentNaming

namespace NETworkManager.Settings;

/// <summary>
/// Represents the application settings, user preferences, and configuration data for all supported features and
/// modules. Supports property change notification for data binding and persistence scenarios.
/// </summary>
/// <remarks>The <see cref="SettingsInfo" /> class provides a centralized container for storing and managing user-configurable
/// options, operational parameters, and history collections for various application modules, such as network tools,
/// remote access, and calculators. It implements the INotifyPropertyChanged interface to enable data binding and
/// automatic UI updates when settings change. Most properties raise the PropertyChanged event when modified, allowing
/// consumers to track changes and persist settings as needed. This class is typically used as the main settings model
/// in applications that require user customization and state management across sessions.</remarks>
public class SettingsInfo : INotifyPropertyChanged
{
    /// <summary>
    /// Occurs when a property value changes.
    /// </summary>
    /// <remarks>This event is typically used to notify subscribers that a property value has been updated. It
    /// is commonly implemented in classes that support data binding or need to signal changes to property
    /// values.</remarks>
    public event PropertyChangedEventHandler PropertyChanged;

    /// <summary>
    /// Helper method to raise the <see cref="PropertyChanged" /> event.
    /// </summary>
    /// <param name="propertyName">Name of the property that changed.</param>
    private void OnPropertyChanged([CallerMemberName] string propertyName = null)
    {
        SettingsChanged = true;

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    #region Variables

    [JsonIgnore] public bool SettingsChanged { get; set; }

    /// <summary>
    /// Determines if the welcome dialog should be shown on application start.
    /// </summary>
    public bool WelcomeDialog_Show
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = true;

    /// <summary>
    /// Indicates if the update dialog should be shown on application start.
    /// Usually this is set to true if the application has been updated to a new version.
    /// </summary>
    public bool UpgradeDialog_Show
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Version of the settings file. Should be identical to the version of the application.
    /// It is used to determine if the settings file needs to be updated.
    /// </summary>
    public string Version
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Stores the date of the last backup of the settings file.
    /// </summary>
    public DateTime LastBackup
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = DateTime.MinValue;

    #region General

    // General   

    public ObservableSetCollection<ApplicationInfo> General_ApplicationList
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public int General_BackgroundJobInterval
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.General_BackgroundJobInterval;

    public int General_HistoryListEntries
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.General_HistoryListEntries;

    // Profile (shared across all tools with a profile panel)

    public bool Profile_ExpandView
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Profile_ExpandProfileView;

    public double Profile_Width
    {
        get;
        set
        {
            if (Math.Abs(value - field) < GlobalStaticConfiguration.FloatPointFix)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Profile_DefaultWidthExpanded;

    // Window

    public bool Window_ConfirmClose
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool Window_MinimizeInsteadOfTerminating
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool Window_MultipleInstances
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool Window_MinimizeToTrayInsteadOfTaskbar
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool Window_DynamicTabWidth
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int Window_MaxTabWidth
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Window_MaxTabWidth;

    // TrayIcon

    public bool TrayIcon_AlwaysShowIcon
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    // SplashScreen

    public bool SplashScreen_Enabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.SplashScreen_Enabled;

    // Appearance

    public string Appearance_Theme
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Appearance_Theme;

    public string Appearance_Accent
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Appearance_Accent;

    public bool Appearance_UseCustomTheme
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Appearance_UseCustomTheme;

    public string Appearance_CustomThemeName
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public AccentGlowIntensity Appearance_AccentGlowIntensity
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Appearance_AccentGlowIntensity;

    public bool Appearance_UseTransparency
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Appearance_UseTransparency;

    public int Appearance_Transparency
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Appearance_Transparency;

    public AnimationMode Appearance_Animations
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Appearance_Animations;

    public bool Appearance_TerminalModifyGlobalProfile
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    // Localization

    public string Localization_CultureCode
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    // Network

    public bool Network_UseCustomDNSServer
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ObservableCollection<ServerConnectionInfo> Network_CustomDNSServers
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public bool Network_AddDNSSuffix
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Network_AddDNSSuffix;

    public bool Network_UseCustomDNSSuffix
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string Network_CustomDNSSuffix
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool Network_ResolveHostnamePreferIPv4
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Network_ResolveHostnamePreferIPv4;

    // Status

    public bool Status_ShowWindowOnNetworkChange
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Status_ShowWindowOnNetworkChange;

    public int Status_WindowCloseTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Status_WindowCloseTime;

    // Autostart

    public bool Autostart_StartMinimizedInTray
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    // HotKey

    public bool HotKey_ShowWindowEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int HotKey_ShowWindowKey
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.HotKey_ShowWindowKey;

    public int HotKey_ShowWindowModifier
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.HotKey_ShowWindowModifier;

    public bool HotKey_RunCommandEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int HotKey_RunCommandKey
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.HotKey_RunCommandKey;

    public int HotKey_RunCommandModifier
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.HotKey_RunCommandModifier;

    // Update

    public bool Update_CheckForUpdatesAtStartup
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Update_CheckForUpdatesAtStartup;

    public bool Update_CheckForPreReleases
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Update_CheckForPreReleases;

    // Profiles

    public string Profiles_FolderLocation
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string Profiles_LastSelected
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Persisted collapsed/expanded state of profile groups, shared across all tools. Outer key is the
    /// full profile file path, inner key is the group name. Mutated in place by callers - since nested
    /// dictionary mutations don't raise <see cref="PropertyChanged" />, callers must explicitly set
    /// <see cref="SettingsChanged" /> themselves.
    /// </summary>
    public Dictionary<string, Dictionary<string, bool>> Profiles_GroupExpandState
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = [];

    public bool Profiles_IsDailyBackupEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Profiles_IsDailyBackupEnabled;

    public int Profiles_MaximumNumberOfBackups
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Profiles_MaximumNumberOfBackups;

    public string Profiles_ImportActiveDirectorySearchBase
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string Profiles_ImportActiveDirectoryServer
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int Profiles_ImportActiveDirectoryPort
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Profiles_ImportActiveDirectoryUseSsl ?
        GlobalStaticConfiguration.Profiles_ImportActiveDirectoryPort_Ldaps :
        GlobalStaticConfiguration.Profiles_ImportActiveDirectoryPort_Ldap;

    public bool Profiles_ImportActiveDirectoryUseSsl
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Profiles_ImportActiveDirectoryUseSsl;

    public bool Profiles_ImportActiveDirectoryExcludeDisabledAccounts
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Profiles_ImportActiveDirectoryExcludeDisabledAccounts;

    public ActiveDirectoryAuthenticationMode Profiles_ImportActiveDirectoryAuthMode
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Profiles_ImportActiveDirectoryAuthMode;

    public string Profiles_ImportActiveDirectoryAdditionalFilter
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string Profiles_ImportCsvLastFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    // Settings

    public bool Settings_IsDailyBackupEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Settings_IsDailyBackupEnabled;

    public int Settings_MaximumNumberOfBackups
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Settings_MaximumNumberOfBackups;

    #endregion

    #region Others

    // Application view       

    public bool ExpandApplicationView
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    // Run command

    public ObservableCollection<string> RunCommand_History
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public int RunCommand_HistoryEntries
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RunCommand_HistoryEntries;

    public bool RunCommand_SuggestClipboard
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RunCommand_ShowKeyHints
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RunCommand_ShowKeyHints;

    #endregion

    #region Dashboard

    public string Dashboard_PublicIPv4Address
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Dashboard_PublicIPv4Address;

    public string Dashboard_PublicIPv6Address
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Dashboard_PublicIPv6Address;

    public bool Dashboard_PingPublicIPAddress
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Dashboard_PingPublicIPAddress;

    public bool Dashboard_CheckPublicIPAddress
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Dashboard_CheckPublicIPAddress;

    public bool Dashboard_UseCustomPublicIPv4AddressAPI
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string Dashboard_CustomPublicIPv4AddressAPI
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool Dashboard_UseCustomPublicIPv6AddressAPI
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string Dashboard_CustomPublicIPv6AddressAPI
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool Dashboard_CheckIPApiIPGeolocation
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Dashboard_CheckIPApiIPGeolocation;

    public bool Dashboard_CheckIPApiDNSResolver
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Dashboard_CheckIPApiDNSResolver;

    public bool Dashboard_CheckLatency
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Dashboard_CheckLatency;

    // Not "Dashboard_LatencyPosition" (pre-release, next to the speed test): a saved old value must not fail the
    // settings file, the old key is ignored
    public DashboardWidgetPosition Dashboard_LatencyWidgetPosition
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Dashboard_LatencyWidgetPosition;

    public int Dashboard_LatencyInterval
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Dashboard_LatencyInterval;

    public bool Dashboard_LatencyPingGateway
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Dashboard_LatencyPingGateway;

    public ObservableCollection<LatencyTargetInfo> Dashboard_LatencyTargets
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [.. GlobalStaticConfiguration.Dashboard_LatencyTargets];

    public bool Dashboard_ShowNetworkConnectionWidget
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Dashboard_ShowNetworkConnectionWidget;

    public bool Dashboard_ShowWiFiWidget
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Dashboard_ShowWiFiWidget;

    public DashboardWidgetPosition Dashboard_WiFiWidgetPosition
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Dashboard_WiFiWidgetPosition;

    public bool Dashboard_ShowLatencyWidget
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Dashboard_ShowLatencyWidget;

    public bool Dashboard_ShowSpeedTestWidget
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Dashboard_ShowSpeedTestWidget;

    public bool Dashboard_ShowIPGeolocationWidget
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Dashboard_ShowIPGeolocationWidget;

    public bool Dashboard_ShowDNSResolverWidget
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Dashboard_ShowDNSResolverWidget;

    #endregion

    #region Network Interface

    public string NetworkInterface_InterfaceId
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string NetworkInterface_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType NetworkInterface_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.NetworkInterface_ExportFileType;

    /// <summary>
    /// Gets or sets the bandwidth chart time window in seconds.
    /// </summary>
    public int NetworkInterface_BandwidthChartTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.NetworkInterface_BandwidthChartTime;

    #endregion

    #region WiFi

    public string WiFi_InterfaceId
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool WiFi_Show2dot4GHzNetworks
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.WiFi_Show2dot4GHzNetworks;

    public bool WiFi_Show5GHzNetworks
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.WiFi_Show5GHzNetworks;

    public bool WiFi_Show6GHzNetworks
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.WiFi_Show6GHzNetworks;

    public bool WiFi_AutoRefreshEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public AutoRefreshTimeInfo WiFi_AutoRefreshTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.WiFi_AutoRefreshTime;

    /// <summary>
    ///     Show a notification when an automatic refresh found changes.
    /// </summary>
    public bool WiFi_ShowNotificationPopup
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.WiFi_ShowNotificationPopup;

    /// <summary>
    ///     Play a sound when an automatic refresh found changes.
    /// </summary>
    public bool WiFi_NotificationSound
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.WiFi_NotificationSound;

    /// <summary>
    ///     Seconds until the notification of an automatic refresh is closed.
    /// </summary>
    public int WiFi_NotificationCloseTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.WiFi_NotificationCloseTime;

    public string WiFi_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType WiFi_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.WiFi_ExportFileType;

    #endregion

    #region IPScanner

    public bool IPScanner_ShowAllResults
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool IPScanner_ExpandHostView
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_ExpandHostView;

    /// <summary>
    ///     Interval of "Automatically scan every" (the checkbox is per tab and not saved, see the view model).
    /// </summary>
    public AutoRefreshTimeInfo IPScanner_AutoRefreshTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_AutoRefreshTime;

    /// <summary>
    ///     Show a notification when a repeated scan found changes.
    /// </summary>
    public bool IPScanner_ShowNotificationPopup
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_ShowNotificationPopup;

    /// <summary>
    ///     Play a sound when a repeated scan found changes.
    /// </summary>
    public bool IPScanner_NotificationSound
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_NotificationSound;

    /// <summary>
    ///     Seconds until the notification of a repeated scan is closed.
    /// </summary>
    public int IPScanner_NotificationCloseTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_NotificationCloseTime;

    public bool IPScanner_ICMPEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_ICMPEnabled;

    public int IPScanner_ICMPTimeout
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_ICMPTimeout;

    public int IPScanner_ICMPAttempts
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_ICMPAttempts;

    public int IPScanner_ICMPBuffer
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_ICMPBuffer;

    public bool IPScanner_OSGuessEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_OSGuessEnabled;

    public ObservableCollection<string> IPScanner_HostHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public bool IPScanner_ResolveHostname
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_ResolveHostname;

    public bool IPScanner_PortScanEnabled
    {
        get;
        set
        {
            if (value == IPScanner_PortScanEnabled)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_PortScanEnabled;

    public string IPScanner_PortScanPorts
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_PortScanPorts;

    public int IPScanner_PortScanTimeout
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_PortScanTimeout;

    public int IPScanner_PortScanAttempts
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_PortScanAttempts;

    public bool IPScanner_ARPEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_ARPEnabled;

    public bool IPScanner_NetBIOSEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_NetBIOSEnabled;

    public int IPScanner_NetBIOSTimeout
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_NetBIOSTimeout;

    public bool IPScanner_ResolveMACAddress
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_ResolveMACAddress;

    public bool IPScanner_MDNSEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_MDNSEnabled;

    public int IPScanner_MDNSTimeout
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_MDNSTimeout;

    public bool IPScanner_WebPageEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_WebPageEnabled;

    public string IPScanner_WebPagePorts
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_WebPagePorts;

    public int IPScanner_WebPageTimeout
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_WebPageTimeout;

    public bool IPScanner_SNMPEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_SNMPEnabled;

    public SNMPVersion IPScanner_SNMPVersion
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_SNMPVersion;

    public string IPScanner_SNMPCommunity
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_SNMPCommunity;

    public int IPScanner_SNMPTimeout
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_SNMPTimeout;

    public bool IPScanner_WindowsEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_WindowsEnabled;

    public int IPScanner_WindowsTimeout
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_WindowsTimeout;

    public int IPScanner_WindowsMaxLogonFailures
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_WindowsMaxLogonFailures;

    public ObservableCollection<CustomCommandInfo> IPScanner_CustomCommands
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public int IPScanner_MaxHostThreads
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_MaxHostThreads;

    public int IPScanner_MaxPortThreads
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_MaxPortThreads;

    public int IPScanner_MaxWindowsThreads
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_MaxWindowsThreads;

    public string IPScanner_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType IPScanner_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPScanner_ExportFileType;

    #endregion

    #region Port Scanner

    public ObservableCollection<string> PortScanner_HostHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    /// <summary>
    ///     Ports the hosts of the host history were last scanned with (restored when a host is selected from the history).
    /// </summary>
    public ObservableCollection<NETworkManager.Models.Network.PortScannerHostHistoryInfo> PortScanner_HostHistoryOptions
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ObservableCollection<string> PortScanner_PortHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ObservableCollection<PortProfileInfo> PortScanner_PortProfiles
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public bool PortScanner_ResolveHostname
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PortScanner_ResolveHostname;

    public bool PortScanner_ShowAllResults
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int PortScanner_Timeout
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PortScanner_Timeout;

    /// <summary>
    ///     Interval of "Automatically scan every" (the checkbox is per tab and not saved, see the view model).
    /// </summary>
    public AutoRefreshTimeInfo PortScanner_AutoRefreshTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PortScanner_AutoRefreshTime;

    /// <summary>
    ///     Show a notification when a repeated scan found changes.
    /// </summary>
    public bool PortScanner_ShowNotificationPopup
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PortScanner_ShowNotificationPopup;

    /// <summary>
    ///     Play a sound when a repeated scan found changes.
    /// </summary>
    public bool PortScanner_NotificationSound
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PortScanner_NotificationSound;

    /// <summary>
    ///     Seconds until the notification of a repeated scan is closed.
    /// </summary>
    public int PortScanner_NotificationCloseTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PortScanner_NotificationCloseTime;

    public int PortScanner_Attempts
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PortScanner_Attempts;

    public bool PortScanner_PingHostsBeforeScan
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PortScanner_PingHostsBeforeScan;

    public int PortScanner_ICMPAttempts
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PortScanner_ICMPAttempts;

    public int PortScanner_ICMPTimeout
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PortScanner_ICMPTimeout;

    public int PortScanner_ICMPBuffer
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PortScanner_ICMPBuffer;

    public bool PortScanner_AutoAdjustThreads
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PortScanner_AutoAdjustThreads;

    public int PortScanner_MaxHostThreads
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PortScanner_MaxHostThreads;

    public int PortScanner_MaxPortThreads
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PortScanner_MaxPortThreads;

    public string PortScanner_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType PortScanner_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PortScanner_ExportFileType;

    #endregion

    #region Ping Monitor

    public ObservableCollection<string> PingMonitor_HostHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    /// <summary>
    ///     Protocol and port the hosts of the host history were last added with (restored when a host is selected from the history).
    /// </summary>
    public ObservableCollection<NETworkManager.Models.Network.PingMonitorHostHistoryInfo> PingMonitor_HostHistoryOptions
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    /// <summary>
    ///     Port profiles of the TCP checks of the Ping Monitor (one port each), see
    ///     <see cref="NETworkManager.Models.Network.PingMonitorPortProfile" />.
    /// </summary>
    public ObservableCollection<NETworkManager.Models.Network.PingMonitorPortProfileInfo> PingMonitor_PortProfiles
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    /// <summary>
    ///     Port input of the last TCP hosts (a port or a port profile), the default of the next input - also without a
    ///     history (a port profile is not added to the port history).
    /// </summary>
    public string PingMonitor_LastPort
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_Port;

    /// <summary>
    ///     History of the port input of the TCP checks (ports and port profiles of the Ping Monitor).
    /// </summary>
    public ObservableCollection<string> PingMonitor_PortHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public int PingMonitor_Buffer
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_Buffer;

    public bool PingMonitor_DontFragment
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_DontFragment;

    public int PingMonitor_Timeout
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_Timeout;

    public int PingMonitor_TTL
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_TTL;

    public NETworkManager.Models.Network.HostMonitorMethod PingMonitor_Method
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_Method;

    public int PingMonitor_TCPTimeout
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_TCPTimeout;

    public int PingMonitor_TCPWaitTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_TCPWaitTime;

    public int PingMonitor_HTTPTimeout
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_HTTPTimeout;

    public int PingMonitor_HTTPWaitTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_HTTPWaitTime;

    public NETworkManager.Models.Network.HttpCheckMethod PingMonitor_HTTPMethod
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_HTTPMethod;

    public string PingMonitor_HTTPStatusCodes
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_HTTPStatusCodes;

    public bool PingMonitor_HTTPFollowRedirects
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_HTTPFollowRedirects;

    public bool PingMonitor_HTTPIgnoreCertificateErrors
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_HTTPIgnoreCertificateErrors;

    public string PingMonitor_HTTPContent
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_HTTPContent;

    public NETworkManager.Models.Network.HttpContentMode PingMonitor_HTTPContentMode
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_HTTPContentMode;

    public NETworkManager.Models.Network.HttpContentTarget PingMonitor_HTTPContentTarget
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_HTTPContentTarget;

    public int PingMonitor_WaitTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_WaitTime;

    public bool PingMonitor_ExpandHostView
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_ExpandHostView;

    public int PingMonitor_ChartTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_ChartTime;

    /// <summary>
    ///     Hours the pings of a host are kept in the history (export, chart after "Live").
    /// </summary>
    public int PingMonitor_HistoryHours
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_HistoryHours;

    public bool PingMonitor_ShowNotificationPopup
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_ShowNotificationPopup;

    public bool PingMonitor_NotificationSound
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_NotificationSound;

    public int PingMonitor_NotificationSuccessThreshold
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_NotificationSuccessThreshold;

    public int PingMonitor_NotificationFailureThreshold
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_NotificationFailureThreshold;

    public int PingMonitor_NotificationCloseTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_NotificationCloseTime;

    public string PingMonitor_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType PingMonitor_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PingMonitor_ExportFileType;

    #endregion

    #region Traceroute

    public ObservableCollection<string> Traceroute_HostHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    /// <summary>
    ///     Mode the hosts of the host history were last traced with (restored when a host is selected from the history).
    /// </summary>
    public ObservableCollection<NETworkManager.Models.Network.TracerouteHostHistoryInfo> Traceroute_HostHistoryOptions
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public int Traceroute_MaximumHops
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Traceroute_MaximumHops;

    public int Traceroute_Timeout
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Traceroute_Timeout;

    public int Traceroute_Buffer
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Traceroute_Buffer;

    public bool Traceroute_DontFragment
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Traceroute_DontFragment;

    public bool Traceroute_ResolveHostname
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Traceroute_ResolveHostname;

    public bool Traceroute_CheckIPApiIPGeolocation
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Traceroute_CheckIPApiIPGeolocation;

    public bool Traceroute_ShowMap
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Traceroute_ShowMap;

    public bool Traceroute_ExpandMapView
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Traceroute_ExpandMapView;

    public double Traceroute_MapHeight
    {
        get;
        set
        {
            if (Math.Abs(value - field) < GlobalStaticConfiguration.FloatPointFix)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Traceroute_MapHeight;

    public string Traceroute_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType Traceroute_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Traceroute_ExportFileType;

    public TracerouteMode Traceroute_Mode
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Traceroute_Mode;

    public int Traceroute_WaitTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Traceroute_WaitTime;

    public int Traceroute_ChartTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Traceroute_ChartTime;

    public bool Traceroute_ExpandHopView
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Traceroute_ExpandHopView;

    #endregion

    #region DNS Lookup

    public ObservableCollection<string> DNSLookup_HostHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    /// <summary>
    ///     DNS server and type the hosts of the host history were last looked up with (restored when a host is selected
    ///     from the history).
    /// </summary>
    public ObservableCollection<NETworkManager.Models.Network.DNSLookupHostHistoryInfo> DNSLookup_HostHistoryOptions
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ObservableCollection<string> DNSLookup_DNSServerHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ObservableCollection<DNSServerConnectionInfoProfile> DNSLookup_DNSServers
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public string DNSLookup_SelectedDNSServer_v2
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public QueryClass DNSLookup_QueryClass
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.DNSLookup_QueryClass;

    public QueryType DNSLookup_QueryType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.DNSLookup_QueryType;

    public bool DNSLookup_AddDNSSuffix
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.DNSLookup_AddDNSSuffix;

    public bool DNSLookup_UseCustomDNSSuffix
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string DNSLookup_CustomDNSSuffix
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool DNSLookup_Recursion
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.DNSLookup_Recursion;

    public bool DNSLookup_UseTCPOnly
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.DNSLookup_UseTCPOnly;

    public int DNSLookup_Retries
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.DNSLookup_Retries;

    public int DNSLookup_Timeout
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.DNSLookup_Timeout;

    /// <summary>
    ///     Interval of "Automatically query every" (the checkbox is per tab and not saved, see the view model).
    /// </summary>
    public AutoRefreshTimeInfo DNSLookup_AutoRefreshTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.DNSLookup_AutoRefreshTime;

    /// <summary>
    ///     Show a notification when a repeated lookup found changes.
    /// </summary>
    public bool DNSLookup_ShowNotificationPopup
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.DNSLookup_ShowNotificationPopup;

    /// <summary>
    ///     Play a sound when a repeated lookup found changes.
    /// </summary>
    public bool DNSLookup_NotificationSound
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.DNSLookup_NotificationSound;

    /// <summary>
    ///     Seconds until the notification of a repeated lookup is closed.
    /// </summary>
    public int DNSLookup_NotificationCloseTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.DNSLookup_NotificationCloseTime;

    public string DNSLookup_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType DNSLookup_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.DNSLookup_ExportFileType;

    #endregion

    #region Remote Desktop

    public ObservableCollection<string> RemoteDesktop_HostHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public bool RemoteDesktop_AdjustScreenAutomatically
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RemoteDesktop_UseCurrentViewSize
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RemoteDesktop_UseCurrentViewSize;

    public bool RemoteDesktop_UseFixedScreenSize
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int RemoteDesktop_ScreenWidth
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RemoteDesktop_ScreenWidth;

    public int RemoteDesktop_ScreenHeight
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RemoteDesktop_ScreenHeight;

    public bool RemoteDesktop_UseCustomScreenSize
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int RemoteDesktop_CustomScreenWidth
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int RemoteDesktop_CustomScreenHeight
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int RemoteDesktop_ColorDepth
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RemoteDesktop_ColorDepth;

    public int RemoteDesktop_Port
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RemoteDesktop_Port;

    public bool RemoteDesktop_ViewOnly
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RemoteDesktop_ViewOnly;

    public bool RemoteDesktop_EnableCredSspSupport
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RemoteDesktop_EnableCredSspSupport;

    public uint RemoteDesktop_AuthenticationLevel
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RemoteDesktop_AuthenticationLevel;

    public bool RemoteDesktop_EnableGatewayServer
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string RemoteDesktop_GatewayServerHostname
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RemoteDesktop_GatewayServerBypassLocalAddresses
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RemoteDesktop_GatewayServerBypassLocalAddresses;

    public GatewayUserSelectedCredsSource RemoteDesktop_GatewayServerLogonMethod
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RemoteDesktop_GatewayServerLogonMethod;

    public bool RemoteDesktop_GatewayServerShareCredentialsWithRemoteComputer
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RemoteDesktop_GatewayServerShareCredentialsWithRemoteComputer;

    public AudioRedirectionMode RemoteDesktop_AudioRedirectionMode
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RemoteDesktop_AudioRedirectionMode;

    public AudioCaptureRedirectionMode RemoteDesktop_AudioCaptureRedirectionMode
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RemoteDesktop_AudioCaptureRedirectionMode;

    public KeyboardHookMode RemoteDesktop_KeyboardHookMode
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RemoteDesktop_KeyboardHookMode;

    public bool RemoteDesktop_RedirectClipboard
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RemoteDesktop_RedirectClipboard;

    public bool RemoteDesktop_RedirectDevices
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RemoteDesktop_RedirectDrives
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RemoteDesktop_RedirectPorts
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RemoteDesktop_RedirectSmartCards
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RemoteDesktop_RedirectPrinters
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RemoteDesktop_PersistentBitmapCaching
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RemoteDesktop_ReconnectIfTheConnectionIsDropped
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public NetworkConnectionType RemoteDesktop_NetworkConnectionType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RemoteDesktop_NetworkConnectionType;

    public bool RemoteDesktop_DesktopBackground
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RemoteDesktop_FontSmoothing
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RemoteDesktop_DesktopComposition
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RemoteDesktop_ShowWindowContentsWhileDragging
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RemoteDesktop_MenuAndWindowAnimation
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RemoteDesktop_VisualStyles
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #region Terminal

    public ObservableCollection<string> Terminal_HostHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    /// <summary>
    ///     Consoles that can be selected, one of them is the default (<see cref="ConsoleInfo.IsDefault" />).
    /// </summary>
    public ObservableCollection<ConsoleInfo> Terminal_Consoles
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    /// <summary>
    ///     Path of PowerShell up to version 2026.12.18.1, only read by the upgrade (<see cref="Terminal_Consoles" />).
    /// </summary>
    // TODO (2028): Remove with PowerShellRename (files of a version up to 2026.12.18.1)
    public string Terminal_ApplicationFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string Terminal_Command
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Terminal_Command;

    public string Terminal_AdditionalCommandLine
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExecutionPolicy Terminal_ExecutionPolicy
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Terminal_ExecutionPolicy;

    #endregion

    #region PuTTY

    public ObservableCollection<string> PuTTY_HostHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ConnectionMode PuTTY_DefaultConnectionMode
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PuTTY_DefaultConnectionMode;

    public string PuTTY_Username
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string PuTTY_PrivateKeyFile
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string PuTTY_Profile
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PuTTY_DefaultProfile;

    public bool PuTTY_EnableSessionLog
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public LogMode PuTTY_LogMode
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PuTTY_LogMode;

    public string PuTTY_LogPath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PuTTY_LogPath;

    public string PuTTY_LogFileName
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PuTTY_LogFileName;

    public string PuTTY_AdditionalCommandLine
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ObservableCollection<string> PuTTY_SerialLineHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ObservableCollection<string> PuTTY_PortHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ObservableCollection<string> PuTTY_BaudHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ObservableCollection<string> PuTTY_UsernameHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ObservableCollection<string> PuTTY_PrivateKeyFileHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ObservableCollection<string> PuTTY_ProfileHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public string PuTTY_ApplicationFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public string PuTTY_SerialLine
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PuTTY_SerialLine;

    public int PuTTY_SSHPort
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PuTTY_SSHPort;

    public int PuTTY_TelnetPort
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PuTTY_TelnetPort;


    public int PuTTY_BaudRate
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PuTTY_BaudRate;

    public int PuTTY_RloginPort
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PuTTY_RloginPort;

    public int PuTTY_RawPort
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.PuTTY_RawPort;

    #endregion

    #region TigerVNC

    public ObservableCollection<string> TigerVNC_HostHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ObservableCollection<int> TigerVNC_PortHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public string TigerVNC_ApplicationFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int TigerVNC_Port
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.TigerVNC_DefaultVNCPort;

    #endregion

    #region Web Console

    public ObservableCollection<string> WebConsole_UrlHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public bool WebConsole_ShowAddressBar
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.WebConsole_ShowAddressBar;

    public bool WebConsole_IsStatusBarEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.WebConsole_IsStatusBarEnabled;

    public bool WebConsole_IsPasswordSaveEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.WebConsole_IsPasswordSaveEnabled;

    #endregion

    #region SNMP

    public ObservableCollection<string> SNMP_HostHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ObservableCollection<string> SNMP_OidHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ObservableCollection<SNMPOIDProfileInfo> SNMP_OidProfiles
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public int SNMP_Timeout_v2
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.SNMP_Timeout_v2;

    public WalkMode SNMP_WalkMode
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.SNMP_WalkMode;

    public int SNMP_Port
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = 161;

    public SNMPMode SNMP_Mode
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.SNMP_Mode;

    public SNMPVersion SNMP_Version
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.SNMP_Version;

    public SNMPV3Security SNMP_Security
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.SNMP_Security;

    public SNMPV3AuthenticationProvider SNMP_AuthenticationProvider
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.SNMP_AuthenticationProvider;

    public SNMPV3PrivacyProvider SNMP_PrivacyProvider
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.SNMP_PrivacyProvider;


    public string SNMP_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType SNMP_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.SNMP_ExportFileType;

    #endregion

    #region SNTP Lookup

    public ObservableCollection<ServerConnectionInfoProfile> SNTPLookup_SNTPServers
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ObservableCollection<string> SNTPLookup_SNTPServerHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    /// <summary>
    ///     Last used SNTP server input, names of SNTP server profiles and / or SNTP servers (e.g. "Cloudflare; 10.0.0.1").
    /// </summary>
    public string SNTPLookup_SelectedSNTPServer_v2
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool SNTPLookup_ShowLocalTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.SNTPLookup_ShowLocalTime;

    public int SNTPLookup_Timeout
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.SNTPLookup_Timeout;

    public string SNTPLookup_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType SNTPLookup_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.SNTPLookup_ExportFileType;

    #endregion

    #region Hosts File Editor

    public string HostsFileEditor_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType HostsFileEditor_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.HostsFileEditor_ExportFileType;

    #endregion

    #region Firewall
    public string Firewall_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType Firewall_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Firewall_ExportFileType;

    public bool Firewall_ShowAllRules
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Firewall_ShowAllRules;

    #endregion

    #region LLDP / CDP Capture

    public LLDPCDPProtocol LLDPCDPCapture_Protocol
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.LLDPCDPCapture_Protocol;

    public int LLDPCDPCapture_Duration
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.LLDPCDPCapture_Duration;

    public string LLDPCDPCapture_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType LLDPCDPCapture_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.LLDPCDPCapture_ExportFileType;

    #endregion

    #region mDNS Discovery

    public string MDNSDiscovery_ServiceType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.MDNSDiscovery_ServiceType;

    public ObservableCollection<string> MDNSDiscovery_ServiceTypeHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ObservableCollection<MDNSServiceTypeProfileInfo> MDNSDiscovery_ServiceTypeProfiles
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public int MDNSDiscovery_Duration
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.MDNSDiscovery_Duration;

    public string MDNSDiscovery_InterfaceId
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.MDNSDiscovery_InterfaceId;

    public ExportFileType MDNSDiscovery_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.MDNSDiscovery_ExportFileType;

    public string MDNSDiscovery_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.MDNSDiscovery_ExportFilePath;

    #endregion

    #region WakeOnLAN

    public int WakeOnLAN_Port
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.WakeOnLAN_Port;

    public ObservableCollection<string> WakeOnLan_MACAddressHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    /// <summary>
    ///     Broadcast addresses the MAC addresses of the history were last used with (restored when a MAC address is
    ///     selected from the history).
    /// </summary>
    public ObservableCollection<NETworkManager.Models.Network.WakeOnLANHistoryInfo> WakeOnLAN_MACAddressHistoryOptions
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ObservableCollection<string> WakeOnLan_BroadcastHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    #endregion

    #region RDAP

    public ObservableCollection<string> RDAP_QueryHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public RDAPQueryType RDAP_QueryType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RDAP_QueryType;

    public bool RDAP_FollowReferral
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RDAP_FollowReferral;

    public int RDAP_Timeout
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RDAP_Timeout;

    public string RDAP_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType RDAP_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.RDAP_ExportFileType;

    #endregion

    #region Whois

    public ObservableCollection<string> Whois_DomainHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public int Whois_Timeout
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Whois_Timeout;

    public string Whois_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType Whois_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Whois_ExportFileType;

    #endregion

    #region IP Geolocation

    public ObservableCollection<string> IPGeolocation_HostHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public string IPGeolocation_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType IPGeolocation_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.IPGeolocation_ExportFileType;

    #endregion

    #region Subnet Calculator

    public SubnetCalculatorMode SubnetCalculator_Mode
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.SubnetCalculator_Mode;

    #region Calculator

    public ObservableCollection<string> SubnetCalculator_Calculator_SubnetHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public string SubnetCalculator_Calculator_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType SubnetCalculator_Calculator_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.SubnetCalculator_Calculator_ExportFileType;

    #endregion

    #region Subnetting

    public ObservableCollection<string> SubnetCalculator_Subnetting_SubnetHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ObservableCollection<string> SubnetCalculator_Subnetting_NewSubnetmaskHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public string SubnetCalculator_Subnetting_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType SubnetCalculator_Subnetting_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.SubnetCalculator_Subnetting_ExportFileType;

    #endregion

    #region Supernetting

    /// <summary>
    ///     Input history of the Supernetting up to version 2026.12.27.0 (named Wide Subnet), only read by the upgrade (see
    ///     <see cref="SubnetCalculator_Supernetting_Subnet1" />).
    /// </summary>
    // TODO (2028): Remove with the upgrade in SettingsManager (files of a version up to 2026.12.27.0)
    // Not written as null: a previous version that reads the file would use null instead of its empty list and crash
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ObservableCollection<string> SubnetCalculator_WideSubnet_Subnet1 { get; set; }

    /// <inheritdoc cref="SubnetCalculator_WideSubnet_Subnet1" />
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ObservableCollection<string> SubnetCalculator_WideSubnet_Subnet2 { get; set; }

    public ObservableCollection<string> SubnetCalculator_Supernetting_Subnet1
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ObservableCollection<string> SubnetCalculator_Supernetting_Subnet2
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public string SubnetCalculator_Supernetting_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType SubnetCalculator_Supernetting_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.SubnetCalculator_Supernetting_ExportFileType;

    #endregion

    #endregion

    #region Bit Calculator

    public ObservableCollection<string> BitCalculator_InputHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public BitCaluclatorUnit BitCalculator_Unit
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.BitCalculator_Unit;


    public BitCaluclatorNotation BitCalculator_Notation
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.BitCalculator_Notation;

    public string BitCalculator_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType BitCalculator_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.BitCalculator_ExportFileType;

    #endregion

    #region Lookup

    public ObservableCollection<string> Lookup_OUI_SearchHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public string Lookup_OUI_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType Lookup_OUI_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Lookup_OUI_ExportFileType;

    public ObservableCollection<string> Lookup_Port_SearchHistory
    {
        get;
        set
        {
            if (value == field)
                return;

            UpdateCollectionChanged(field, value);
            field = value;
            OnPropertyChanged();
        }
    } = [];

    public string Lookup_Port_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType Lookup_Port_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Lookup_Port_ExportFileType;

    #endregion

    #region Connections

    public bool Connections_AutoRefreshEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public AutoRefreshTimeInfo Connections_AutoRefreshTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Connections_AutoRefreshTime;

    public string Connections_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType Connections_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Connections_ExportFileType;

    #endregion

    #region Listeners

    public bool Listeners_AutoRefreshEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public AutoRefreshTimeInfo Listeners_AutoRefreshTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Listeners_AutoRefreshTime;

    public string Listeners_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType Listeners_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Listeners_ExportFileType;

    #endregion

    #region NeighborTable

    public bool NeighborTable_AutoRefreshEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public AutoRefreshTimeInfo NeighborTable_AutoRefreshTime
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.NeighborTable_AutoRefreshTime;

    public string NeighborTable_ExportFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ExportFileType NeighborTable_ExportFileType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.NeighborTable_ExportFileType;

    public string NeighborTable_InterfaceName
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #endregion

    #region Constructor

    public SettingsInfo()
    {
        // General
        General_ApplicationList.CollectionChanged += CollectionChanged;

        // Dashboard
        Dashboard_LatencyTargets.CollectionChanged += CollectionChanged;

        // Run command
        RunCommand_History.CollectionChanged += CollectionChanged;

        // Network
        Network_CustomDNSServers.CollectionChanged += CollectionChanged;

        // IP Scanner
        IPScanner_HostHistory.CollectionChanged += CollectionChanged;
        IPScanner_CustomCommands.CollectionChanged += CollectionChanged;

        // Port Scanner
        PortScanner_HostHistory.CollectionChanged += CollectionChanged;
        PortScanner_HostHistoryOptions.CollectionChanged += CollectionChanged;
        PortScanner_PortHistory.CollectionChanged += CollectionChanged;
        PortScanner_PortProfiles.CollectionChanged += CollectionChanged;

        // Ping Monitor
        PingMonitor_HostHistory.CollectionChanged += CollectionChanged;
        PingMonitor_HostHistoryOptions.CollectionChanged += CollectionChanged;
        PingMonitor_PortHistory.CollectionChanged += CollectionChanged;
        PingMonitor_PortProfiles.CollectionChanged += CollectionChanged;

        // Traceroute
        Traceroute_HostHistory.CollectionChanged += CollectionChanged;
        Traceroute_HostHistoryOptions.CollectionChanged += CollectionChanged;

        // DNS Lookup
        DNSLookup_HostHistory.CollectionChanged += CollectionChanged;
        DNSLookup_HostHistoryOptions.CollectionChanged += CollectionChanged;
        DNSLookup_DNSServers.CollectionChanged += CollectionChanged;
        DNSLookup_DNSServerHistory.CollectionChanged += CollectionChanged;

        // Remote Desktop
        RemoteDesktop_HostHistory.CollectionChanged += CollectionChanged;

        // Terminal
        Terminal_HostHistory.CollectionChanged += CollectionChanged;
        Terminal_Consoles.CollectionChanged += CollectionChanged;

        // PuTTY
        PuTTY_HostHistory.CollectionChanged += CollectionChanged;
        PuTTY_SerialLineHistory.CollectionChanged += CollectionChanged;
        PuTTY_PortHistory.CollectionChanged += CollectionChanged;
        PuTTY_BaudHistory.CollectionChanged += CollectionChanged;
        PuTTY_UsernameHistory.CollectionChanged += CollectionChanged;
        PuTTY_PrivateKeyFileHistory.CollectionChanged += CollectionChanged;
        PuTTY_ProfileHistory.CollectionChanged += CollectionChanged;

        // TigerVNC
        TigerVNC_HostHistory.CollectionChanged += CollectionChanged;
        TigerVNC_PortHistory.CollectionChanged += CollectionChanged;

        // WebConsole
        WebConsole_UrlHistory.CollectionChanged += CollectionChanged;

        // SNMP
        SNMP_HostHistory.CollectionChanged += CollectionChanged;
        SNMP_OidHistory.CollectionChanged += CollectionChanged;
        SNMP_OidProfiles.CollectionChanged += CollectionChanged;

        // SNTP Lookup
        SNTPLookup_SNTPServers.CollectionChanged += CollectionChanged;
        SNTPLookup_SNTPServerHistory.CollectionChanged += CollectionChanged;

        // mDNS Discovery
        MDNSDiscovery_ServiceTypeHistory.CollectionChanged += CollectionChanged;
        MDNSDiscovery_ServiceTypeProfiles.CollectionChanged += CollectionChanged;

        // Wake on LAN
        WakeOnLan_MACAddressHistory.CollectionChanged += CollectionChanged;
        WakeOnLAN_MACAddressHistoryOptions.CollectionChanged += CollectionChanged;
        WakeOnLan_BroadcastHistory.CollectionChanged += CollectionChanged;

        // RDAP
        RDAP_QueryHistory.CollectionChanged += CollectionChanged;

        // Whois
        Whois_DomainHistory.CollectionChanged += CollectionChanged;

        // IP Geolocation
        IPGeolocation_HostHistory.CollectionChanged += CollectionChanged;

        // Subnet Calculator > Calculator
        SubnetCalculator_Calculator_SubnetHistory.CollectionChanged += CollectionChanged;

        // Subnet Calculator > Subnetting
        SubnetCalculator_Subnetting_SubnetHistory.CollectionChanged += CollectionChanged;
        SubnetCalculator_Subnetting_NewSubnetmaskHistory.CollectionChanged += CollectionChanged;

        // Subnet Calculator > Supernetting
        SubnetCalculator_Supernetting_Subnet1.CollectionChanged += CollectionChanged;
        SubnetCalculator_Supernetting_Subnet2.CollectionChanged += CollectionChanged;

        // Bit Calculator
        BitCalculator_InputHistory.CollectionChanged += CollectionChanged;

        // Lookup > OUI
        Lookup_OUI_SearchHistory.CollectionChanged += CollectionChanged;

        // Lookup > Port
        Lookup_Port_SearchHistory.CollectionChanged += CollectionChanged;
    }

    private void CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        SettingsChanged = true;
    }

    /// <summary>
    /// Moves the <see cref="CollectionChanged" /> handler from the old to the new collection, if a collection property
    /// is replaced (e.g. when the settings are loaded from the JSON file or a history is rebuilt). Otherwise, changes
    /// to the new collection would not mark the settings as changed and would not be saved.
    /// </summary>
    /// <param name="oldCollection">Collection that is replaced.</param>
    /// <param name="newCollection">New collection.</param>
    private void UpdateCollectionChanged(INotifyCollectionChanged oldCollection, INotifyCollectionChanged newCollection)
    {
        if (oldCollection != null)
            oldCollection.CollectionChanged -= CollectionChanged;

        if (newCollection != null)
            newCollection.CollectionChanged += CollectionChanged;
    }

    #endregion
}
