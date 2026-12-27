using DnsClient;
using log4net;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Network;
using NETworkManager.Models.Terminal;
using NETworkManager.Models.PuTTY;
using NETworkManager.Models.RDAP;
using NETworkManager.Models.RemoteDesktop;
using NETworkManager.Profiles;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Net;
using System.Security;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Input;

// ReSharper disable InconsistentNaming

namespace NETworkManager.ViewModels;

public class ProfileViewModel : ViewModelBase
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(ProfileViewModel));

    #region Constructor

    public ProfileViewModel(Action<ProfileViewModel> saveCommand, Action<ProfileViewModel> cancelHandler,
        IReadOnlyCollection<string> groups, string group = null, ProfileEditMode editMode = ProfileEditMode.Add,
        ProfileInfo profile = null, ApplicationName applicationName = ApplicationName.None)
    {
        // Load the view
        ProfileViews = new CollectionViewSource { Source = ProfileViewManager.List }.View;
        ProfileViews.SortDescriptions.Add(
            new SortDescription(nameof(ProfileViewInfo.Name), ListSortDirection.Ascending));

        SaveCommand = new RelayCommand(_ => saveCommand(this));
        CancelCommand = new RelayCommand(_ => cancelHandler(this));

        var profileInfo = profile ?? new ProfileInfo();

        Name = profileInfo.Name;

        if (editMode == ProfileEditMode.Copy)
            Name += " - " + Strings.CopyNoun;

        Host = profileInfo.Host;

        Description = profileInfo.Description;

        // Try to get group (name) as parameter, then from profile, then the first in the list of groups, then the default group            
        Group = group ?? (string.IsNullOrEmpty(profileInfo.Group)
            ? groups.Count > 0 ? groups.OrderBy(x => x).First() : Strings.Default
            : profileInfo.Group);

        Groups = CollectionViewSource.GetDefaultView(groups);
        Groups.SortDescriptions.Add(new SortDescription());

        TagsCollection = new ObservableSetCollection<string>(profileInfo.TagsCollection);

        Tags = CollectionViewSource.GetDefaultView(TagsCollection);
        Tags.SortDescriptions.Add(new SortDescription("", ListSortDirection.Ascending));

        // Network Interface
        NetworkInterface_Enabled = editMode == ProfileEditMode.Add
            ? applicationName == ApplicationName.NetworkInterface
            : profileInfo.NetworkInterface_Enabled;
        _networkInterfaceBoundId = profileInfo.NetworkInterface_InterfaceId;
        _networkInterfaceBoundName = profileInfo.NetworkInterface_InterfaceName;

        // Show the bound network interface (stored name) until the network interfaces are loaded, which is only done
        // when they are needed (e.g. not for a profile with Network Interface disabled, see LoadNetworkInterfacesIfNeeded)
        if (profileInfo.NetworkInterface_BindToInterface && !string.IsNullOrEmpty(_networkInterfaceBoundId))
        {
            NetworkInterface_SelectedInterface = new NetworkInterfaceInfo
            {
                Id = _networkInterfaceBoundId,
                Name = _networkInterfaceBoundName
            };

            NetworkInterface_Interfaces.Add(NetworkInterface_SelectedInterface);
        }

        NetworkInterface_BindToInterface = profileInfo.NetworkInterface_BindToInterface;
        NetworkInterface_EnableDynamicIPAddress = !profileInfo.NetworkInterface_EnableStaticIPAddress;
        NetworkInterface_EnableStaticIPAddress = profileInfo.NetworkInterface_EnableStaticIPAddress;
        NetworkInterface_IPAddress = profileInfo.NetworkInterface_IPAddress;
        NetworkInterface_Gateway = profileInfo.NetworkInterface_Gateway;
        NetworkInterface_Subnetmask = profileInfo.NetworkInterface_Subnetmask;
        // DNS servers can only be obtained automatically with DHCP (older or imported profiles may contain both)
        NetworkInterface_EnableStaticDNS = profileInfo.NetworkInterface_EnableStaticIPAddress ||
                                           profileInfo.NetworkInterface_EnableStaticDNS;
        NetworkInterface_EnableDynamicDNS = !NetworkInterface_EnableStaticDNS;
        NetworkInterface_PrimaryDNSServer = profileInfo.NetworkInterface_PrimaryDNSServer;
        NetworkInterface_SecondaryDNSServer = profileInfo.NetworkInterface_SecondaryDNSServer;

        // IP Scanner
        IPScanner_Enabled = editMode == ProfileEditMode.Add
            ? applicationName == ApplicationName.IPScanner
            : profileInfo.IPScanner_Enabled;
        IPScanner_InheritHost = profileInfo.IPScanner_InheritHost;
        IPScanner_HostOrIPRange = profileInfo.IPScanner_HostOrIPRange;
        IPScanner_SNMP = new SNMPCredentialsViewModel(profileInfo.IPScanner_OverrideSNMP,
            profileInfo.IPScanner_SNMPVersion, profileInfo.IPScanner_SNMPCommunity, profileInfo.IPScanner_SNMPSecurity,
            profileInfo.IPScanner_SNMPUsername, profileInfo.IPScanner_SNMPAuthenticationProvider,
            profileInfo.IPScanner_SNMPAuth, profileInfo.IPScanner_SNMPPrivacyProvider, profileInfo.IPScanner_SNMPPriv,
            IsProfileFileEncrypted);
        IPScanner_WindowsCredentials = new WindowsCredentialsViewModel(profileInfo.IPScanner_UseWindowsCredentials,
            profileInfo.IPScanner_WindowsUsername, profileInfo.IPScanner_WindowsDomain,
            profileInfo.IPScanner_WindowsPassword, IsProfileFileEncrypted);

        // Port Scanner
        PortScanner_Enabled = editMode == ProfileEditMode.Add
            ? applicationName == ApplicationName.PortScanner
            : profileInfo.PortScanner_Enabled;
        PortScanner_InheritHost = profileInfo.PortScanner_InheritHost;
        PortScanner_Host = profileInfo.PortScanner_Host;
        PortScanner_OverridePorts = profileInfo.PortScanner_OverridePorts;
        PortScanner_Ports = PortProfile.Decode(profileInfo.PortScanner_Ports, profileInfo.PortScanner_PortsInput,
            SettingsManager.Current.PortScanner_PortProfiles, out var portScannerPortProfileNotFound);
        PortScanner_PortsUnresolved = portScannerPortProfileNotFound
            ? new NamedReferenceInput.Unresolved<string>(PortScanner_Ports, profileInfo.PortScanner_Ports,
                profileInfo.PortScanner_PortsInput)
            : null;

        // Ping Monitor
        PingMonitor_Enabled = editMode == ProfileEditMode.Add
            ? applicationName == ApplicationName.PingMonitor
            : profileInfo.PingMonitor_Enabled;
        PingMonitor_InheritHost = profileInfo.PingMonitor_InheritHost;
        PingMonitor_Host = profileInfo.PingMonitor_Host;
        PingMonitor_OverrideMethod = profileInfo.PingMonitor_OverrideMethod;
        PingMonitor_Method = profileInfo.PingMonitor_Method;
        PingMonitor_OverrideTcpOptions = profileInfo.PingMonitor_OverrideTcpOptions;
        PingMonitor_Port = PingMonitorPortProfile.Decode(profileInfo.PingMonitor_Port, profileInfo.PingMonitor_PortInput,
            SettingsManager.Current.PingMonitor_PortProfiles, out var pingMonitorPortProfileNotFound);
        PingMonitor_PortUnresolved = pingMonitorPortProfileNotFound
            ? new NamedReferenceInput.Unresolved<int>(PingMonitor_Port, profileInfo.PingMonitor_Port,
                profileInfo.PingMonitor_PortInput)
            : null;
        PingMonitor_Url = string.IsNullOrWhiteSpace(profileInfo.PingMonitor_Url)
            ? GlobalStaticConfiguration.PingMonitor_ProfileUrl
            : profileInfo.PingMonitor_Url;
        PingMonitor_OverrideHttpOptions = profileInfo.PingMonitor_OverrideHttpOptions;
        // The target before the method: HEAD would otherwise remember the default (Body) to restore it with GET
        PingMonitor_HttpContentTarget = profileInfo.PingMonitor_HttpContentTarget;
        PingMonitor_HttpMethod = profileInfo.PingMonitor_HttpMethod;
        _pingMonitorContentTargetBeforeHead = null;
        PingMonitor_HttpStatusCodes = profileInfo.PingMonitor_HttpStatusCodes;
        PingMonitor_HttpFollowRedirects = profileInfo.PingMonitor_HttpFollowRedirects;
        PingMonitor_HttpIgnoreCertificateErrors = profileInfo.PingMonitor_HttpIgnoreCertificateErrors;
        PingMonitor_HttpContent = profileInfo.PingMonitor_HttpContent;
        PingMonitor_HttpContentMode = profileInfo.PingMonitor_HttpContentMode;

        // Traceroute
        Traceroute_Enabled = editMode == ProfileEditMode.Add
            ? applicationName == ApplicationName.Traceroute
            : profileInfo.Traceroute_Enabled;
        Traceroute_InheritHost = profileInfo.Traceroute_InheritHost;
        Traceroute_Host = profileInfo.Traceroute_Host;
        Traceroute_OverrideMode = profileInfo.Traceroute_OverrideMode;
        Traceroute_Mode = profileInfo.Traceroute_Mode;

        // DNS Lookup
        DNSLookup_Enabled = editMode == ProfileEditMode.Add
            ? applicationName == ApplicationName.DNSLookup
            : profileInfo.DNSLookup_Enabled;
        DNSLookup_InheritHost = profileInfo.DNSLookup_InheritHost;
        DNSLookup_Host = profileInfo.DNSLookup_Host;
        DNSLookup_OverrideDNSServer = profileInfo.DNSLookup_OverrideDNSServer;

        DNSLookup_DNSServer = Models.Network.DNSServer.Decode(profileInfo.DNSLookup_DNSServer,
            profileInfo.DNSLookup_DNSServerInput, SettingsManager.Current.DNSLookup_DNSServers,
            out var dnsServerNotFound);
        DNSLookup_DNSServerUnresolved = dnsServerNotFound
            ? new NamedReferenceInput.Unresolved<string>(DNSLookup_DNSServer, profileInfo.DNSLookup_DNSServer,
                profileInfo.DNSLookup_DNSServerInput)
            : null;
        DNSLookup_OverrideQueryType = profileInfo.DNSLookup_OverrideQueryType;
        DNSLookup_QueryTypes = [.. DNSLookup.QueryTypes.OrderBy(x => x.ToString())];
        DNSLookup_QueryType = DNSLookup_QueryTypes.Contains(profileInfo.DNSLookup_QueryType)
            ? profileInfo.DNSLookup_QueryType
            : QueryType.A;

        // Remote Desktop
        RemoteDesktop_Enabled = editMode == ProfileEditMode.Add
            ? applicationName == ApplicationName.RemoteDesktop
            : profileInfo.RemoteDesktop_Enabled;
        RemoteDesktop_InheritHost = profileInfo.RemoteDesktop_InheritHost;
        RemoteDesktop_Host = profileInfo.RemoteDesktop_Host;
        RemoteDesktop_Credentials = new WindowsCredentialsViewModel(profileInfo.RemoteDesktop_UseCredentials,
            profileInfo.RemoteDesktop_Username, profileInfo.RemoteDesktop_Domain, profileInfo.RemoteDesktop_Password,
            IsProfileFileEncrypted);
        RemoteDesktop_OverrideAdminSession = profileInfo.RemoteDesktop_OverrideAdminSession;
        RemoteDesktop_AdminSession = profileInfo.RemoteDesktop_AdminSession;
        RemoteDesktop_OverrideDisplay = profileInfo.RemoteDesktop_OverrideDisplay;
        RemoteDesktop_AdjustScreenAutomatically = profileInfo.RemoteDesktop_AdjustScreenAutomatically;
        RemoteDesktop_UseCurrentViewSize = profileInfo.RemoteDesktop_UseCurrentViewSize;
        RemoteDesktop_UseFixedScreenSize = profileInfo.RemoteDesktop_UseFixedScreenSize;
        RemoteDesktop_SelectedScreenResolution = RemoteDesktop_ScreenResolutions.FirstOrDefault(x =>
            x == $"{profileInfo.RemoteDesktop_ScreenWidth}x{profileInfo.RemoteDesktop_ScreenHeight}");
        RemoteDesktop_UseCustomScreenSize = profileInfo.RemoteDesktop_UseCustomScreenSize;
        RemoteDesktop_CustomScreenWidth = profileInfo.RemoteDesktop_CustomScreenWidth.ToString();
        RemoteDesktop_CustomScreenHeight = profileInfo.RemoteDesktop_CustomScreenHeight.ToString();
        RemoteDesktop_OverrideColorDepth = profileInfo.RemoteDesktop_OverrideColorDepth;
        RemoteDesktop_SelectedColorDepth =
            RemoteDesktop_ColorDepths.FirstOrDefault(x => x == profileInfo.RemoteDesktop_ColorDepth);
        RemoteDesktop_OverridePort = profileInfo.RemoteDesktop_OverridePort;
        RemoteDesktop_Port = profileInfo.RemoteDesktop_Port;
        RemoteDesktop_OverrideViewOnly = profileInfo.RemoteDesktop_OverrideViewOnly;
        RemoteDesktop_ViewOnly = profileInfo.RemoteDesktop_ViewOnly;
        RemoteDesktop_OverrideCredSspSupport = profileInfo.RemoteDesktop_OverrideCredSspSupport;
        RemoteDesktop_EnableCredSspSupport = profileInfo.RemoteDesktop_EnableCredSspSupport;
        RemoteDesktop_OverrideAuthenticationLevel = profileInfo.RemoteDesktop_OverrideAuthenticationLevel;
        RemoteDesktop_AuthenticationLevel = profileInfo.RemoteDesktop_AuthenticationLevel;
        RemoteDesktop_OverrideGatewayServer = profileInfo.RemoteDesktop_OverrideGatewayServer;
        RemoteDesktop_EnableGatewayServer = profileInfo.RemoteDesktop_EnableGatewayServer;
        RemoteDesktop_GatewayServerHostname = profileInfo.RemoteDesktop_GatewayServerHostname;
        RemoteDesktop_GatewayServerBypassLocalAddresses = profileInfo.RemoteDesktop_GatewayServerBypassLocalAddresses;
        RemoteDesktop_GatewayServerLogonMethod = profileInfo.RemoteDesktop_GatewayServerLogonMethod;
        RemoteDesktop_GatewayServerShareCredentialsWithRemoteComputer =
            profileInfo.RemoteDesktop_GatewayServerShareCredentialsWithRemoteComputer;
        RemoteDesktop_UseGatewayServerCredentials = profileInfo.RemoteDesktop_UseGatewayServerCredentials;
        RemoteDesktop_GatewayServerUsername = profileInfo.RemoteDesktop_GatewayServerUsername;
        RemoteDesktop_GatewayServerDomain = profileInfo.RemoteDesktop_GatewayServerDomain;
        RemoteDesktop_GatewayServerPassword = profileInfo.RemoteDesktop_GatewayServerPassword;
        RemoteDesktop_OverrideAudioRedirectionMode = profileInfo.RemoteDesktop_OverrideAudioRedirectionMode;
        RemoteDesktop_AudioRedirectionMode =
            RemoteDesktop_AudioRedirectionModes.FirstOrDefault(x =>
                x == profileInfo.RemoteDesktop_AudioRedirectionMode);
        RemoteDesktop_OverrideAudioCaptureRedirectionMode =
            profileInfo.RemoteDesktop_OverrideAudioCaptureRedirectionMode;
        RemoteDesktop_AudioCaptureRedirectionMode =
            RemoteDesktop_AudioCaptureRedirectionModes.FirstOrDefault(x =>
                x == profileInfo.RemoteDesktop_AudioCaptureRedirectionMode);
        RemoteDesktop_OverrideApplyWindowsKeyCombinations =
            profileInfo.RemoteDesktop_OverrideApplyWindowsKeyCombinations;
        RemoteDesktop_KeyboardHookMode =
            RemoteDesktop_KeyboardHookModes.FirstOrDefault(x => x == profileInfo.RemoteDesktop_KeyboardHookMode);
        RemoteDesktop_OverrideRedirectClipboard = profileInfo.RemoteDesktop_OverrideRedirectClipboard;
        RemoteDesktop_RedirectClipboard = profileInfo.RemoteDesktop_RedirectClipboard;
        RemoteDesktop_OverrideRedirectDevices = profileInfo.RemoteDesktop_OverrideRedirectDevices;
        RemoteDesktop_RedirectDevices = profileInfo.RemoteDesktop_RedirectDevices;
        RemoteDesktop_OverrideRedirectDrives = profileInfo.RemoteDesktop_OverrideRedirectDrives;
        RemoteDesktop_RedirectDrives = profileInfo.RemoteDesktop_RedirectDrives;
        RemoteDesktop_OverrideRedirectPorts = profileInfo.RemoteDesktop_OverrideRedirectPorts;
        RemoteDesktop_RedirectPorts = profileInfo.RemoteDesktop_RedirectPorts;
        RemoteDesktop_OverrideRedirectSmartcards = profileInfo.RemoteDesktop_OverrideRedirectSmartcards;
        RemoteDesktop_RedirectSmartCards = profileInfo.RemoteDesktop_RedirectSmartCards;
        RemoteDesktop_OverrideRedirectPrinters = profileInfo.RemoteDesktop_OverrideRedirectPrinters;
        RemoteDesktop_RedirectPrinters = profileInfo.RemoteDesktop_RedirectPrinters;
        RemoteDesktop_OverridePersistentBitmapCaching = profileInfo.RemoteDesktop_OverridePersistentBitmapCaching;
        RemoteDesktop_PersistentBitmapCaching = profileInfo.RemoteDesktop_PersistentBitmapCaching;
        RemoteDesktop_OverrideReconnectIfTheConnectionIsDropped =
            profileInfo.RemoteDesktop_OverrideReconnectIfTheConnectionIsDropped;
        RemoteDesktop_ReconnectIfTheConnectionIsDropped = profileInfo.RemoteDesktop_ReconnectIfTheConnectionIsDropped;
        RemoteDesktop_OverrideNetworkConnectionType = profileInfo.RemoteDesktop_OverrideNetworkConnectionType;
        RemoteDesktop_NetworkConnectionType =
            RemoteDesktop_NetworkConnectionTypes.FirstOrDefault(x =>
                x == profileInfo.RemoteDesktop_NetworkConnectionType);
        RemoteDesktop_DesktopBackground = profileInfo.RemoteDesktop_DesktopBackground;
        RemoteDesktop_FontSmoothing = profileInfo.RemoteDesktop_FontSmoothing;
        RemoteDesktop_DesktopComposition = profileInfo.RemoteDesktop_DesktopComposition;
        RemoteDesktop_ShowWindowContentsWhileDragging = profileInfo.RemoteDesktop_ShowWindowContentsWhileDragging;
        RemoteDesktop_MenuAndWindowAnimation = profileInfo.RemoteDesktop_MenuAndWindowAnimation;
        RemoteDesktop_VisualStyles = profileInfo.RemoteDesktop_VisualStyles;

        // Terminal
        Terminal_Enabled = editMode == ProfileEditMode.Add
            ? applicationName == ApplicationName.Terminal
            : profileInfo.Terminal_Enabled;
        Terminal_EnableRemoteConsole = profileInfo.Terminal_EnableRemoteConsole;
        Terminal_InheritHost = profileInfo.Terminal_InheritHost;
        Terminal_Host = profileInfo.Terminal_Host;
        Terminal_OverrideConsole = profileInfo.Terminal_OverrideConsole;
        (Terminal_Consoles, Terminal_Console) = ConsoleManager.GetSelection(
            SettingsManager.Current.Terminal_Consoles, profileInfo.Terminal_ConsoleId, profileInfo.Terminal_ConsoleName);
        Terminal_OverrideCommand = profileInfo.Terminal_OverrideCommand;
        Terminal_Command = profileInfo.Terminal_Command;
        Terminal_OverrideAdditionalCommandLine = profileInfo.Terminal_OverrideAdditionalCommandLine;
        Terminal_AdditionalCommandLine = profileInfo.Terminal_AdditionalCommandLine;
        Terminal_ExecutionPolicies = Enum.GetValues(typeof(ExecutionPolicy)).Cast<ExecutionPolicy>().ToList();
        Terminal_OverrideExecutionPolicy = profileInfo.Terminal_OverrideExecutionPolicy;
        Terminal_ExecutionPolicy = profileInfo.Terminal_ExecutionPolicy;

        // PuTTY
        PuTTY_Enabled = editMode == ProfileEditMode.Add
            ? applicationName == ApplicationName.PuTTY
            : profileInfo.PuTTY_Enabled;

        switch (profileInfo.PuTTY_ConnectionMode)
        {
            // SSH is default
            case ConnectionMode.SSH:
                PuTTY_UseSSH = true;
                break;
            case ConnectionMode.Telnet:
                PuTTY_UseTelnet = true;
                break;
            case ConnectionMode.Serial:
                PuTTY_UseSerial = true;
                break;
            case ConnectionMode.Rlogin:
                PuTTY_UseRlogin = true;
                break;
            case ConnectionMode.RAW:
                PuTTY_UseRAW = true;
                break;
        }

        PuTTY_InheritHost = profileInfo.PuTTY_InheritHost;

        if (profileInfo.PuTTY_ConnectionMode != ConnectionMode.Serial)
            PuTTY_Host = profileInfo.PuTTY_HostOrSerialLine;
        else
            PuTTY_SerialLine = profileInfo.PuTTY_HostOrSerialLine;

        PuTTY_OverridePortOrBaud = profileInfo.PuTTY_OverridePortOrBaud;

        if (profileInfo.PuTTY_ConnectionMode != ConnectionMode.Serial)
            PuTTY_Port = profileInfo.PuTTY_PortOrBaud;
        else
            PuTTY_Baud = profileInfo.PuTTY_PortOrBaud;

        PuTTY_OverrideUsername = profileInfo.PuTTY_OverrideUsername;
        PuTTY_Username = profileInfo.PuTTY_Username;
        PuTTY_OverridePrivateKeyFile = profileInfo.PuTTY_OverridePrivateKeyFile;
        PuTTY_PrivateKeyFile = profileInfo.PuTTY_PrivateKeyFile;
        PuTTY_OverrideProfile = profileInfo.PuTTY_OverrideProfile;
        PuTTY_Profile = profileInfo.PuTTY_Profile;
        PuTTY_OverrideHostkey = profileInfo.PuTTY_OverrideHostkey;
        PuTTY_Hostkey = profileInfo.PuTTY_Hostkey;
        PuTTY_OverrideEnableLog = profileInfo.PuTTY_OverrideEnableLog;
        PuTTY_EnableLog = profileInfo.PuTTY_EnableLog;
        PuTTY_OverrideLogMode = profileInfo.PuTTY_OverrideLogMode;
        PuTTY_LogMode = PuTTY_LogModes.FirstOrDefault(x => x == profileInfo.PuTTY_LogMode);
        PuTTY_OverrideLogPath = profileInfo.PuTTY_OverrideLogPath;
        PuTTY_LogPath = profileInfo.PuTTY_LogPath;
        PuTTY_OverrideLogFileName = profileInfo.PuTTY_OverrideLogFileName;
        PuTTY_LogFileName = profileInfo.PuTTY_LogFileName;
        PuTTY_OverrideAdditionalCommandLine = profileInfo.PuTTY_OverrideAdditionalCommandLine;
        PuTTY_AdditionalCommandLine = profileInfo.PuTTY_AdditionalCommandLine;

        // TigerVNC
        TigerVNC_Enabled = editMode == ProfileEditMode.Add
            ? applicationName == ApplicationName.TigerVNC
            : profileInfo.TigerVNC_Enabled;
        TigerVNC_InheritHost = profileInfo.TigerVNC_InheritHost;
        TigerVNC_Host = profileInfo.TigerVNC_Host;
        TigerVNC_OverridePort = profileInfo.TigerVNC_OverridePort;
        TigerVNC_Port = profileInfo.TigerVNC_Port;

        // Web Console
        WebConsole_Enabled = editMode == ProfileEditMode.Add
            ? applicationName == ApplicationName.WebConsole
            : profileInfo.WebConsole_Enabled;
        WebConsole_Url = profileInfo.WebConsole_Url;

        // SNMP
        SNMP_Enabled = editMode == ProfileEditMode.Add
            ? applicationName == ApplicationName.SNMP
            : profileInfo.SNMP_Enabled;
        SNMP_InheritHost = profileInfo.SNMP_InheritHost;
        SNMP_Host = profileInfo.SNMP_Host;
        SNMP_OverrideOIDAndMode = profileInfo.SNMP_OverrideOIDAndMode;
        SNMP_OID = profileInfo.SNMP_OID;
        SNMP_Modes = new List<SNMPMode> { SNMPMode.Get, SNMPMode.Walk, SNMPMode.Set };
        SNMP_Mode = SNMP_Modes.FirstOrDefault(x => x == profileInfo.SNMP_Mode);
        SNMP_Credentials = new SNMPCredentialsViewModel(profileInfo.SNMP_OverrideVersionAndAuth, profileInfo.SNMP_Version,
            profileInfo.SNMP_Community, profileInfo.SNMP_Security, profileInfo.SNMP_Username, profileInfo.SNMP_AuthenticationProvider,
            profileInfo.SNMP_Auth, profileInfo.SNMP_PrivacyProvider, profileInfo.SNMP_Priv, IsProfileFileEncrypted);

        // Wake on LAN
        WakeOnLAN_Enabled = editMode == ProfileEditMode.Add
            ? applicationName == ApplicationName.WakeOnLAN
            : profileInfo.WakeOnLAN_Enabled;
        WakeOnLAN_MACAddress = profileInfo.WakeOnLAN_MACAddress;
        WakeOnLAN_OverrideBroadcast = profileInfo.WakeOnLAN_OverrideBroadcast;
        WakeOnLAN_Broadcast = profileInfo.WakeOnLAN_Broadcast;

        // RDAP
        RDAP_Enabled = editMode == ProfileEditMode.Add
            ? applicationName == ApplicationName.RDAP
            : profileInfo.RDAP_Enabled;
        RDAP_InheritHost = profileInfo.RDAP_InheritHost;
        RDAP_Query = profileInfo.RDAP_Query;
        RDAP_QueryType = profileInfo.RDAP_QueryType;

        // Whois
        Whois_Enabled = editMode == ProfileEditMode.Add
            ? applicationName == ApplicationName.Whois
            : profileInfo.Whois_Enabled;
        Whois_InheritHost = profileInfo.Whois_InheritHost;
        Whois_Domain = profileInfo.Whois_Domain;

        // IP Geolocation
        IPGeolocation_Enabled = editMode == ProfileEditMode.Add
            ? applicationName == ApplicationName.IPGeolocation
            : profileInfo.IPGeolocation_Enabled;
        IPGeolocation_InheritHost = profileInfo.IPGeolocation_InheritHost;
        IPGeolocation_Host = profileInfo.IPGeolocation_Host;

        _isLoading = false;
    }
    #endregion

    #region Methods

    private void ChangeNetworkConnectionTypeSettings(NetworkConnectionType connectionSpeed)
    {
        switch (connectionSpeed)
        {
            case NetworkConnectionType.Modem:
                RemoteDesktop_DesktopBackground = false;
                RemoteDesktop_FontSmoothing = false;
                RemoteDesktop_DesktopComposition = false;
                RemoteDesktop_ShowWindowContentsWhileDragging = false;
                RemoteDesktop_MenuAndWindowAnimation = false;
                RemoteDesktop_VisualStyles = false;
                break;
            case NetworkConnectionType.BroadbandLow:
                RemoteDesktop_DesktopBackground = false;
                RemoteDesktop_FontSmoothing = false;
                RemoteDesktop_DesktopComposition = false;
                RemoteDesktop_ShowWindowContentsWhileDragging = false;
                RemoteDesktop_MenuAndWindowAnimation = false;
                RemoteDesktop_VisualStyles = true;
                break;
            case NetworkConnectionType.Satellite:
            case NetworkConnectionType.BroadbandHigh:
                RemoteDesktop_DesktopBackground = false;
                RemoteDesktop_FontSmoothing = false;
                RemoteDesktop_DesktopComposition = true;
                RemoteDesktop_ShowWindowContentsWhileDragging = false;
                RemoteDesktop_MenuAndWindowAnimation = false;
                RemoteDesktop_VisualStyles = true;
                break;
            case NetworkConnectionType.WAN:
            case NetworkConnectionType.LAN:
                RemoteDesktop_DesktopBackground = true;
                RemoteDesktop_FontSmoothing = true;
                RemoteDesktop_DesktopComposition = true;
                RemoteDesktop_ShowWindowContentsWhileDragging = true;
                RemoteDesktop_MenuAndWindowAnimation = true;
                RemoteDesktop_VisualStyles = true;
                break;
        }
    }
    #endregion

    #region Variables

    private readonly bool _isLoading = true;

    public bool IsProfileFileEncrypted => ProfileManager.LoadedProfileFile.IsEncrypted;

    public ICollectionView ProfileViews { get; }

    #region General

    public string Name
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

    public string Host
    {
        get;
        set
        {
            if (value == field)
                return;

            // Reset, if string has changed
            if (!IsResolveHostnameRunning)
                ShowCouldNotResolveHostnameWarning = false;

            field = value;
            OnPropertyChanged();

            ValidateDNSLookupQueryType();
        }
    }

    public bool IsResolveHostnameRunning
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

    public bool ShowCouldNotResolveHostnameWarning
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

    public string Description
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

    public string Group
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

    public ICollectionView Groups { get; }

    public string Tag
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

    public ICollectionView Tags { get; }

    public ObservableSetCollection<string> TagsCollection
    {
        get;
        private init
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #region Network Interface

    public bool NetworkInterface_Enabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;

            OnPropertyChanged();

            LoadNetworkInterfacesIfNeeded();
        }
    }

    /// <summary>
    ///     ID and name of the network interface the profile is bound to (loaded from the profile).
    /// </summary>
    private readonly string _networkInterfaceBoundId;

    private readonly string _networkInterfaceBoundName;

    private bool _networkInterfacesLoaded;

    public bool NetworkInterface_BindToInterface
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();

            // Only load the network interfaces if they are needed (slows down every profile dialog)
            LoadNetworkInterfacesIfNeeded();
        }
    }

    /// <summary>
    ///     Network interfaces of this computer to bind the profile to. A bound network interface that is not found on
    ///     this computer is added (with <see cref="Strings.NotFoundOnThisComputer" />), so it is kept when the profile
    ///     is saved.
    /// </summary>
    public ObservableCollection<NetworkInterfaceInfo> NetworkInterface_Interfaces { get; } = [];

    public NetworkInterfaceInfo NetworkInterface_SelectedInterface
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
    ///     ID of the network interface to save: the selected one, or the one of the profile while the network interfaces
    ///     are not loaded (yet, or loading failed), so saving doesn't remove the binding.
    /// </summary>
    public string NetworkInterface_BoundInterfaceId =>
        NetworkInterface_SelectedInterface?.Id ?? _networkInterfaceBoundId;

    /// <summary>
    ///     Name of the network interface to save, see <see cref="NetworkInterface_BoundInterfaceId" />.
    /// </summary>
    public string NetworkInterface_BoundInterfaceName =>
        NetworkInterface_SelectedInterface?.Name ?? _networkInterfaceBoundName;

    /// <summary>
    ///     Loads the network interfaces if they are needed: Network Interface is enabled and the profile is bound (it runs
    ///     on every change of these options, but loads only once, see <see cref="LoadNetworkInterfacesAsync" />).
    /// </summary>
    private void LoadNetworkInterfacesIfNeeded()
    {
        if (NetworkInterface_Enabled && NetworkInterface_BindToInterface)
            _ = LoadNetworkInterfacesAsync();
    }

    private async Task LoadNetworkInterfacesAsync()
    {
        if (_networkInterfacesLoaded)
            return;

        _networkInterfacesLoaded = true;
        NetworkInterface_InterfacesLoadFailed = false;

        List<NetworkInterfaceInfo> networkInterfaces;

        try
        {
            // Sample network interfaces in the screenshot mode (like the Network Interface tool)
            networkInterfaces = ScreenshotData.IsEnabled
                ? ScreenshotData.CreateNetworkInterfaces()
                : await NetworkInterface.GetNetworkInterfacesAsync();
        }
        catch (Exception ex)
        {
            Log.Error("Error while loading the network interfaces.", ex);

            // Loaded again the next time the option is enabled
            _networkInterfacesLoaded = false;
            NetworkInterface_InterfacesLoadFailed = true;
            networkInterfaces = [];
        }

        NetworkInterface_Interfaces.Clear();
        networkInterfaces.ForEach(NetworkInterface_Interfaces.Add);

        // Not bound yet: the network interface last selected by the user (or configured) in the Network Interface tool
        // (saved in the settings, not one selected by a profile), or the first one if it is not available (like the
        // tool after a load, so the drop-down is not empty)
        if (string.IsNullOrEmpty(_networkInterfaceBoundId))
        {
            NetworkInterface_SelectedInterface ??= NetworkInterface.GetNetworkInterfaceToSelect(
                NetworkInterface_Interfaces, SettingsManager.Current.NetworkInterface_InterfaceId, null);

            return;
        }

        var boundInterface = NetworkInterface.FindById(NetworkInterface_Interfaces, _networkInterfaceBoundId);

        if (boundInterface == null)
        {
            // Kept, so the profile can be saved without changing it (not "not found" if the list couldn't be loaded)
            boundInterface = new NetworkInterfaceInfo
            {
                Id = _networkInterfaceBoundId,
                Name = _networkInterfaceBoundName,
                Description = NetworkInterface_InterfacesLoadFailed ? string.Empty : Strings.NotFoundOnThisComputer
            };

            NetworkInterface_Interfaces.Add(boundInterface);
        }

        NetworkInterface_SelectedInterface = boundInterface;
    }

    /// <summary>
    ///     The network interfaces could not be loaded (a hint is shown, they are loaded again when the option is enabled
    ///     again).
    /// </summary>
    public bool NetworkInterface_InterfacesLoadFailed
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool NetworkInterface_EnableDynamicIPAddress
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

    public bool NetworkInterface_EnableStaticIPAddress
    {
        get;
        set
        {
            if (value == field)
                return;

            if (value)
                NetworkInterface_EnableStaticDNS = true;

            field = value;
            OnPropertyChanged();
        }
    }

    public string NetworkInterface_IPAddress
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

    public string NetworkInterface_Subnetmask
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

    public string NetworkInterface_Gateway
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

    public bool NetworkInterface_EnableDynamicDNS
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

    public bool NetworkInterface_EnableStaticDNS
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

    public string NetworkInterface_PrimaryDNSServer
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

    public string NetworkInterface_SecondaryDNSServer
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

    #region IP Scanner

    public bool IPScanner_Enabled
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

    public bool IPScanner_InheritHost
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

    public string IPScanner_HostOrIPRange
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
    ///     Override of the SNMP version and credentials of the IP Scanner (before the ones of the group).
    /// </summary>
    public SNMPCredentialsViewModel IPScanner_SNMP { get; }

    /// <summary>
    ///     Windows credentials for the Windows host information of the IP Scanner (before the ones of the group,
    ///     otherwise the user running the application).
    /// </summary>
    public WindowsCredentialsViewModel IPScanner_WindowsCredentials { get; }

    #endregion

    #region Port Scanner

    public bool PortScanner_Enabled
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

    public bool PortScanner_InheritHost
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

    public string PortScanner_Host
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

    public bool PortScanner_OverridePorts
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

    private readonly InputSuggestions _portScannerPortsSuggestions = InputSuggestions.ForPortScannerPorts();

    /// <summary>
    /// Gets the port profiles and the ports history of the Port Scanner for the ports input (grouped).
    /// </summary>
    public ICollectionView PortScanner_PortsSuggestions => _portScannerPortsSuggestions.View;

    /// <summary>
    /// Gets the names of the port profiles for the Tab completion of the ports input of the Port Scanner.
    /// </summary>
    public IEnumerable<string> PortScanner_PortProfileNames => _portScannerPortsSuggestions.ProfileNames;

    /// <summary>
    /// Saved values of references that can't be found on this computer (see <see cref="NamedReferenceInput.Unresolved{TValue}" />),
    /// kept by <see cref="ProfileDialogManager" /> if the input isn't changed.
    /// </summary>
    public NamedReferenceInput.Unresolved<string> PortScanner_PortsUnresolved { get; }

    public NamedReferenceInput.Unresolved<int> PingMonitor_PortUnresolved { get; }

    public NamedReferenceInput.Unresolved<string> DNSLookup_DNSServerUnresolved { get; }

    public string PortScanner_Ports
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

    #region Ping Monitor

    public bool PingMonitor_Enabled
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

    public bool PingMonitor_InheritHost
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

    public string PingMonitor_Host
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
    /// Gets or sets whether the protocol overrides the one of the group (or of the input of the Ping Monitor).
    /// </summary>
    public bool PingMonitor_OverrideMethod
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

    public IReadOnlyList<HostMonitorMethod> PingMonitor_MethodItems { get; } =
        [HostMonitorMethod.ICMP, HostMonitorMethod.TCP, HostMonitorMethod.HTTP];

    public HostMonitorMethod PingMonitor_Method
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
    /// Gets or sets whether the TCP options (port) override the ones of the group (or the port of the input of the Ping Monitor), if the host is checked
    /// with TCP (independent of the protocol).
    /// </summary>
    public bool PingMonitor_OverrideTcpOptions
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
    /// Gets or sets the port input: a port ("443" or "443/tcp") or the name of a port profile of the Ping Monitor.
    /// </summary>
    public string PingMonitor_Port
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

    private readonly InputSuggestions _pingMonitorPortSuggestions = InputSuggestions.ForPingMonitorPort();

    /// <summary>
    /// Gets the port profiles and the port history of the Ping Monitor for the port input (grouped).
    /// </summary>
    public ICollectionView PingMonitor_PortSuggestions => _pingMonitorPortSuggestions.View;

    /// <summary>
    /// Gets the names of the port profiles for the Tab completion of the port input of the Ping Monitor.
    /// </summary>
    public IEnumerable<string> PingMonitor_PortProfileNames => _pingMonitorPortSuggestions.ProfileNames;

    /// <summary>
    /// Gets or sets the URL of the HTTP checks, {{Host}} is replaced by the host (e.g. "https://{{Host}}:8006/health").
    /// </summary>
    public string PingMonitor_Url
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

    // Where the content was searched before HEAD switched it to the headers (restored with GET)
    private HttpContentTarget? _pingMonitorContentTargetBeforeHead;

    /// <summary>
    /// Gets or sets whether the options of the HTTP checks override the ones of its group (or of the settings).
    /// </summary>
    public bool PingMonitor_OverrideHttpOptions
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

    public IReadOnlyList<HttpCheckMethod> PingMonitor_HttpMethods { get; } = Enum.GetValues<HttpCheckMethod>();

    /// <summary>
    /// Gets or sets the request method of the HTTP checks.
    /// </summary>
    public HttpCheckMethod PingMonitor_HttpMethod
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PingMonitor_HttpContentTargets));

            // A HEAD request has no body: the content is searched in the headers (the drop-down only offers them);
            // back to GET, a body check that was switched is a body check again
            if (!HttpCheckOptions.GetContentTargets(value).Contains(PingMonitor_HttpContentTarget))
            {
                _pingMonitorContentTargetBeforeHead = PingMonitor_HttpContentTarget;
                PingMonitor_HttpContentTarget = HttpContentTarget.Headers;
            }
            else if (value == HttpCheckMethod.GET && _pingMonitorContentTargetBeforeHead is { } target)
            {
                PingMonitor_HttpContentTarget = target;
            }

            if (value == HttpCheckMethod.GET)
                _pingMonitorContentTargetBeforeHead = null;
        }
    }

    /// <summary>
    /// Gets or sets the status codes of the HTTP checks that count as success.
    /// </summary>
    public string PingMonitor_HttpStatusCodes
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
    /// Gets or sets whether the HTTP checks follow redirects.
    /// </summary>
    public bool PingMonitor_HttpFollowRedirects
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
    /// Gets or sets whether the HTTP checks ignore certificate errors.
    /// </summary>
    public bool PingMonitor_HttpIgnoreCertificateErrors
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
    /// Gets or sets the text of the content check (empty = not checked).
    /// </summary>
    public string PingMonitor_HttpContent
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

    public IReadOnlyList<HttpContentMode> PingMonitor_HttpContentModes { get; } = Enum.GetValues<HttpContentMode>();

    /// <summary>
    /// Gets or sets how the text of the content check is matched.
    /// </summary>
    public HttpContentMode PingMonitor_HttpContentMode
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
    /// Gets where the content can be searched with the request method (HEAD: only the headers).
    /// </summary>
    public IReadOnlyList<HttpContentTarget> PingMonitor_HttpContentTargets =>
        HttpCheckOptions.GetContentTargets(PingMonitor_HttpMethod);

    /// <summary>
    /// Gets or sets where the text of the content check is searched.
    /// </summary>
    public HttpContentTarget PingMonitor_HttpContentTarget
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

    #region Traceroute

    public bool Traceroute_Enabled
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

    public bool Traceroute_InheritHost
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

    public string Traceroute_Host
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
    /// Gets or sets whether the mode overrides the one of the group (or of the Traceroute).
    /// </summary>
    public bool Traceroute_OverrideMode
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

    public IReadOnlyList<TracerouteMode> Traceroute_ModeItems { get; } = [TracerouteMode.Trace, TracerouteMode.Continuous];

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
    }

    #endregion

    #region DNS Lookup

    public bool DNSLookup_Enabled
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

    public bool DNSLookup_InheritHost
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();

            ValidateDNSLookupQueryType();
        }
    }

    public string DNSLookup_Host
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();

            ValidateDNSLookupQueryType();
        }
    }

    public bool DNSLookup_OverrideDNSServer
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

    public string DNSLookup_DNSServer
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

    private readonly InputSuggestions _dnsLookupDNSServerSuggestions = InputSuggestions.ForDNSLookupDNSServers();

    /// <summary>
    /// Gets the DNS servers and the DNS server history of DNS Lookup for the DNS server input (grouped).
    /// </summary>
    public ICollectionView DNSLookup_DNSServerSuggestions => _dnsLookupDNSServerSuggestions.View;

    /// <summary>
    /// Gets the names of the DNS servers for the Tab completion of the DNS server input of DNS Lookup.
    /// </summary>
    public IEnumerable<string> DNSLookup_DNSServerNames => _dnsLookupDNSServerSuggestions.ProfileNames;

    public bool DNSLookup_OverrideQueryType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();

            ValidateDNSLookupQueryType();
        }
    }

    public List<QueryType> DNSLookup_QueryTypes { get; }

    public QueryType DNSLookup_QueryType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();

            ValidateDNSLookupQueryType();
        }
    }

    /// <summary>
    /// Gets a value indicating whether the query type fits the host: PTR can only be looked up for IP addresses.
    /// </summary>
    public bool DNSLookup_QueryTypeIsValid
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = true;

    /// <summary>
    /// Checks if the query type of the profile fits the host (own or inherited), see
    /// <see cref="DNSLookup_QueryTypeIsValid"/>. Every address the lookup can parse is valid (also shortened IPv4
    /// forms like "127.1"), like in the DNS Lookup.
    /// </summary>
    private void ValidateDNSLookupQueryType()
    {
        if (!DNSLookup_OverrideQueryType || DNSLookup_QueryType != QueryType.PTR)
        {
            DNSLookup_QueryTypeIsValid = true;
            return;
        }

        var hosts = ((DNSLookup_InheritHost ? Host : DNSLookup_Host) ?? string.Empty).Split(';',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        DNSLookup_QueryTypeIsValid = hosts.Length > 0 && hosts.All(x => IPAddress.TryParse(x, out _));
    }

    #endregion

    #region Remote Desktop

    public bool RemoteDesktop_Enabled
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

    public bool RemoteDesktop_InheritHost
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

    public string RemoteDesktop_Host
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
    /// Credentials (username, domain, password) for Remote Desktop, see <see cref="WindowsCredentialsViewModel" />.
    /// </summary>
    public WindowsCredentialsViewModel RemoteDesktop_Credentials { get; }

    public bool RemoteDesktop_OverrideAdminSession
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

    public bool RemoteDesktop_AdminSession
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

    public bool RemoteDesktop_OverrideDisplay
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
    }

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

    public List<string> RemoteDesktop_ScreenResolutions => RemoteDesktop.ScreenResolutions;

    public int RemoteDesktop_ScreenWidth;
    public int RemoteDesktop_ScreenHeight;

    public string RemoteDesktop_SelectedScreenResolution
    {
        get;
        set
        {
            if (value == field)
                return;

            var resolution = value.Split('x');

            RemoteDesktop_ScreenWidth = int.Parse(resolution[0]);
            RemoteDesktop_ScreenHeight = int.Parse(resolution[1]);

            field = value;
            OnPropertyChanged();
        }
    }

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

    public string RemoteDesktop_CustomScreenWidth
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

    public string RemoteDesktop_CustomScreenHeight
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

    public bool RemoteDesktop_OverrideColorDepth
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

    public List<int> RemoteDesktop_ColorDepths => RemoteDesktop.ColorDepths;

    public int RemoteDesktop_SelectedColorDepth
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

    public bool RemoteDesktop_OverridePort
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
    }

    public bool RemoteDesktop_OverrideViewOnly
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
    }

    public bool RemoteDesktop_OverrideCredSspSupport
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
    }

    public bool RemoteDesktop_OverrideAuthenticationLevel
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
    }

    public bool RemoteDesktop_OverrideGatewayServer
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
    }

    public IEnumerable<GatewayUserSelectedCredsSource> RemoteDesktop_GatewayServerLogonMethods =>
        Enum.GetValues(typeof(GatewayUserSelectedCredsSource)).Cast<GatewayUserSelectedCredsSource>();

    public GatewayUserSelectedCredsSource RemoteDesktop_GatewayServerLogonMethod
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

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
    }

    public bool RemoteDesktop_UseGatewayServerCredentials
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

    public string RemoteDesktop_GatewayServerUsername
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

    public string RemoteDesktop_GatewayServerDomain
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

    public bool RemoteDesktop_IsGatewayServerPasswordEmpty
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

    public SecureString RemoteDesktop_GatewayServerPassword
    {
        get;
        set
        {
            if (value == field)
                return;

            // Validate the password string
            RemoteDesktop_IsGatewayServerPasswordEmpty =
                value == null || string.IsNullOrEmpty(SecureStringHelper.ConvertToString(value));

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RemoteDesktop_OverrideAudioRedirectionMode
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

    public IEnumerable<AudioRedirectionMode> RemoteDesktop_AudioRedirectionModes =>
        Enum.GetValues(typeof(AudioRedirectionMode)).Cast<AudioRedirectionMode>();

    public AudioRedirectionMode RemoteDesktop_AudioRedirectionMode
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }


    public bool RemoteDesktop_OverrideAudioCaptureRedirectionMode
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

    public IEnumerable<AudioCaptureRedirectionMode> RemoteDesktop_AudioCaptureRedirectionModes =>
        Enum.GetValues(typeof(AudioCaptureRedirectionMode)).Cast<AudioCaptureRedirectionMode>();

    public AudioCaptureRedirectionMode RemoteDesktop_AudioCaptureRedirectionMode
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }


    public bool RemoteDesktop_OverrideApplyWindowsKeyCombinations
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

    public IEnumerable<KeyboardHookMode> RemoteDesktop_KeyboardHookModes =>
        Enum.GetValues(typeof(KeyboardHookMode)).Cast<KeyboardHookMode>();

    public KeyboardHookMode RemoteDesktop_KeyboardHookMode
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RemoteDesktop_OverrideRedirectClipboard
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
    }

    public bool RemoteDesktop_OverrideRedirectDevices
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

    public bool RemoteDesktop_OverrideRedirectDrives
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

    public bool RemoteDesktop_OverrideRedirectPorts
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

    public bool RemoteDesktop_OverrideRedirectSmartcards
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

    public bool RemoteDesktop_OverrideRedirectPrinters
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

    public bool RemoteDesktop_OverridePersistentBitmapCaching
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

    public bool RemoteDesktop_OverrideReconnectIfTheConnectionIsDropped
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

    public bool RemoteDesktop_OverrideNetworkConnectionType
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(RemoteDesktop_CanChangePerformance));
        }
    }

    public IEnumerable<NetworkConnectionType> RemoteDesktop_NetworkConnectionTypes =>
        Enum.GetValues(typeof(NetworkConnectionType)).Cast<NetworkConnectionType>();

    public NetworkConnectionType RemoteDesktop_NetworkConnectionType
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            if (!_isLoading)
                ChangeNetworkConnectionTypeSettings(value);

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(RemoteDesktop_CanChangePerformance));
        }
    }

    /// <summary>
    ///     The performance options are not used if the network connection type is detected automatically.
    /// </summary>
    public bool RemoteDesktop_CanChangePerformance => RemoteDesktop_OverrideNetworkConnectionType &&
                                                      RemoteDesktop_NetworkConnectionType !=
                                                      NetworkConnectionType.DetectAutomatically;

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

    public bool Terminal_Enabled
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

    public bool Terminal_EnableRemoteConsole
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Terminal_UseRemoteConsole));
            OnPropertyChanged(nameof(Terminal_UseCommand));
        }
    }

    public bool Terminal_InheritHost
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

    public string Terminal_Host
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

    public List<ConsoleInfo> Terminal_Consoles { get; }

    public bool Terminal_OverrideConsole
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Terminal_IsPowerShell));
            OnPropertyChanged(nameof(Terminal_UseRemoteConsole));
            OnPropertyChanged(nameof(Terminal_UseCommand));
        }
    }

    public ConsoleInfo Terminal_Console
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Terminal_IsPowerShell));
            OnPropertyChanged(nameof(Terminal_UseRemoteConsole));
            OnPropertyChanged(nameof(Terminal_UseCommand));
        }
    }

    /// <summary>
    /// Gets a value indicating whether the options for PowerShell can be used: no other console is selected (a console that
    /// isn't configured on this computer can be PowerShell).
    /// </summary>
    public bool Terminal_IsPowerShell =>
        !Terminal_OverrideConsole || Terminal_Console is null or { FilePath: null } or { IsPowerShell: true };

    public bool Terminal_UseRemoteConsole => Terminal_IsPowerShell && Terminal_EnableRemoteConsole;

    public bool Terminal_UseCommand => Terminal_IsPowerShell && !Terminal_EnableRemoteConsole;

    public bool Terminal_OverrideCommand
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
    }

    public bool Terminal_OverrideAdditionalCommandLine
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

    public List<ExecutionPolicy> Terminal_ExecutionPolicies
    {
        get;
        private init
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = new();

    public bool Terminal_OverrideExecutionPolicy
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
    }

    #endregion

    #region PuTTY

    public bool PuTTY_Enabled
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

    public bool PuTTY_InheritHost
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

    public bool PuTTY_UseSSH
    {
        get;
        set
        {
            if (value == field)
                return;

            if (value)
            {
                PuTTY_Port = SettingsManager.Current.PuTTY_SSHPort;
                PuTTY_ConnectionMode = ConnectionMode.SSH;
            }

            field = value;
            OnPropertyChanged();
        }
    }

    public bool PuTTY_UseTelnet
    {
        get;
        set
        {
            if (value == field)
                return;

            if (value)
            {
                PuTTY_Port = SettingsManager.Current.PuTTY_TelnetPort;
                PuTTY_ConnectionMode = ConnectionMode.Telnet;
            }

            field = value;
            OnPropertyChanged();
        }
    }

    public bool PuTTY_UseSerial
    {
        get;
        set
        {
            if (value == field)
                return;

            if (value)
            {
                PuTTY_Baud = SettingsManager.Current.PuTTY_BaudRate;
                PuTTY_ConnectionMode = ConnectionMode.Serial;
            }

            field = value;
            OnPropertyChanged();
        }
    }

    public bool PuTTY_UseRlogin
    {
        get;
        set
        {
            if (value == field)
                return;

            if (value)
            {
                PuTTY_Port = SettingsManager.Current.PuTTY_RloginPort;
                PuTTY_ConnectionMode = ConnectionMode.Rlogin;
            }

            field = value;
            OnPropertyChanged();
        }
    }

    public bool PuTTY_UseRAW
    {
        get;
        set
        {
            if (value == field)
                return;

            if (value)
            {
                PuTTY_Port = SettingsManager.Current.PuTTY_RawPort;
                PuTTY_ConnectionMode = ConnectionMode.RAW;
            }

            field = value;
            OnPropertyChanged();
        }
    }

    public string PuTTY_Host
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
    }

    public bool PuTTY_OverridePortOrBaud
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

    public int PuTTY_Port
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

    public int PuTTY_Baud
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

    public bool PuTTY_OverrideUsername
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

    public bool PuTTY_OverridePrivateKeyFile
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

    public bool PuTTY_OverrideProfile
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
    }

    public bool PuTTY_OverrideHostkey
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

    public string PuTTY_Hostkey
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

    public bool PuTTY_OverrideEnableLog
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

    public bool PuTTY_EnableLog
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

    public bool PuTTY_OverrideLogMode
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

    public IEnumerable<LogMode> PuTTY_LogModes => Enum.GetValues(typeof(LogMode)).Cast<LogMode>();

    public LogMode PuTTY_LogMode
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool PuTTY_OverrideLogPath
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
    }

    public bool PuTTY_OverrideLogFileName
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
    }

    public bool PuTTY_OverrideAdditionalCommandLine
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

    public ConnectionMode PuTTY_ConnectionMode
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #region TigerVNC

    public bool TigerVNC_Enabled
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

    public bool TigerVNC_InheritHost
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

    public string TigerVNC_Host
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


    public bool TigerVNC_OverridePort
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
    }

    #endregion

    #region Web Console

    public bool WebConsole_Enabled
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

    public string WebConsole_Url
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

    #region SNMP

    public bool SNMP_Enabled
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

    public bool SNMP_InheritHost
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

    public string SNMP_Host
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

    public bool SNMP_OverrideOIDAndMode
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

    public string SNMP_OID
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

    public IEnumerable<SNMPMode> SNMP_Modes { get; set; }

    public SNMPMode SNMP_Mode
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();

            // Re-validate OID if mode changed
            OnPropertyChanged(nameof(SNMP_OID));
        }
    }

    /// <summary>
    ///     Override of the SNMP version and credentials of the SNMP tool (see <see cref="SNMPCredentialsViewModel" />).
    /// </summary>
    public SNMPCredentialsViewModel SNMP_Credentials { get; }

    #endregion

    #region Wake on LAN

    public bool WakeOnLAN_Enabled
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

    public string WakeOnLAN_MACAddress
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

    public bool WakeOnLAN_OverrideBroadcast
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

    public string WakeOnLAN_Broadcast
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

    #region RDAP

    public bool RDAP_Enabled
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

    public bool RDAP_InheritHost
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

    public string RDAP_Query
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

    public List<RDAPQueryType> RDAP_QueryTypes { get; } = [.. Enum.GetValues<RDAPQueryType>()];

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
    }

    #endregion

    #region Whois

    public bool Whois_Enabled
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

    public bool Whois_InheritHost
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

    public string Whois_Domain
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

    #region IP Geolocation

    public bool IPGeolocation_Enabled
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

    public bool IPGeolocation_InheritHost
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

    public string IPGeolocation_Host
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

    #region ICommands & Actions

    public ICommand SaveCommand { get; }

    public ICommand CancelCommand { get; }

    public ICommand ResolveHostCommand => new RelayCommand(async _ => await ResolveHostActionAsync());

    private async Task ResolveHostActionAsync()
    {
        IsResolveHostnameRunning = true;

        await Task.Delay(GlobalStaticConfiguration.ApplicationUIDelayInterval);

        var dnsResult =
            await DNSClientHelper.ResolveAorAaaaAsync(Host, SettingsManager.Current.Network_ResolveHostnamePreferIPv4);

        if (!dnsResult.HasError)
            Host = dnsResult.Value.ToString();
        else
            ShowCouldNotResolveHostnameWarning = true;

        IsResolveHostnameRunning = false;
    }

    public ICommand AddTagCommand => new RelayCommand(_ => AddTagAction());

    private void AddTagAction()
    {
        var tagsToAdd = Tag.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var tag in tagsToAdd)
            TagsCollection.Add(tag);

        Tag = string.Empty;
    }

    public ICommand RemoveTagCommand => new RelayCommand(RemoveTagAction);

    private void RemoveTagAction(object param)
    {
        if (param is not string tag)
            return;

        TagsCollection.Remove(tag);
    }
    #endregion
}