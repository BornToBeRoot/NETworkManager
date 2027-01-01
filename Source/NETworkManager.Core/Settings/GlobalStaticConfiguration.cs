using DnsClient;
using Lextm.SharpSnmpLib.Messaging;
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
using System.IO;
using System.Linq;

// ReSharper disable InconsistentNaming

namespace NETworkManager.Settings;

/// <summary>
///     Default values of the settings and constants of the application.
///     A default usually has the name of its <see cref="SettingsInfo" /> property and is only used for new settings
///     (saved values are kept). Members are grouped by feature, constants of a feature follow its defaults.
/// </summary>
public static class GlobalStaticConfiguration
{
    #region Constants

    // Application
    public static int ApplicationUIRefreshInterval => 2500; // ms
    public static int ApplicationUIDelayInterval => 1000; // ms

    // Type to search (average type speed --> 187 chars/min)
    public static TimeSpan SearchDispatcherTimerTimeSpan => new(0, 0, 0, 0, 750);

    // Network
    public static int NetworkChangeDetectionDelay => 5000; // ms

    // Delay before applying DNS server settings change.
    public static TimeSpan NetworkConfigApplyDispatcherTimerTimeSpan => new(0, 0, 0, 2, 500);

    // Notifications
    /// <summary>
    ///     Minimum time between two notification sounds, so a burst of status changes plays a single sound.
    /// </summary>
    public static int NotificationSoundThrottle => 3000; // ms

    /// <summary>
    ///     Tolerance for comparing two doubles (e.g. a resized panel width) that only need to be "close enough".
    /// </summary>
    public static double FloatPointFix => 1.0;

    // ICMP
    /// <summary>
    ///     Maximum buffer of a ping (.NET's Ping throws for more than 65500 bytes).
    /// </summary>
    public static int ICMPBufferMaximum => 65500; // bytes

    /// <summary>
    ///     Limits the buffer size of a ping from the settings to the limits of the input (1 to
    ///     <see cref="ICMPBufferMaximum" />). A value edited in the settings file would throw or make every ping fail.
    /// </summary>
    /// <param name="size">Buffer size in bytes from the settings.</param>
    /// <returns>Buffer size in bytes within the limits.</returns>
    public static int LimitICMPBuffer(int size) => Math.Clamp(size, 1, ICMPBufferMaximum);

    // Profiles
    public static bool Profile_TagsMatchAny => true;
    public static double Profile_WidthCollapsed => 40; // px
    public static double Profile_MaxWidthExpanded => 500; // px

    /// <summary>
    ///     AES key size and PBKDF2 iterations of encrypted profile files. Used to decrypt existing files too: changing
    ///     them makes these files unreadable.
    /// </summary>
    public static int Profile_EncryptionKeySize => 256; // bits
    public static int Profile_EncryptionIterations => 1000000;

    // File dialog filters
    public static string ApplicationFileExtensionFilter => "Application (*.exe)|*.exe";
    public static string PuTTYPrivateKeyFileExtensionFilter => "PuTTY Private Key Files (*.ppk)|*.ppk";
    public static string CsvFileExtensionFilter => "CSV-File (*.csv)|*.csv";

    #endregion

    #region Defaults (by feature)

    // General
    public static int General_BackgroundJobInterval => 5; // min
    public static int General_HistoryListEntries => 10;

    // Window
    public static bool SplashScreen_Enabled => true;
    public static int Window_MaxTabWidth => 300; // px

    // Appearance
    public static string Appearance_Theme => "Dark";
    // Mint (additional accent, see ThemeVariants): calmer than Lime, better contrast on light backgrounds. Only for new
    // installations, the accent is saved in the settings.
    public static string Appearance_Accent => "Mint";
    public static bool Appearance_UseCustomTheme => false;
    public static AnimationMode Appearance_Animations => AnimationMode.System;
    // Medium for new installations (subtle, static); saved in the settings
    public static AccentGlowIntensity Appearance_AccentGlowIntensity => AccentGlowIntensity.Medium;
    // Transparency of the main window, the windows of dragged-out tabs, the status window and the notifications
    // (percent, 0 = opaque); more than 30 % makes the texts hard to read
    public static bool Appearance_UseTransparency => false;
    public static int Appearance_Transparency => 5; // %
    public static int Appearance_TransparencyMin => 1; // %
    public static int Appearance_TransparencyMax => 30; // %

    // Network
    public static bool Network_AddDNSSuffix => true;
    public static bool Network_ResolveHostnamePreferIPv4 => true;

    // Status
    public static bool Status_ShowWindowOnNetworkChange => true;
    public static int Status_WindowCloseTime => 10; // s

    // Hotkeys (key = virtual-key code, modifier = sum of Alt 1, Ctrl 2, Shift 4, Win 8)
    public static int HotKey_ShowWindowKey => 79; // O
    public static int HotKey_ShowWindowModifier => 3; // Ctrl + Alt
    public static int HotKey_RunCommandKey => 80; // P
    public static int HotKey_RunCommandModifier => 3; // Ctrl + Alt

    // Run command
    public static int RunCommand_HistoryEntries => 20;
    public static bool RunCommand_ShowKeyHints => true;

    // Update
    public static bool Update_CheckForUpdatesAtStartup => true;
    public static bool Update_CheckForPreReleases => false;

    // Profiles
    public static bool Profile_ExpandProfileView => true;
    public static double Profile_DefaultWidthExpanded => 250; // px
    public static bool Profiles_IsDailyBackupEnabled => true;
    public static int Profiles_MaximumNumberOfBackups => 10;

    // Profiles (Active Directory import), the port depends on UseSsl
    public static bool Profiles_ImportActiveDirectoryUseSsl => true;
    public static int Profiles_ImportActiveDirectoryPort_Ldap => 389;
    public static int Profiles_ImportActiveDirectoryPort_Ldaps => 636;
    public static bool Profiles_ImportActiveDirectoryExcludeDisabledAccounts => true;

    public static ActiveDirectoryAuthenticationMode Profiles_ImportActiveDirectoryAuthMode =>
        ActiveDirectoryAuthenticationMode.CurrentUser;

    // Settings
    public static bool Settings_IsDailyBackupEnabled => true;
    public static int Settings_MaximumNumberOfBackups => 10;

    // Dashboard
    public static string Dashboard_PublicIPv4Address => "1.1.1.1";
    public static string Dashboard_PublicIPv6Address => "2606:4700:4700::1111";
    public static bool Dashboard_PingPublicIPAddress => true;
    public static bool Dashboard_CheckPublicIPAddress => false; // Opt-in: sends the IP address to a web service
    public static bool Dashboard_CheckIPApiIPGeolocation => false; // Opt-in: sends the IP address to ip-api.com
    public static bool Dashboard_CheckIPApiDNSResolver => false; // Opt-in: sends the IP address to ip-api.com
    public static bool Dashboard_CheckLatency => false; // Opt-in: pings continuously
    public static DashboardWidgetPosition Dashboard_LatencyWidgetPosition => DashboardWidgetPosition.NextToOtherWidget;
    public static int Dashboard_LatencyInterval => 2; // s
    public static bool Dashboard_LatencyPingGateway => true;

    public static List<LatencyTargetInfo> Dashboard_LatencyTargets =>
    [
        new("Cloudflare", "1.1.1.1"),
        new("Google", "8.8.8.8")
    ];

    public static bool Dashboard_ShowNetworkConnectionWidget => true;
    public static bool Dashboard_ShowWiFiWidget => true;
    public static DashboardWidgetPosition Dashboard_WiFiWidgetPosition => DashboardWidgetPosition.NextToOtherWidget;
    public static bool Dashboard_ShowLatencyWidget => true;
    public static bool Dashboard_ShowSpeedTestWidget => true;
    public static bool Dashboard_ShowIPGeolocationWidget => true;
    public static bool Dashboard_ShowDNSResolverWidget => true;

    // Dashboard (constants)
    public static string Dashboard_PublicIPv4AddressAPI => "https://api.ipify.org";
    public static string Dashboard_PublicIPv6AddressAPI => "https://api6.ipify.org";

    // Ping of the gateway and the public IP address (also the targets of the latency widget)
    public static int Dashboard_PingTimeout => 2000; // ms
    public static int Dashboard_PingAttempts => 2;
    public static int Dashboard_PingBuffer => 32; // bytes

    /// <summary>
    ///     Minimum time between two checks when switching back to the dashboard. A refresh and a network change always
    ///     check.
    /// </summary>
    public static TimeSpan Dashboard_RecheckInterval => TimeSpan.FromSeconds(60);

    /// <summary>
    ///     Interval in which the WiFi widget reads the current connection (no scan, see
    ///     <c>WiFi.GetCurrentConnection</c>).
    /// </summary>
    public static TimeSpan Dashboard_WiFiInterval => TimeSpan.FromSeconds(2);

    /// <summary>
    ///     Time window of the signal chart of the WiFi widget.
    /// </summary>
    public static TimeSpan Dashboard_WiFiWindow => TimeSpan.FromSeconds(60);

    /// <summary>
    ///     Time window of the chart and the statistics of the latency widget.
    /// </summary>
    public static TimeSpan Dashboard_LatencyWindow => TimeSpan.FromSeconds(60);

    /// <summary>
    ///     Maximum number of latency targets without the gateway (a status widget, not a Ping Monitor).
    /// </summary>
    public static int Dashboard_LatencyMaxTargets => 5;

    // Network Interface
    public static ExportFileType NetworkInterface_ExportFileType => ExportFileType.Csv;
    public static int NetworkInterface_BandwidthChartTime => 60; // s

    // WiFi
    public static bool WiFi_Show2dot4GHzNetworks => true;
    public static bool WiFi_Show5GHzNetworks => true;
    public static bool WiFi_Show6GHzNetworks => true;

    public static AutoRefreshTimeInfo WiFi_AutoRefreshTime =>
        AutoRefreshTime.GetDefaults.First(x => x.Value == 30 && x.TimeUnit == TimeUnit.Second);

    public static bool WiFi_ShowNotificationPopup => true;
    public static bool WiFi_NotificationSound => false;
    public static int WiFi_NotificationCloseTime => 10; // s

    public static ExportFileType WiFi_ExportFileType => ExportFileType.Csv;

    // IP Scanner
    public static bool IPScanner_ICMPEnabled => true;
    public static int IPScanner_ICMPAttempts => 2;
    public static int IPScanner_ICMPTimeout => 2000; // ms
    public static int IPScanner_ICMPBuffer => 32; // bytes
    public static bool IPScanner_OSGuessEnabled => true;
    public static bool IPScanner_ResolveHostname => true;
    public static bool IPScanner_PortScanEnabled => true;
    public static string IPScanner_PortScanPorts => "21; 22; 23; 53; 80; 135; 139; 389; 443; 445; 554; 631; 636; 3389; 5900; 5985; 7000; 8009; 8080; 8443; 9100; 62078";
    public static int IPScanner_PortScanTimeout => 2000; // ms
    public static int IPScanner_PortScanAttempts => 1;
    public static int IPScanner_MaxHostThreads => 128;
    public static int IPScanner_MaxPortThreads => 16;
    public static int IPScanner_MaxWindowsThreads => 16;
    public static bool IPScanner_NetBIOSEnabled => true;
    public static int IPScanner_NetBIOSTimeout => 2000; // ms
    public static bool IPScanner_ARPEnabled => true;
    public static bool IPScanner_ResolveMACAddress => true;
    public static bool IPScanner_MDNSEnabled => false;
    public static int IPScanner_MDNSTimeout => 2000; // ms
    public static bool IPScanner_WebPageEnabled => false;
    public static string IPScanner_WebPagePorts => "443; 80; 8443; 8080";
    public static int IPScanner_WebPageTimeout => 2000; // ms
    public static bool IPScanner_SNMPEnabled => false;
    public static SNMPVersion IPScanner_SNMPVersion => SNMPVersion.V2C;
    public static string IPScanner_SNMPCommunity => "public";
    public static int IPScanner_SNMPTimeout => 2000; // ms
    public static bool IPScanner_WindowsEnabled => false;
    public static int IPScanner_WindowsTimeout => 5000; // ms
    public static int IPScanner_WindowsMaxLogonFailures => 2;
    public static bool IPScanner_ExpandHostView => false;

    public static AutoRefreshTimeInfo IPScanner_AutoRefreshTime =>
        AutoRefreshTime.GetScanDefaults.First(x => x.Value == 5 && x.TimeUnit == TimeUnit.Minute);

    public static bool IPScanner_ShowNotificationPopup => true;
    public static bool IPScanner_NotificationSound => false;
    public static int IPScanner_NotificationCloseTime => 10; // s
    public static ExportFileType IPScanner_ExportFileType => ExportFileType.Csv;

    // IP Scanner (constants)
    /// <summary>
    ///     Larger scans need a confirmation, even larger ones are refused (every IP address is kept in memory).
    /// </summary>
    public static long IPScanner_ConfirmHostCount => 65536;
    public static long IPScanner_MaxHostCount => 16777216;

    // Port Scanner
    public static bool PortScanner_AutoAdjustThreads => true;
    public static int PortScanner_MaxHostThreads => 4;
    public static int PortScanner_MaxPortThreads => 128;
    public static bool PortScanner_ResolveHostname => true;
    public static int PortScanner_Timeout => 2000; // ms

    public static AutoRefreshTimeInfo PortScanner_AutoRefreshTime =>
        AutoRefreshTime.GetScanDefaults.First(x => x.Value == 5 && x.TimeUnit == TimeUnit.Minute);

    public static bool PortScanner_ShowNotificationPopup => true;
    public static bool PortScanner_NotificationSound => false;
    public static int PortScanner_NotificationCloseTime => 10; // s
    public static int PortScanner_Attempts => 1;
    public static bool PortScanner_PingHostsBeforeScan => false;
    public static int PortScanner_ICMPAttempts => 2;
    public static int PortScanner_ICMPTimeout => 2000; // ms
    public static int PortScanner_ICMPBuffer => 32; // bytes
    public static ExportFileType PortScanner_ExportFileType => ExportFileType.Csv;

    // Port Scanner (constants)
    /// <summary>
    ///     Maximum connections at the same time (host threads x port threads) if the threads are set manually: half of
    ///     the local (ephemeral) ports of Windows (16,384), like the maximum of the IP Scanner (256 x 32).
    /// </summary>
    public static int PortScanner_MaxConnections => 8192;

    /// <summary>
    ///     Larger scans (hosts x ports) need a confirmation, even larger ones are refused.
    /// </summary>
    public static long PortScanner_ConfirmPortCount => 65536;
    public static long PortScanner_MaxPortCount => 16777216;

    // Ping Monitor
    public static int PingMonitor_Buffer => 32; // bytes
    public static bool PingMonitor_DontFragment => true;
    public static int PingMonitor_Timeout => 4000; // ms
    public static int PingMonitor_TTL => 64;
    public static NETworkManager.Models.Network.HostMonitorMethod PingMonitor_Method =>
        NETworkManager.Models.Network.HostMonitorMethod.ICMP; // last used method is the default
    public static string PingMonitor_Port => "443"; // port input of the TCP checks without history
    public static int PingMonitor_TCPTimeout => 4000; // ms
    public static int PingMonitor_WaitTime => 1000; // ms (ICMP)
    public static int PingMonitor_TCPWaitTime => 1000; // ms (TCP)
    public static string PingMonitor_ProfileUrl => "https://{{Host}}"; // URL of a profile (HTTP checks), like the Web Console
    public static int PingMonitor_HTTPTimeout => 10; // s
    public static int PingMonitor_HTTPWaitTime => 10; // s (HTTP: easier on web servers and rate limits)
    public static NETworkManager.Models.Network.HttpCheckMethod PingMonitor_HTTPMethod =>
        NETworkManager.Models.Network.HttpCheckMethod.GET;
    public static string PingMonitor_HTTPStatusCodes => "200-399";
    public static bool PingMonitor_HTTPFollowRedirects => true;
    public static bool PingMonitor_HTTPIgnoreCertificateErrors => false;
    public static string PingMonitor_HTTPContent => string.Empty; // empty = no content check
    public static NETworkManager.Models.Network.HttpContentMode PingMonitor_HTTPContentMode =>
        NETworkManager.Models.Network.HttpContentMode.Contains;
    public static NETworkManager.Models.Network.HttpContentTarget PingMonitor_HTTPContentTarget =>
        NETworkManager.Models.Network.HttpContentTarget.Body;
    public static bool PingMonitor_ExpandHostView => false;
    public static int PingMonitor_ChartTime => 120; // s
    public static int PingMonitor_HistoryHours => 12; // h (a workday)
    public static ExportFileType PingMonitor_ExportFileType => ExportFileType.Csv;

    /// <summary>
    ///     Every host is pinged continuously and has its own chart: ask before adding many hosts at once and refuse
    ///     even more (e.g. a /16 subnet).
    /// </summary>
    public static long PingMonitor_ConfirmHostCount => 256;
    public static long PingMonitor_MaxHostCount => 4096;

    /// <summary>
    ///     Inputs with more hosts (before the exclusions, e.g. 10.0.0.0/8) are refused before they are resolved; up to
    ///     this size (a /16) the exclusions can bring the input below <see cref="PingMonitor_MaxHostCount" />.
    /// </summary>
    public static long PingMonitor_MaxInputHostCount => 65536;

    // Ping Monitor (notifications)
    /// <summary>
    ///     Status changes of the hosts within this time are shown as one notification (e.g. an uplink outage).
    /// </summary>
    public static TimeSpan PingMonitor_NotificationDelay => TimeSpan.FromSeconds(1);

    public static bool PingMonitor_ShowNotificationPopup => true;
    public static bool PingMonitor_NotificationSound => false;
    public static int PingMonitor_NotificationSuccessThreshold => 1;
    public static int PingMonitor_NotificationFailureThreshold => 3;
    public static int PingMonitor_NotificationCloseTime => 10; // s

    // Traceroute
    public static int Traceroute_MaximumHops => 30;
    public static int Traceroute_Timeout => 4000; // ms
    public static int Traceroute_Buffer => 32; // bytes
    public static bool Traceroute_DontFragment => true;
    public static bool Traceroute_ResolveHostname => true;
    public static bool Traceroute_CheckIPApiIPGeolocation => false;
    public static bool Traceroute_ShowMap => true;
    public static bool Traceroute_ExpandMapView => true;
    public static double Traceroute_MapHeight => 300; // px
    public static ExportFileType Traceroute_ExportFileType => ExportFileType.Csv;
    public static NETworkManager.Models.Network.TracerouteMode Traceroute_Mode =>
        NETworkManager.Models.Network.TracerouteMode.Trace; // last used mode is the default
    public static int Traceroute_WaitTime => 1000; // ms (continuous mode)
    public static int Traceroute_ChartTime => 120; // s
    public static bool Traceroute_ExpandHopView => false;

    // DNS Lookup
    public static QueryClass DNSLookup_QueryClass => QueryClass.IN;
    public static QueryType DNSLookup_QueryType => QueryType.A;
    public static bool DNSLookup_AddDNSSuffix => true;
    public static bool DNSLookup_Recursion => true;
    public static bool DNSLookup_UseTCPOnly => false;
    public static int DNSLookup_Retries => 3;
    public static int DNSLookup_Timeout => 2; // s

    public static AutoRefreshTimeInfo DNSLookup_AutoRefreshTime =>
        AutoRefreshTime.GetDNSLookupDefaults.First(x => x.Value == 1 && x.TimeUnit == TimeUnit.Minute);

    public static bool DNSLookup_ShowNotificationPopup => true;
    public static bool DNSLookup_NotificationSound => false;
    public static int DNSLookup_NotificationCloseTime => 10; // s
    public static ExportFileType DNSLookup_ExportFileType => ExportFileType.Csv;

    // Remote Desktop
    public static bool RemoteDesktop_UseCurrentViewSize => true;
    public static int RemoteDesktop_ScreenWidth => 1280;
    public static int RemoteDesktop_ScreenHeight => 768;
    public static int RemoteDesktop_ColorDepth => 32; // bits
    public static int RemoteDesktop_Port => 3389;
    public static bool RemoteDesktop_ViewOnly => false;
    public static bool RemoteDesktop_GatewayServerBypassLocalAddresses => true;

    public static GatewayUserSelectedCredsSource RemoteDesktop_GatewayServerLogonMethod =>
        GatewayUserSelectedCredsSource.Any;

    public static bool RemoteDesktop_GatewayServerShareCredentialsWithRemoteComputer => true;
    public static AudioRedirectionMode RemoteDesktop_AudioRedirectionMode => AudioRedirectionMode.PlayOnThisComputer;

    public static AudioCaptureRedirectionMode RemoteDesktop_AudioCaptureRedirectionMode =>
        AudioCaptureRedirectionMode.DoNotRecord;

    public static KeyboardHookMode RemoteDesktop_KeyboardHookMode => KeyboardHookMode.OnTheRemoteComputer;
    public static bool RemoteDesktop_RedirectClipboard => true;
    public static bool RemoteDesktop_EnableCredSspSupport => true;
    public static uint RemoteDesktop_AuthenticationLevel => 2; // Warn if server authentication fails

    public static NetworkConnectionType RemoteDesktop_NetworkConnectionType =>
        NetworkConnectionType.DetectAutomatically;

    // Terminal
    public static string Terminal_Command => "Set-Location ~";
    public static ExecutionPolicy Terminal_ExecutionPolicy => ExecutionPolicy.RemoteSigned;

    // PuTTY
    public static ConnectionMode PuTTY_DefaultConnectionMode => ConnectionMode.SSH;
    public static string PuTTY_DefaultProfile => "NETworkManager";
    public static LogMode PuTTY_LogMode => LogMode.SessionLog;

    public static string PuTTY_LogPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AssemblyManager.Current.Name, "PuTTY_Log");

    public static string PuTTY_LogFileName => "&H_&Y-&M-&D_&T.log";
    public static int PuTTY_SSHPort => 22;
    public static string PuTTY_SerialLine => "COM1";
    public static int PuTTY_TelnetPort => 23;
    public static int PuTTY_BaudRate => 9600;
    public static int PuTTY_RloginPort => 513;
    public static int PuTTY_RawPort => 23;

    // TigerVNC
    public static int TigerVNC_DefaultVNCPort => 5900;

    // WebConsole
    public static bool WebConsole_ShowAddressBar => true;
    public static bool WebConsole_IsStatusBarEnabled => true;
    public static bool WebConsole_IsPasswordSaveEnabled => true;

    // WebConsole (constants)
    public static string WebConsole_Cache =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AssemblyManager.Current.Name, "WebConsole_Cache");

    // SNMP
    public static WalkMode SNMP_WalkMode => WalkMode.WithinSubtree;
    public static int SNMP_Timeout_v2 => 60; // s
    public static SNMPMode SNMP_Mode => SNMPMode.Walk;
    public static SNMPVersion SNMP_Version => SNMPVersion.V2C;
    public static SNMPV3Security SNMP_Security => SNMPV3Security.AuthPriv;
    public static SNMPV3AuthenticationProvider SNMP_AuthenticationProvider => SNMPV3AuthenticationProvider.SHA1;
    public static SNMPV3PrivacyProvider SNMP_PrivacyProvider => SNMPV3PrivacyProvider.AES;
    public static ExportFileType SNMP_ExportFileType => ExportFileType.Csv;

    // SNTP Lookup
    public static int SNTPLookup_Timeout => 4000; // ms
    public static bool SNTPLookup_ShowLocalTime => false;
    public static ExportFileType SNTPLookup_ExportFileType => ExportFileType.Csv;

    // Hosts File Editor
    public static ExportFileType HostsFileEditor_ExportFileType => ExportFileType.Csv;

    // Firewall
    public static ExportFileType Firewall_ExportFileType => ExportFileType.Csv;
    public static bool Firewall_ShowAllRules => false;

    // LLDP / CDP Capture
    public static LLDPCDPProtocol LLDPCDPCapture_Protocol => LLDPCDPProtocol.LldpCdp;
    public static int LLDPCDPCapture_Duration => 60; // s
    public static ExportFileType LLDPCDPCapture_ExportFileType => ExportFileType.Csv;

    // mDNS Discovery
    public static string MDNSDiscovery_ServiceType => "*";
    public static int MDNSDiscovery_Duration => 10; // s
    public static string MDNSDiscovery_InterfaceId => string.Empty;
    public static ExportFileType MDNSDiscovery_ExportFileType => ExportFileType.Csv;
    public static string MDNSDiscovery_ExportFilePath => string.Empty;

    // Wake on LAN
    public static int WakeOnLAN_Port => 9;

    // Subnet Calculator
    public static SubnetCalculatorMode SubnetCalculator_Mode => SubnetCalculatorMode.Calculator; // last used mode is the default

    // Number of subnets (Subnetting) that must be confirmed / that can be created at once
    public static int SubnetCalculator_ConfirmSubnetCount => 65536;
    public static int SubnetCalculator_MaxSubnetCount => 262144;
    public static ExportFileType SubnetCalculator_Calculator_ExportFileType => ExportFileType.Csv;
    public static ExportFileType SubnetCalculator_Subnetting_ExportFileType => ExportFileType.Csv;
    public static ExportFileType SubnetCalculator_Supernetting_ExportFileType => ExportFileType.Csv;

    // Bit Calculator
    public static BitCaluclatorUnit BitCalculator_Unit => BitCaluclatorUnit.Bytes;
    public static BitCaluclatorNotation BitCalculator_Notation => BitCaluclatorNotation.Binary;
    public static ExportFileType BitCalculator_ExportFileType => ExportFileType.Csv;

    // Lookup
    public static ExportFileType Lookup_OUI_ExportFileType => ExportFileType.Csv;
    public static ExportFileType Lookup_Port_ExportFileType => ExportFileType.Csv;

    // RDAP
    public static RDAPQueryType RDAP_QueryType => RDAPQueryType.Auto;
    public static bool RDAP_FollowReferral => true;
    public static int RDAP_Timeout => 10; // s
    public static ExportFileType RDAP_ExportFileType => ExportFileType.Json;

    // RDAP (constants)
    public static string RDAP_CachePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AssemblyManager.Current.Name, "RDAP_Cache");

    // Whois
    public static int Whois_Timeout => 10; // s
    public static ExportFileType Whois_ExportFileType => ExportFileType.Txt;

    // IP Geolocation
    public static ExportFileType IPGeolocation_ExportFileType => ExportFileType.Csv;

    // Connections
    public static ExportFileType Connections_ExportFileType => ExportFileType.Csv;

    public static AutoRefreshTimeInfo Connections_AutoRefreshTime =>
        AutoRefreshTime.GetDefaults.First(x => x.Value == 30 && x.TimeUnit == TimeUnit.Second);

    // Listeners
    public static ExportFileType Listeners_ExportFileType => ExportFileType.Csv;

    public static AutoRefreshTimeInfo Listeners_AutoRefreshTime =>
        AutoRefreshTime.GetDefaults.First(x => x.Value == 30 && x.TimeUnit == TimeUnit.Second);

    // Neighbor Table
    public static ExportFileType NeighborTable_ExportFileType => ExportFileType.Csv;

    public static AutoRefreshTimeInfo NeighborTable_AutoRefreshTime =>
        AutoRefreshTime.GetDefaults.First(x => x.Value == 30 && x.TimeUnit == TimeUnit.Second);

    #endregion
}
