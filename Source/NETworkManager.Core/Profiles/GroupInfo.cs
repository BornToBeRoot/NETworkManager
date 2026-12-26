using DnsClient;
using NETworkManager.Models.Network;
using NETworkManager.Models.PowerShell;
using NETworkManager.Models.PuTTY;
using NETworkManager.Models.RemoteDesktop;
using NETworkManager.Settings;
using System.Collections.Generic;
using System.Security;
using System.Xml.Serialization;

namespace NETworkManager.Profiles;

/// <summary>
///     Class represents a group.
/// </summary>
public class GroupInfo
{
    /// <summary>
    ///     Initializes a new instance of the<see cref="GroupInfo" /> class.
    /// </summary>
    public GroupInfo()
    {
        Profiles = [];
    }

    /// <summary>
    ///     Initializes a new instance of the<see cref="GroupInfo" /> class with name.
    /// </summary>
    public GroupInfo(string name) : this()
    {
        Name = name;
    }

    /// <summary>
    ///     Initializes a new instance of the<see cref="GroupInfo" /> class with properties.
    /// </summary>
    public GroupInfo(GroupInfo group) : this(group.Name)
    {
        // General
        Description = group.Description;

        // Profiles
        Profiles = group.Profiles;

        // IP Scanner
        IPScanner_OverrideSNMP = group.IPScanner_OverrideSNMP;
        IPScanner_SNMPVersion = group.IPScanner_SNMPVersion;
        IPScanner_SNMPCommunity = group.IPScanner_SNMPCommunity;
        IPScanner_SNMPSecurity = group.IPScanner_SNMPSecurity;
        IPScanner_SNMPUsername = group.IPScanner_SNMPUsername;
        IPScanner_SNMPAuthenticationProvider = group.IPScanner_SNMPAuthenticationProvider;
        IPScanner_SNMPAuth = group.IPScanner_SNMPAuth;
        IPScanner_SNMPPrivacyProvider = group.IPScanner_SNMPPrivacyProvider;
        IPScanner_SNMPPriv = group.IPScanner_SNMPPriv;
        IPScanner_UseWindowsCredentials = group.IPScanner_UseWindowsCredentials;
        IPScanner_WindowsUsername = group.IPScanner_WindowsUsername;
        IPScanner_WindowsDomain = group.IPScanner_WindowsDomain;
        IPScanner_WindowsPassword = group.IPScanner_WindowsPassword;

        // Port Scanner
        PortScanner_OverridePorts = group.PortScanner_OverridePorts;
        PortScanner_Ports = group.PortScanner_Ports;
        PortScanner_PortsInput = group.PortScanner_PortsInput;

        // Ping Monitor
        PingMonitor_OverrideMethod = group.PingMonitor_OverrideMethod;
        PingMonitor_Method = group.PingMonitor_Method;
        PingMonitor_OverrideTcpOptions = group.PingMonitor_OverrideTcpOptions;
        PingMonitor_Port = group.PingMonitor_Port;
        PingMonitor_PortInput = group.PingMonitor_PortInput;
        PingMonitor_OverrideHttpOptions = group.PingMonitor_OverrideHttpOptions;
        PingMonitor_HttpMethod = group.PingMonitor_HttpMethod;
        PingMonitor_HttpStatusCodes = group.PingMonitor_HttpStatusCodes;
        PingMonitor_HttpFollowRedirects = group.PingMonitor_HttpFollowRedirects;
        PingMonitor_HttpIgnoreCertificateErrors = group.PingMonitor_HttpIgnoreCertificateErrors;
        PingMonitor_HttpContent = group.PingMonitor_HttpContent;
        PingMonitor_HttpContentMode = group.PingMonitor_HttpContentMode;
        PingMonitor_HttpContentTarget = group.PingMonitor_HttpContentTarget;

        // Traceroute
        Traceroute_OverrideMode = group.Traceroute_OverrideMode;
        Traceroute_Mode = group.Traceroute_Mode;

        // DNS Lookup
        DNSLookup_OverrideDNSServer = group.DNSLookup_OverrideDNSServer;
        DNSLookup_DNSServer = group.DNSLookup_DNSServer;
        DNSLookup_DNSServerInput = group.DNSLookup_DNSServerInput;
        DNSLookup_OverrideQueryType = group.DNSLookup_OverrideQueryType;
        DNSLookup_QueryType = group.DNSLookup_QueryType;

        // Remote Desktop
        RemoteDesktop_UseCredentials = group.RemoteDesktop_UseCredentials;
        RemoteDesktop_Username = group.RemoteDesktop_Username;
        RemoteDesktop_Domain = group.RemoteDesktop_Domain;
        RemoteDesktop_Password = group.RemoteDesktop_Password;
        RemoteDesktop_OverrideAdminSession = group.RemoteDesktop_OverrideAdminSession;
        RemoteDesktop_AdminSession = group.RemoteDesktop_AdminSession;
        RemoteDesktop_OverrideDisplay = group.RemoteDesktop_OverrideDisplay;
        RemoteDesktop_AdjustScreenAutomatically = group.RemoteDesktop_AdjustScreenAutomatically;
        RemoteDesktop_UseCurrentViewSize = group.RemoteDesktop_UseCurrentViewSize;
        RemoteDesktop_UseFixedScreenSize = group.RemoteDesktop_UseFixedScreenSize;
        RemoteDesktop_ScreenWidth = group.RemoteDesktop_ScreenWidth;
        RemoteDesktop_ScreenHeight = group.RemoteDesktop_ScreenHeight;
        RemoteDesktop_UseCustomScreenSize = group.RemoteDesktop_UseCustomScreenSize;
        RemoteDesktop_CustomScreenWidth = group.RemoteDesktop_CustomScreenWidth;
        RemoteDesktop_CustomScreenHeight = group.RemoteDesktop_CustomScreenHeight;
        RemoteDesktop_OverrideColorDepth = group.RemoteDesktop_OverrideColorDepth;
        RemoteDesktop_ColorDepth = group.RemoteDesktop_ColorDepth;
        RemoteDesktop_OverridePort = group.RemoteDesktop_OverridePort;
        RemoteDesktop_Port = group.RemoteDesktop_Port;
        RemoteDesktop_OverrideViewOnly = group.RemoteDesktop_OverrideViewOnly;
        RemoteDesktop_ViewOnly = group.RemoteDesktop_ViewOnly;
        RemoteDesktop_OverrideCredSspSupport = group.RemoteDesktop_OverrideCredSspSupport;
        RemoteDesktop_EnableCredSspSupport = group.RemoteDesktop_EnableCredSspSupport;
        RemoteDesktop_OverrideAuthenticationLevel = group.RemoteDesktop_OverrideAuthenticationLevel;
        RemoteDesktop_AuthenticationLevel = group.RemoteDesktop_AuthenticationLevel;
        RemoteDesktop_OverrideGatewayServer = group.RemoteDesktop_OverrideGatewayServer;
        RemoteDesktop_EnableGatewayServer = group.RemoteDesktop_EnableGatewayServer;
        RemoteDesktop_GatewayServerHostname = group.RemoteDesktop_GatewayServerHostname;
        RemoteDesktop_GatewayServerBypassLocalAddresses = group.RemoteDesktop_GatewayServerBypassLocalAddresses;
        RemoteDesktop_GatewayServerLogonMethod = group.RemoteDesktop_GatewayServerLogonMethod;
        RemoteDesktop_GatewayServerShareCredentialsWithRemoteComputer =
            group.RemoteDesktop_GatewayServerShareCredentialsWithRemoteComputer;
        RemoteDesktop_UseGatewayServerCredentials = group.RemoteDesktop_UseGatewayServerCredentials;
        RemoteDesktop_GatewayServerUsername = group.RemoteDesktop_GatewayServerUsername;
        RemoteDesktop_GatewayServerDomain = group.RemoteDesktop_GatewayServerDomain;
        RemoteDesktop_GatewayServerPassword = group.RemoteDesktop_GatewayServerPassword;
        RemoteDesktop_OverrideAudioRedirectionMode = group.RemoteDesktop_OverrideAudioRedirectionMode;
        RemoteDesktop_AudioRedirectionMode = group.RemoteDesktop_AudioRedirectionMode;
        RemoteDesktop_OverrideAudioCaptureRedirectionMode = group.RemoteDesktop_OverrideAudioCaptureRedirectionMode;
        RemoteDesktop_AudioCaptureRedirectionMode = group.RemoteDesktop_AudioCaptureRedirectionMode;
        RemoteDesktop_OverrideApplyWindowsKeyCombinations = group.RemoteDesktop_OverrideApplyWindowsKeyCombinations;
        RemoteDesktop_KeyboardHookMode = group.RemoteDesktop_KeyboardHookMode;
        RemoteDesktop_OverrideRedirectClipboard = group.RemoteDesktop_OverrideRedirectClipboard;
        RemoteDesktop_RedirectClipboard = group.RemoteDesktop_RedirectClipboard;
        RemoteDesktop_OverrideRedirectDevices = group.RemoteDesktop_OverrideRedirectDevices;
        RemoteDesktop_RedirectDevices = group.RemoteDesktop_RedirectDevices;
        RemoteDesktop_OverrideRedirectDrives = group.RemoteDesktop_OverrideRedirectDrives;
        RemoteDesktop_RedirectDrives = group.RemoteDesktop_RedirectDrives;
        RemoteDesktop_OverrideRedirectPorts = group.RemoteDesktop_OverrideRedirectPorts;
        RemoteDesktop_RedirectPorts = group.RemoteDesktop_RedirectPorts;
        RemoteDesktop_OverrideRedirectSmartcards = group.RemoteDesktop_OverrideRedirectSmartcards;
        RemoteDesktop_RedirectSmartCards = group.RemoteDesktop_RedirectSmartCards;
        RemoteDesktop_OverrideRedirectPrinters = group.RemoteDesktop_OverrideRedirectPrinters;
        RemoteDesktop_RedirectPrinters = group.RemoteDesktop_RedirectPrinters;
        RemoteDesktop_OverridePersistentBitmapCaching = group.RemoteDesktop_OverridePersistentBitmapCaching;
        RemoteDesktop_PersistentBitmapCaching = group.RemoteDesktop_PersistentBitmapCaching;
        RemoteDesktop_OverrideReconnectIfTheConnectionIsDropped =
            group.RemoteDesktop_OverrideReconnectIfTheConnectionIsDropped;
        RemoteDesktop_ReconnectIfTheConnectionIsDropped = group.RemoteDesktop_ReconnectIfTheConnectionIsDropped;
        RemoteDesktop_OverrideNetworkConnectionType = group.RemoteDesktop_OverrideNetworkConnectionType;
        RemoteDesktop_NetworkConnectionType = group.RemoteDesktop_NetworkConnectionType;
        RemoteDesktop_OverrideDesktopBackground = group.RemoteDesktop_OverrideDesktopBackground;
        RemoteDesktop_DesktopBackground = group.RemoteDesktop_DesktopBackground;
        RemoteDesktop_OverrideFontSmoothing = group.RemoteDesktop_OverrideFontSmoothing;
        RemoteDesktop_FontSmoothing = group.RemoteDesktop_FontSmoothing;
        RemoteDesktop_OverrideDesktopComposition = group.RemoteDesktop_OverrideDesktopComposition;
        RemoteDesktop_DesktopComposition = group.RemoteDesktop_DesktopComposition;
        RemoteDesktop_OverrideShowWindowContentsWhileDragging =
            group.RemoteDesktop_OverrideShowWindowContentsWhileDragging;
        RemoteDesktop_ShowWindowContentsWhileDragging = group.RemoteDesktop_ShowWindowContentsWhileDragging;
        RemoteDesktop_OverrideMenuAndWindowAnimation = group.RemoteDesktop_OverrideMenuAndWindowAnimation;
        RemoteDesktop_MenuAndWindowAnimation = group.RemoteDesktop_MenuAndWindowAnimation;
        RemoteDesktop_OverrideVisualStyles = group.RemoteDesktop_OverrideVisualStyles;
        RemoteDesktop_VisualStyles = group.RemoteDesktop_VisualStyles;

        // PowerShell
        PowerShell_OverrideCommand = group.PowerShell_OverrideCommand;
        PowerShell_Command = group.PowerShell_Command;
        PowerShell_OverrideAdditionalCommandLine = group.PowerShell_OverrideAdditionalCommandLine;
        PowerShell_AdditionalCommandLine = group.PowerShell_AdditionalCommandLine;
        PowerShell_OverrideExecutionPolicy = group.PowerShell_OverrideExecutionPolicy;
        PowerShell_ExecutionPolicy = group.PowerShell_ExecutionPolicy;

        // PuTTY
        PuTTY_OverrideUsername = group.PuTTY_OverrideUsername;
        PuTTY_Username = group.PuTTY_Username;
        PuTTY_OverridePrivateKeyFile = group.PuTTY_OverridePrivateKeyFile;
        PuTTY_PrivateKeyFile = group.PuTTY_PrivateKeyFile;
        PuTTY_OverrideProfile = group.PuTTY_OverrideProfile;
        PuTTY_Profile = group.PuTTY_Profile;
        PuTTY_OverrideEnableLog = group.PuTTY_OverrideEnableLog;
        PuTTY_EnableLog = group.PuTTY_EnableLog;
        PuTTY_OverrideLogMode = group.PuTTY_OverrideLogMode;
        PuTTY_LogMode = group.PuTTY_LogMode;
        PuTTY_OverrideLogPath = group.PuTTY_OverrideLogPath;
        PuTTY_LogPath = group.PuTTY_LogPath;
        PuTTY_OverrideLogFileName = group.PuTTY_OverrideLogFileName;
        PuTTY_LogFileName = group.PuTTY_LogFileName;
        PuTTY_OverrideAdditionalCommandLine = group.PuTTY_OverrideAdditionalCommandLine;
        PuTTY_AdditionalCommandLine = group.PuTTY_AdditionalCommandLine;

        // TigerVNC
        TigerVNC_OverridePort = group.TigerVNC_OverridePort;
        TigerVNC_Port = group.TigerVNC_Port;

        // SNMP
        SNMP_OverrideOIDAndMode = group.SNMP_OverrideOIDAndMode;
        SNMP_OID = group.SNMP_OID;
        SNMP_Mode = group.SNMP_Mode;
        SNMP_OverrideVersionAndAuth = group.SNMP_OverrideVersionAndAuth;
        SNMP_Version = group.SNMP_Version;
        SNMP_Community = group.SNMP_Community;
        SNMP_Security = group.SNMP_Security;
        SNMP_Username = group.SNMP_Username;
        SNMP_AuthenticationProvider = group.SNMP_AuthenticationProvider;
        SNMP_Auth = group.SNMP_Auth;
        SNMP_PrivacyProvider = group.SNMP_PrivacyProvider;
        SNMP_Priv = group.SNMP_Priv;

        // Wake on LAN
        WakeOnLAN_OverrideBroadcast = group.WakeOnLAN_OverrideBroadcast;
        WakeOnLAN_Broadcast = group.WakeOnLAN_Broadcast;
    }

    /// <summary>
    ///     Name of the group.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    ///    Description of the group.
    /// </summary>
    public string Description { get; set; }

    [XmlIgnore] public bool IsDynamic { get; set; }

    [XmlIgnore] public List<ProfileInfo> Profiles { get; set; }

    /// <summary>
    ///     Use the SNMP version and credentials below for the IP Scanner instead of the settings (a profile before its
    ///     group), see <see cref="Application.IPScanner.GetSNMPCredentials" />.
    /// </summary>
    public bool IPScanner_OverrideSNMP { get; set; }

    public SNMPVersion IPScanner_SNMPVersion { get; set; } = GlobalStaticConfiguration.IPScanner_SNMPVersion;
    [XmlIgnore] public SecureString IPScanner_SNMPCommunity { get; set; }
    public SNMPV3Security IPScanner_SNMPSecurity { get; set; } = GlobalStaticConfiguration.SNMP_Security;
    public string IPScanner_SNMPUsername { get; set; }

    public SNMPV3AuthenticationProvider IPScanner_SNMPAuthenticationProvider { get; set; } =
        GlobalStaticConfiguration.SNMP_AuthenticationProvider;

    [XmlIgnore] public SecureString IPScanner_SNMPAuth { get; set; }

    public SNMPV3PrivacyProvider IPScanner_SNMPPrivacyProvider { get; set; } =
        GlobalStaticConfiguration.SNMP_PrivacyProvider;

    [XmlIgnore] public SecureString IPScanner_SNMPPriv { get; set; }

    /// <summary>
    ///     Use the Windows credentials below for the Windows host information of the IP Scanner instead of the user
    ///     running the application (a profile before its group), see
    ///     <see cref="Application.IPScanner.GetWindowsCredentials" />.
    /// </summary>
    public bool IPScanner_UseWindowsCredentials { get; set; }

    public string IPScanner_WindowsUsername { get; set; }
    public string IPScanner_WindowsDomain { get; set; }
    [XmlIgnore] public SecureString IPScanner_WindowsPassword { get; set; }

    public bool PortScanner_OverridePorts { get; set; }

    /// <summary>
    ///     Use the protocol (<see cref="PingMonitor_Method" />) of the group for its profiles (a profile can override it),
    ///     otherwise the input of the Ping Monitor.
    /// </summary>
    public bool PingMonitor_OverrideMethod { get; set; }

    /// <summary>
    ///     Protocol of the checks (ICMP, TCP or HTTP).
    /// </summary>
    public HostMonitorMethod PingMonitor_Method { get; set; } = HostMonitorMethod.ICMP;

    /// <summary>
    ///     Use the TCP options (<see cref="PingMonitor_Port" />) of the group for its profiles (a profile can override
    ///     them), otherwise the input of the Ping Monitor. Independent of the protocol of the group.
    /// </summary>
    public bool PingMonitor_OverrideTcpOptions { get; set; }

    /// <summary>
    ///     Port of the TCP checks (one port, the Ping Monitor is not a port scanner). If a port profile was selected, its
    ///     port at the time the group was saved - used if the port profile of <see cref="PingMonitor_PortInput" /> can't be
    ///     found (e.g. a profile file from another computer). 0 if none.
    /// </summary>
    public int PingMonitor_Port { get; set; }

    /// <summary>
    ///     Port profile of the Ping Monitor, referenced by its ID (e.g. "{8f1c...}"), so it is also found after a rename.
    ///     Null if a port was entered.
    /// </summary>
    public string PingMonitor_PortInput { get; set; }

    /// <summary>
    ///     Use the options of the HTTP checks (<c>PingMonitor_Http*</c>) of the group instead of the ones of the settings.
    /// </summary>
    public bool PingMonitor_OverrideHttpOptions { get; set; }

    /// <summary>
    ///     Request method of the HTTP checks.
    /// </summary>
    public HttpCheckMethod PingMonitor_HttpMethod { get; set; } = HttpCheckMethod.GET;

    /// <summary>
    ///     Status codes of the HTTP checks that count as success (e.g. "200-399"), see <see cref="HttpStatusCodeList" />.
    /// </summary>
    public string PingMonitor_HttpStatusCodes { get; set; } = GlobalStaticConfiguration.PingMonitor_HTTPStatusCodes;

    /// <summary>
    ///     Follow redirects of the HTTP checks.
    /// </summary>
    public bool PingMonitor_HttpFollowRedirects { get; set; } = true;

    /// <summary>
    ///     Ignore certificate errors of the HTTP checks (e.g. a self-signed certificate of a device).
    /// </summary>
    public bool PingMonitor_HttpIgnoreCertificateErrors { get; set; }

    /// <summary>
    ///     Text of the content check of the HTTP checks, null or empty if the content is not checked.
    /// </summary>
    public string PingMonitor_HttpContent { get; set; }

    /// <summary>
    ///     How the text of the content check is matched.
    /// </summary>
    public HttpContentMode PingMonitor_HttpContentMode { get; set; } = HttpContentMode.Contains;

    /// <summary>
    ///     Where the text of the content check is searched.
    /// </summary>
    public HttpContentTarget PingMonitor_HttpContentTarget { get; set; } = HttpContentTarget.Body;

    /// <summary>
    ///     Use the mode (<see cref="Traceroute_Mode" />) of the group for its profiles (a profile can override it),
    ///     otherwise the mode of the Traceroute.
    /// </summary>
    public bool Traceroute_OverrideMode { get; set; }

    /// <summary>
    ///     Mode of the traceroute (trace once or continuous).
    /// </summary>
    public TracerouteMode Traceroute_Mode { get; set; } = TracerouteMode.Trace;

    /// <summary>
    ///     Ports to scan (ports and port ranges) for the profiles of the group, see
    ///     <see cref="ProfileInfo.PortScanner_Ports" />.
    /// </summary>
    public string PortScanner_Ports { get; set; }

    /// <summary>
    ///     Ports as entered, if they contain port profiles, see <see cref="ProfileInfo.PortScanner_PortsInput" />.
    /// </summary>
    public string PortScanner_PortsInput { get; set; }

    public bool DNSLookup_OverrideDNSServer { get; set; }

    /// <summary>
    ///     DNS servers for the profiles of the group, see <see cref="ProfileInfo.DNSLookup_DNSServer" />.
    /// </summary>
    public string DNSLookup_DNSServer { get; set; }

    /// <summary>
    ///     DNS servers as entered, if they contain DNS servers by name, see
    ///     <see cref="ProfileInfo.DNSLookup_DNSServerInput" />.
    /// </summary>
    public string DNSLookup_DNSServerInput { get; set; }

    /// <summary>
    ///     The profiles of the group with hostnames use <see cref="DNSLookup_QueryType" /> (profiles with IP addresses
    ///     keep PTR, a profile with its own type keeps it).
    /// </summary>
    public bool DNSLookup_OverrideQueryType { get; set; }

    /// <summary>
    ///     Query type for the profiles of the group with hostnames (never PTR).
    /// </summary>
    public QueryType DNSLookup_QueryType { get; set; } = QueryType.A;

    public bool RemoteDesktop_UseCredentials { get; set; }
    public string RemoteDesktop_Username { get; set; }
    public string RemoteDesktop_Domain { get; set; }

    [XmlIgnore] public SecureString RemoteDesktop_Password { get; set; }

    public bool RemoteDesktop_OverrideAdminSession { get; set; }
    public bool RemoteDesktop_AdminSession { get; set; }
    public bool RemoteDesktop_OverrideDisplay { get; set; }
    public bool RemoteDesktop_AdjustScreenAutomatically { get; set; }

    public bool RemoteDesktop_UseCurrentViewSize { get; set; } =
        GlobalStaticConfiguration.RemoteDesktop_UseCurrentViewSize;

    public bool RemoteDesktop_UseFixedScreenSize { get; set; }
    public int RemoteDesktop_ScreenWidth { get; set; } = GlobalStaticConfiguration.RemoteDesktop_ScreenWidth;
    public int RemoteDesktop_ScreenHeight { get; set; } = GlobalStaticConfiguration.RemoteDesktop_ScreenHeight;
    public bool RemoteDesktop_UseCustomScreenSize { get; set; }
    public int RemoteDesktop_CustomScreenWidth { get; set; }
    public int RemoteDesktop_CustomScreenHeight { get; set; }
    public bool RemoteDesktop_OverrideColorDepth { get; set; }
    public int RemoteDesktop_ColorDepth { get; set; } = GlobalStaticConfiguration.RemoteDesktop_ColorDepth;
    public bool RemoteDesktop_OverridePort { get; set; }
    public int RemoteDesktop_Port { get; set; } = GlobalStaticConfiguration.RemoteDesktop_Port;
    public bool RemoteDesktop_OverrideViewOnly { get; set; }
    public bool RemoteDesktop_ViewOnly { get; set; } = GlobalStaticConfiguration.RemoteDesktop_ViewOnly;
    public bool RemoteDesktop_OverrideCredSspSupport { get; set; }

    public bool RemoteDesktop_EnableCredSspSupport { get; set; } =
        GlobalStaticConfiguration.RemoteDesktop_EnableCredSspSupport;

    public bool RemoteDesktop_OverrideAuthenticationLevel { get; set; }

    public uint RemoteDesktop_AuthenticationLevel { get; set; } =
        GlobalStaticConfiguration.RemoteDesktop_AuthenticationLevel;

    public bool RemoteDesktop_OverrideGatewayServer { get; set; }
    public bool RemoteDesktop_EnableGatewayServer { get; set; }
    public string RemoteDesktop_GatewayServerHostname { get; set; }

    public bool RemoteDesktop_GatewayServerBypassLocalAddresses { get; set; } =
        GlobalStaticConfiguration.RemoteDesktop_GatewayServerBypassLocalAddresses;

    public GatewayUserSelectedCredsSource RemoteDesktop_GatewayServerLogonMethod { get; set; } =
        GlobalStaticConfiguration.RemoteDesktop_GatewayServerLogonMethod;

    public bool RemoteDesktop_GatewayServerShareCredentialsWithRemoteComputer { get; set; } =
        GlobalStaticConfiguration.RemoteDesktop_GatewayServerShareCredentialsWithRemoteComputer;

    public bool RemoteDesktop_UseGatewayServerCredentials { get; set; }
    public string RemoteDesktop_GatewayServerUsername { get; set; }
    public string RemoteDesktop_GatewayServerDomain { get; set; }

    [XmlIgnore] public SecureString RemoteDesktop_GatewayServerPassword { get; set; }
    public bool RemoteDesktop_OverrideAudioRedirectionMode { get; set; }

    public AudioRedirectionMode RemoteDesktop_AudioRedirectionMode { get; set; } =
        GlobalStaticConfiguration.RemoteDesktop_AudioRedirectionMode;

    public bool RemoteDesktop_OverrideAudioCaptureRedirectionMode { get; set; }

    public AudioCaptureRedirectionMode RemoteDesktop_AudioCaptureRedirectionMode { get; set; } =
        GlobalStaticConfiguration.RemoteDesktop_AudioCaptureRedirectionMode;

    public bool RemoteDesktop_OverrideApplyWindowsKeyCombinations { get; set; }

    public KeyboardHookMode RemoteDesktop_KeyboardHookMode { get; set; } =
        GlobalStaticConfiguration.RemoteDesktop_KeyboardHookMode;

    public bool RemoteDesktop_OverrideRedirectClipboard { get; set; }
    public bool RemoteDesktop_RedirectClipboard { get; set; } = true;
    public bool RemoteDesktop_OverrideRedirectDevices { get; set; }
    public bool RemoteDesktop_RedirectDevices { get; set; }
    public bool RemoteDesktop_OverrideRedirectDrives { get; set; }
    public bool RemoteDesktop_RedirectDrives { get; set; }
    public bool RemoteDesktop_OverrideRedirectPorts { get; set; }
    public bool RemoteDesktop_RedirectPorts { get; set; }
    public bool RemoteDesktop_OverrideRedirectSmartcards { get; set; }
    public bool RemoteDesktop_RedirectSmartCards { get; set; }
    public bool RemoteDesktop_OverrideRedirectPrinters { get; set; }
    public bool RemoteDesktop_RedirectPrinters { get; set; }
    public bool RemoteDesktop_OverridePersistentBitmapCaching { get; set; }
    public bool RemoteDesktop_PersistentBitmapCaching { get; set; }
    public bool RemoteDesktop_OverrideReconnectIfTheConnectionIsDropped { get; set; }
    public bool RemoteDesktop_ReconnectIfTheConnectionIsDropped { get; set; }
    public bool RemoteDesktop_OverrideNetworkConnectionType { get; set; }
    public NetworkConnectionType RemoteDesktop_NetworkConnectionType { get; set; }
    public bool RemoteDesktop_OverrideDesktopBackground { get; set; }
    public bool RemoteDesktop_DesktopBackground { get; set; }
    public bool RemoteDesktop_OverrideFontSmoothing { get; set; }
    public bool RemoteDesktop_FontSmoothing { get; set; }
    public bool RemoteDesktop_OverrideDesktopComposition { get; set; }
    public bool RemoteDesktop_DesktopComposition { get; set; }
    public bool RemoteDesktop_OverrideShowWindowContentsWhileDragging { get; set; }
    public bool RemoteDesktop_ShowWindowContentsWhileDragging { get; set; }
    public bool RemoteDesktop_OverrideMenuAndWindowAnimation { get; set; }
    public bool RemoteDesktop_MenuAndWindowAnimation { get; set; }
    public bool RemoteDesktop_OverrideVisualStyles { get; set; }
    public bool RemoteDesktop_VisualStyles { get; set; }

    public bool PowerShell_OverrideCommand { get; set; }
    public string PowerShell_Command { get; set; }
    public bool PowerShell_OverrideAdditionalCommandLine { get; set; }
    public string PowerShell_AdditionalCommandLine { get; set; }
    public bool PowerShell_OverrideExecutionPolicy { get; set; }

    public ExecutionPolicy PowerShell_ExecutionPolicy { get; set; } =
        GlobalStaticConfiguration.PowerShell_ExecutionPolicy;

    public bool PuTTY_OverrideUsername { get; set; }
    public string PuTTY_Username { get; set; }
    public bool PuTTY_OverridePrivateKeyFile { get; set; }
    public string PuTTY_PrivateKeyFile { get; set; }
    public bool PuTTY_OverrideProfile { get; set; }
    public string PuTTY_Profile { get; set; }
    public bool PuTTY_OverrideEnableLog { get; set; }
    public bool PuTTY_EnableLog { get; set; }
    public bool PuTTY_OverrideLogMode { get; set; }
    public LogMode PuTTY_LogMode { get; set; } = GlobalStaticConfiguration.PuTTY_LogMode;
    public bool PuTTY_OverrideLogPath { get; set; }
    public string PuTTY_LogPath { get; set; } = GlobalStaticConfiguration.PuTTY_LogPath;
    public bool PuTTY_OverrideLogFileName { get; set; }
    public string PuTTY_LogFileName { get; set; } = GlobalStaticConfiguration.PuTTY_LogFileName;
    public bool PuTTY_OverrideAdditionalCommandLine { get; set; }
    public string PuTTY_AdditionalCommandLine { get; set; }

    public bool TigerVNC_OverridePort { get; set; }
    public int TigerVNC_Port { get; set; } = GlobalStaticConfiguration.TigerVNC_DefaultVNCPort;

    public bool SNMP_OverrideOIDAndMode { get; set; }
    public string SNMP_OID { get; set; }
    public SNMPMode SNMP_Mode { get; set; } = GlobalStaticConfiguration.SNMP_Mode;
    public bool SNMP_OverrideVersionAndAuth { get; set; }
    public SNMPVersion SNMP_Version { get; set; } = GlobalStaticConfiguration.SNMP_Version;
    [XmlIgnore] public SecureString SNMP_Community { get; set; }
    public SNMPV3Security SNMP_Security { get; set; } = GlobalStaticConfiguration.SNMP_Security;
    public string SNMP_Username { get; set; }

    public SNMPV3AuthenticationProvider SNMP_AuthenticationProvider { get; set; } =
        GlobalStaticConfiguration.SNMP_AuthenticationProvider;

    [XmlIgnore] public SecureString SNMP_Auth { get; set; }
    public SNMPV3PrivacyProvider SNMP_PrivacyProvider { get; set; } = GlobalStaticConfiguration.SNMP_PrivacyProvider;
    [XmlIgnore] public SecureString SNMP_Priv { get; set; }

    /// <summary>
    ///     Use the broadcast address (<see cref="WakeOnLAN_Broadcast" />) of the group for its profiles (a profile can
    ///     override it).
    /// </summary>
    public bool WakeOnLAN_OverrideBroadcast { get; set; }

    public string WakeOnLAN_Broadcast { get; set; }
}
