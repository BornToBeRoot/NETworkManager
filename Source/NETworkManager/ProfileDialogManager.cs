using MahApps.Metro.SimpleChildWindow;
using NETworkManager.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Network;
using NETworkManager.Models.PuTTY;
using NETworkManager.Models.RemoteDesktop;
using NETworkManager.Profiles;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.ViewModels;
using NETworkManager.Views;
using System;
using System.Collections.Generic;
using System.Security;
using System.Threading.Tasks;
using System.Windows;

namespace NETworkManager;

public static class ProfileDialogManager
{
    #region Methods to add and remove profile

    private static ProfileInfo ParseProfileInfo(ProfileViewModel instance)
    {
        // Port profiles and DNS servers by name are referenced by their ID (found after a rename), their ports / servers
        // are saved as well (used if one can't be found, e.g. a profile file from another computer - then the reference
        // is kept as long as the input isn't changed)
        var (portScannerPorts, portScannerPortsInput) = NamedReferenceInput.Unresolved<string>.EncodeOrKeep(
            instance.PortScanner_PortsUnresolved, instance.PortScanner_Ports,
            input => PortProfile.Encode(input, SettingsManager.Current.PortScanner_PortProfiles));
        var (pingMonitorPort, pingMonitorPortInput) = NamedReferenceInput.Unresolved<int>.EncodeOrKeep(
            instance.PingMonitor_PortUnresolved, instance.PingMonitor_Port,
            input => PingMonitorPortProfile.Encode(input, SettingsManager.Current.PingMonitor_PortProfiles));
        var (dnsLookupDNSServer, dnsLookupDNSServerInput) = NamedReferenceInput.Unresolved<string>.EncodeOrKeep(
            instance.DNSLookup_DNSServerUnresolved, instance.DNSLookup_DNSServer,
            input => DNSServer.Encode(input, SettingsManager.Current.DNSLookup_DNSServers));

        return new ProfileInfo
        {
            Name = instance.Name.Trim(),
            Host = instance.Host.Trim(),
            Description = instance.Description?.Trim(),
            Group = instance.Group.Trim(),
            TagsCollection = new ObservableSetCollection<string>(instance.TagsCollection),

            // Network Interface
            NetworkInterface_Enabled = instance.NetworkInterface_Enabled,
            NetworkInterface_BindToInterface = instance.NetworkInterface_BindToInterface,
            NetworkInterface_InterfaceId = instance.NetworkInterface_BindToInterface
                ? instance.NetworkInterface_BoundInterfaceId
                : null,
            NetworkInterface_InterfaceName = instance.NetworkInterface_BindToInterface
                ? instance.NetworkInterface_BoundInterfaceName
                : null,
            NetworkInterface_EnableStaticIPAddress = instance.NetworkInterface_EnableStaticIPAddress,
            NetworkInterface_IPAddress = instance.NetworkInterface_IPAddress?.Trim(),
            NetworkInterface_Gateway = instance.NetworkInterface_Gateway?.Trim(),
            NetworkInterface_Subnetmask = instance.NetworkInterface_Subnetmask?.Trim(),
            NetworkInterface_EnableStaticDNS = instance.NetworkInterface_EnableStaticDNS,
            NetworkInterface_PrimaryDNSServer = instance.NetworkInterface_PrimaryDNSServer?.Trim(),
            NetworkInterface_SecondaryDNSServer = instance.NetworkInterface_SecondaryDNSServer?.Trim(),

            // IP Scanner
            IPScanner_Enabled = instance.IPScanner_Enabled,
            IPScanner_InheritHost = instance.IPScanner_InheritHost,
            IPScanner_HostOrIPRange = instance.IPScanner_InheritHost
                ? instance.Host?.Trim()
                : instance.IPScanner_HostOrIPRange?.Trim(),
            IPScanner_OverrideSNMP = instance.IPScanner_SNMP.IsOverridden,
            IPScanner_SNMPVersion = instance.IPScanner_SNMP.Version,
            IPScanner_SNMPCommunity = instance.IPScanner_SNMP.CommunityToSave,
            IPScanner_SNMPSecurity = instance.IPScanner_SNMP.Security,
            IPScanner_SNMPUsername = instance.IPScanner_SNMP.Username?.Trim(),
            IPScanner_SNMPAuthenticationProvider = instance.IPScanner_SNMP.AuthenticationProvider,
            IPScanner_SNMPAuth = instance.IPScanner_SNMP.AuthToSave,
            IPScanner_SNMPPrivacyProvider = instance.IPScanner_SNMP.PrivacyProvider,
            IPScanner_SNMPPriv = instance.IPScanner_SNMP.PrivToSave,
            IPScanner_UseWindowsCredentials = instance.IPScanner_WindowsCredentials.UseCredentials,
            IPScanner_WindowsUsername = instance.IPScanner_WindowsCredentials.UsernameToSave,
            IPScanner_WindowsDomain = instance.IPScanner_WindowsCredentials.DomainToSave,
            IPScanner_WindowsPassword = instance.IPScanner_WindowsCredentials.PasswordToSave,

            // Port Scanner
            PortScanner_Enabled = instance.PortScanner_Enabled,
            PortScanner_InheritHost = instance.PortScanner_InheritHost,
            PortScanner_Host = instance.PortScanner_InheritHost
                ? instance.Host?.Trim()
                : instance.PortScanner_Host?.Trim(),
            PortScanner_OverridePorts = instance.PortScanner_OverridePorts,
            PortScanner_Ports = portScannerPorts,
            PortScanner_PortsInput = portScannerPortsInput,

            // Ping Monitor
            PingMonitor_Enabled = instance.PingMonitor_Enabled,
            PingMonitor_Method = instance.PingMonitor_Method,
            PingMonitor_Port = pingMonitorPort,
            PingMonitor_PortInput = pingMonitorPortInput,
            PingMonitor_OverrideMethod = instance.PingMonitor_OverrideMethod,
            PingMonitor_OverrideTcpOptions = instance.PingMonitor_OverrideTcpOptions,
            PingMonitor_InheritHost = instance.PingMonitor_InheritHost,
            PingMonitor_Host = instance.PingMonitor_InheritHost
                ? instance.Host?.Trim()
                : instance.PingMonitor_Host?.Trim(),
            // {{Host}} is replaced by the host when the URL is checked (see PingMonitor.GetUrl)
            PingMonitor_Url = instance.PingMonitor_Url?.Trim(),
            PingMonitor_OverrideHttpOptions = instance.PingMonitor_OverrideHttpOptions,
            PingMonitor_HttpMethod = instance.PingMonitor_HttpMethod,
            PingMonitor_HttpStatusCodes = instance.PingMonitor_HttpStatusCodes?.Trim(),
            PingMonitor_HttpFollowRedirects = instance.PingMonitor_HttpFollowRedirects,
            PingMonitor_HttpIgnoreCertificateErrors = instance.PingMonitor_HttpIgnoreCertificateErrors,
            PingMonitor_HttpContent = string.IsNullOrEmpty(instance.PingMonitor_HttpContent)
                ? null
                : instance.PingMonitor_HttpContent,
            PingMonitor_HttpContentMode = instance.PingMonitor_HttpContentMode,
            PingMonitor_HttpContentTarget = instance.PingMonitor_HttpContentTarget,

            // Traceroute
            Traceroute_Enabled = instance.Traceroute_Enabled,
            Traceroute_InheritHost = instance.Traceroute_InheritHost,
            Traceroute_Host =
                instance.Traceroute_InheritHost ? instance.Host?.Trim() : instance.Traceroute_Host?.Trim(),
            Traceroute_OverrideMode = instance.Traceroute_OverrideMode,
            Traceroute_Mode = instance.Traceroute_Mode,

            // DNS Lookup
            DNSLookup_Enabled = instance.DNSLookup_Enabled,
            DNSLookup_InheritHost = instance.DNSLookup_InheritHost,
            DNSLookup_Host = instance.DNSLookup_InheritHost ? instance.Host?.Trim() : instance.DNSLookup_Host?.Trim(),
            DNSLookup_OverrideDNSServer = instance.DNSLookup_OverrideDNSServer,
            DNSLookup_DNSServer = dnsLookupDNSServer,
            DNSLookup_DNSServerInput = dnsLookupDNSServerInput,
            DNSLookup_OverrideQueryType = instance.DNSLookup_OverrideQueryType,
            DNSLookup_QueryType = instance.DNSLookup_QueryType,

            // Remote Desktop
            RemoteDesktop_Enabled = instance.RemoteDesktop_Enabled,
            RemoteDesktop_InheritHost = instance.RemoteDesktop_InheritHost,
            RemoteDesktop_Host = instance.RemoteDesktop_InheritHost
                ? instance.Host?.Trim()
                : instance.RemoteDesktop_Host?.Trim(),
            RemoteDesktop_UseCredentials = instance.RemoteDesktop_Credentials.UseCredentials,
            RemoteDesktop_Username = instance.RemoteDesktop_Credentials.UsernameToSave,
            RemoteDesktop_Domain = instance.RemoteDesktop_Credentials.DomainToSave,
            RemoteDesktop_Password = instance.RemoteDesktop_Credentials.PasswordToSave,
            RemoteDesktop_AdminSession = instance.RemoteDesktop_AdminSession,
            RemoteDesktop_OverrideDisplay = instance.RemoteDesktop_OverrideDisplay,
            RemoteDesktop_AdjustScreenAutomatically = instance.RemoteDesktop_AdjustScreenAutomatically,
            RemoteDesktop_UseCurrentViewSize = instance.RemoteDesktop_UseCurrentViewSize,
            RemoteDesktop_UseFixedScreenSize = instance.RemoteDesktop_UseFixedScreenSize,
            RemoteDesktop_ScreenWidth = instance.RemoteDesktop_ScreenWidth,
            RemoteDesktop_ScreenHeight = instance.RemoteDesktop_ScreenHeight,
            RemoteDesktop_UseCustomScreenSize = instance.RemoteDesktop_UseCustomScreenSize,
            RemoteDesktop_CustomScreenWidth = int.Parse(instance.RemoteDesktop_CustomScreenWidth),
            RemoteDesktop_CustomScreenHeight = int.Parse(instance.RemoteDesktop_CustomScreenHeight),
            RemoteDesktop_OverrideColorDepth = instance.RemoteDesktop_OverrideColorDepth,
            RemoteDesktop_ColorDepth = instance.RemoteDesktop_SelectedColorDepth,
            RemoteDesktop_OverridePort = instance.RemoteDesktop_OverridePort,
            RemoteDesktop_Port = instance.RemoteDesktop_Port,
            RemoteDesktop_OverrideViewOnly = instance.RemoteDesktop_OverrideViewOnly,
            RemoteDesktop_ViewOnly = instance.RemoteDesktop_ViewOnly,
            RemoteDesktop_OverrideCredSspSupport = instance.RemoteDesktop_OverrideCredSspSupport,
            RemoteDesktop_EnableCredSspSupport = instance.RemoteDesktop_EnableCredSspSupport,
            RemoteDesktop_OverrideAuthenticationLevel = instance.RemoteDesktop_OverrideAuthenticationLevel,
            RemoteDesktop_AuthenticationLevel = instance.RemoteDesktop_AuthenticationLevel,
            RemoteDesktop_OverrideGatewayServer = instance.RemoteDesktop_OverrideGatewayServer,
            RemoteDesktop_EnableGatewayServer = instance.RemoteDesktop_EnableGatewayServer,
            RemoteDesktop_GatewayServerHostname = instance.RemoteDesktop_GatewayServerHostname,
            RemoteDesktop_GatewayServerBypassLocalAddresses = instance.RemoteDesktop_GatewayServerBypassLocalAddresses,
            RemoteDesktop_GatewayServerLogonMethod = instance.RemoteDesktop_GatewayServerLogonMethod,
            RemoteDesktop_GatewayServerShareCredentialsWithRemoteComputer =
                instance.RemoteDesktop_GatewayServerShareCredentialsWithRemoteComputer,
            RemoteDesktop_UseGatewayServerCredentials = instance.RemoteDesktop_UseGatewayServerCredentials,
            RemoteDesktop_GatewayServerUsername = instance.RemoteDesktop_EnableGatewayServer &&
                                                  Equals(instance.RemoteDesktop_GatewayServerLogonMethod,
                                                      GatewayUserSelectedCredsSource.Userpass) &&
                                                  instance.RemoteDesktop_UseGatewayServerCredentials
                ? instance.RemoteDesktop_GatewayServerUsername
                : string.Empty, // Remove sensitive info on disable
            RemoteDesktop_GatewayServerDomain = instance.RemoteDesktop_EnableGatewayServer &&
                                                Equals(instance.RemoteDesktop_GatewayServerLogonMethod,
                                                    GatewayUserSelectedCredsSource.Userpass) &&
                                                instance.RemoteDesktop_UseGatewayServerCredentials
                ? instance.RemoteDesktop_GatewayServerDomain
                : string.Empty, // Remove sensitive info on disable
            RemoteDesktop_GatewayServerPassword = instance.RemoteDesktop_EnableGatewayServer &&
                                                  Equals(instance.RemoteDesktop_GatewayServerLogonMethod,
                                                      GatewayUserSelectedCredsSource.Userpass) &&
                                                  instance.RemoteDesktop_UseGatewayServerCredentials
                ? instance.RemoteDesktop_GatewayServerPassword
                : new SecureString(), // Remove sensitive info on disable
            RemoteDesktop_OverrideAudioRedirectionMode = instance.RemoteDesktop_OverrideAudioRedirectionMode,
            RemoteDesktop_AudioRedirectionMode = instance.RemoteDesktop_AudioRedirectionMode,
            RemoteDesktop_OverrideAudioCaptureRedirectionMode =
                instance.RemoteDesktop_OverrideAudioCaptureRedirectionMode,
            RemoteDesktop_AudioCaptureRedirectionMode = instance.RemoteDesktop_AudioCaptureRedirectionMode,
            RemoteDesktop_OverrideApplyWindowsKeyCombinations =
                instance.RemoteDesktop_OverrideApplyWindowsKeyCombinations,
            RemoteDesktop_KeyboardHookMode = instance.RemoteDesktop_KeyboardHookMode,
            RemoteDesktop_OverrideRedirectClipboard = instance.RemoteDesktop_OverrideRedirectClipboard,
            RemoteDesktop_RedirectClipboard = instance.RemoteDesktop_RedirectClipboard,
            RemoteDesktop_OverrideRedirectDevices = instance.RemoteDesktop_OverrideRedirectDevices,
            RemoteDesktop_RedirectDevices = instance.RemoteDesktop_RedirectDevices,
            RemoteDesktop_OverrideRedirectDrives = instance.RemoteDesktop_OverrideRedirectDrives,
            RemoteDesktop_RedirectDrives = instance.RemoteDesktop_RedirectDrives,
            RemoteDesktop_OverrideRedirectPorts = instance.RemoteDesktop_OverrideRedirectPorts,
            RemoteDesktop_RedirectPorts = instance.RemoteDesktop_RedirectPorts,
            RemoteDesktop_OverrideRedirectSmartcards = instance.RemoteDesktop_OverrideRedirectSmartcards,
            RemoteDesktop_RedirectSmartCards = instance.RemoteDesktop_RedirectSmartCards,
            RemoteDesktop_OverrideRedirectPrinters = instance.RemoteDesktop_OverrideRedirectPrinters,
            RemoteDesktop_RedirectPrinters = instance.RemoteDesktop_RedirectPrinters,
            RemoteDesktop_OverridePersistentBitmapCaching = instance.RemoteDesktop_OverridePersistentBitmapCaching,
            RemoteDesktop_PersistentBitmapCaching = instance.RemoteDesktop_PersistentBitmapCaching,
            RemoteDesktop_OverrideReconnectIfTheConnectionIsDropped =
                instance.RemoteDesktop_OverrideReconnectIfTheConnectionIsDropped,
            RemoteDesktop_ReconnectIfTheConnectionIsDropped = instance.RemoteDesktop_ReconnectIfTheConnectionIsDropped,
            RemoteDesktop_OverrideNetworkConnectionType = instance.RemoteDesktop_OverrideNetworkConnectionType,
            RemoteDesktop_NetworkConnectionType = instance.RemoteDesktop_NetworkConnectionType,
            RemoteDesktop_DesktopBackground = instance.RemoteDesktop_DesktopBackground,
            RemoteDesktop_FontSmoothing = instance.RemoteDesktop_FontSmoothing,
            RemoteDesktop_DesktopComposition = instance.RemoteDesktop_DesktopComposition,
            RemoteDesktop_ShowWindowContentsWhileDragging = instance.RemoteDesktop_ShowWindowContentsWhileDragging,
            RemoteDesktop_MenuAndWindowAnimation = instance.RemoteDesktop_MenuAndWindowAnimation,
            RemoteDesktop_VisualStyles = instance.RemoteDesktop_VisualStyles,

            // PowerShell
            PowerShell_Enabled = instance.PowerShell_Enabled,
            PowerShell_EnableRemoteConsole = instance.PowerShell_EnableRemoteConsole,
            PowerShell_InheritHost = instance.PowerShell_InheritHost,
            PowerShell_Host =
                instance.PowerShell_InheritHost ? instance.Host?.Trim() : instance.PowerShell_Host?.Trim(),
            PowerShell_OverrideCommand = instance.PowerShell_OverrideCommand,
            PowerShell_Command = instance.PowerShell_Command,
            PowerShell_OverrideAdditionalCommandLine = instance.PowerShell_OverrideAdditionalCommandLine,
            PowerShell_AdditionalCommandLine = instance.PowerShell_AdditionalCommandLine,
            PowerShell_OverrideExecutionPolicy = instance.PowerShell_OverrideExecutionPolicy,
            PowerShell_ExecutionPolicy = instance.PowerShell_ExecutionPolicy,

            // PuTTY
            PuTTY_Enabled = instance.PuTTY_Enabled,
            PuTTY_ConnectionMode = instance.PuTTY_ConnectionMode,
            PuTTY_InheritHost = instance.PuTTY_InheritHost,
            PuTTY_HostOrSerialLine = instance.PuTTY_ConnectionMode == ConnectionMode.Serial
                ? instance.PuTTY_SerialLine?.Trim()
                : instance.PuTTY_InheritHost
                    ? instance.Host?.Trim()
                    : instance.PuTTY_Host?.Trim(),
            PuTTY_OverridePortOrBaud = instance.PuTTY_OverridePortOrBaud,
            PuTTY_PortOrBaud = instance.PuTTY_ConnectionMode == ConnectionMode.Serial
                ? instance.PuTTY_Baud
                : instance.PuTTY_Port,
            PuTTY_OverrideUsername = instance.PuTTY_OverrideUsername,
            PuTTY_Username = instance.PuTTY_Username?.Trim(),
            PuTTY_OverridePrivateKeyFile = instance.PuTTY_OverridePrivateKeyFile,
            PuTTY_PrivateKeyFile = instance.PuTTY_PrivateKeyFile,
            PuTTY_OverrideProfile = instance.PuTTY_OverrideProfile,
            PuTTY_Profile = instance.PuTTY_Profile?.Trim(),
            PuTTY_OverrideHostkey = instance.PuTTY_OverrideHostkey,
            PuTTY_Hostkey = instance.PuTTY_Hostkey?.Trim(),
            PuTTY_OverrideEnableLog = instance.PuTTY_OverrideEnableLog,
            PuTTY_EnableLog = instance.PuTTY_EnableLog,
            PuTTY_OverrideLogMode = instance.PuTTY_OverrideLogMode,
            PuTTY_LogMode = instance.PuTTY_LogMode,
            PuTTY_OverrideLogPath = instance.PuTTY_OverrideLogPath,
            PuTTY_LogPath = instance.PuTTY_LogPath,
            PuTTY_OverrideLogFileName = instance.PuTTY_OverrideLogFileName,
            PuTTY_LogFileName = instance.PuTTY_LogFileName,
            PuTTY_OverrideAdditionalCommandLine = instance.PuTTY_OverrideAdditionalCommandLine,
            PuTTY_AdditionalCommandLine = instance.PuTTY_AdditionalCommandLine?.Trim(),

            // TigerVNC
            TigerVNC_Enabled = instance.TigerVNC_Enabled,
            TigerVNC_InheritHost = instance.TigerVNC_InheritHost,
            TigerVNC_Host = instance.TigerVNC_InheritHost ? instance.Host?.Trim() : instance.TigerVNC_Host?.Trim(),
            TigerVNC_OverridePort = instance.TigerVNC_OverridePort,
            TigerVNC_Port = instance.TigerVNC_Port,

            // WebConsole
            WebConsole_Enabled = instance.WebConsole_Enabled,
            WebConsole_Url = instance.WebConsole_Url,

            // SNMP
            SNMP_Enabled = instance.SNMP_Enabled,
            SNMP_InheritHost = instance.SNMP_InheritHost,
            SNMP_Host = instance.SNMP_InheritHost ? instance.Host?.Trim() : instance.SNMP_Host?.Trim(),
            SNMP_OverrideOIDAndMode = instance.SNMP_OverrideOIDAndMode,
            SNMP_OID = instance.SNMP_OID,
            SNMP_Mode = instance.SNMP_Mode,
            SNMP_OverrideVersionAndAuth = instance.SNMP_Credentials.IsOverridden,
            SNMP_Version = instance.SNMP_Credentials.Version,
            SNMP_Community = instance.SNMP_Credentials.CommunityToSave,
            SNMP_Security = instance.SNMP_Credentials.Security,
            SNMP_Username = instance.SNMP_Credentials.Username,
            SNMP_AuthenticationProvider = instance.SNMP_Credentials.AuthenticationProvider,
            SNMP_Auth = instance.SNMP_Credentials.AuthToSave,
            SNMP_PrivacyProvider = instance.SNMP_Credentials.PrivacyProvider,
            SNMP_Priv = instance.SNMP_Credentials.PrivToSave,

            // Wake on LAN
            WakeOnLAN_Enabled = instance.WakeOnLAN_Enabled,
            WakeOnLAN_MACAddress = instance.WakeOnLAN_MACAddress?.Trim(),
            WakeOnLAN_Broadcast = instance.WakeOnLAN_Broadcast?.Trim(),

            // RDAP
            RDAP_Enabled = instance.RDAP_Enabled,
            RDAP_InheritHost = instance.RDAP_InheritHost,
            RDAP_Query = instance.RDAP_InheritHost ? instance.Host?.Trim() : instance.RDAP_Query?.Trim(),
            RDAP_QueryType = instance.RDAP_QueryType,

            // Whois
            Whois_Enabled = instance.Whois_Enabled,
            Whois_InheritHost = instance.Whois_InheritHost,
            Whois_Domain = instance.Whois_InheritHost ? instance.Host?.Trim() : instance.Whois_Domain?.Trim(),

            // IP Geolocation
            IPGeolocation_Enabled = instance.IPGeolocation_Enabled,
            IPGeolocation_InheritHost = instance.IPGeolocation_InheritHost,
            IPGeolocation_Host = instance.IPGeolocation_InheritHost
                ? instance.Host?.Trim()
                : instance.IPGeolocation_Host?.Trim(),
        };
    }

    #endregion

    #region Methods to add and remove group

    private static GroupInfo ParseGroupInfo(GroupViewModel instance)
    {
        var profiles = instance.Group.Profiles;

        var name = instance.Name.Trim();

        // Update group in profiles - also if only the case changed (e.g. "servers" -> "Servers"), groups are looked up
        // case-sensitive (see ProfileManager.GetGroupByName)
        if (profiles.Count > 0)
            if (!string.IsNullOrEmpty(instance.Group.Name) &&
                !string.Equals(instance.Group.Name, name, StringComparison.Ordinal))
                foreach (var profile in profiles)
                    profile.Group = name;
        //else
        //    Debug.WriteLine("Cannot update group in profiles");

        // Like the profile (see ParseProfileInfo)
        var (portScannerPorts, portScannerPortsInput) = NamedReferenceInput.Unresolved<string>.EncodeOrKeep(
            instance.PortScanner_PortsUnresolved, instance.PortScanner_Ports,
            input => PortProfile.Encode(input, SettingsManager.Current.PortScanner_PortProfiles));
        var (pingMonitorPort, pingMonitorPortInput) = NamedReferenceInput.Unresolved<int>.EncodeOrKeep(
            instance.PingMonitor_PortUnresolved, instance.PingMonitor_Port,
            input => PingMonitorPortProfile.Encode(input, SettingsManager.Current.PingMonitor_PortProfiles));
        var (dnsLookupDNSServer, dnsLookupDNSServerInput) = NamedReferenceInput.Unresolved<string>.EncodeOrKeep(
            instance.DNSLookup_DNSServerUnresolved, instance.DNSLookup_DNSServer,
            input => DNSServer.Encode(input, SettingsManager.Current.DNSLookup_DNSServers));

        return new GroupInfo
        {
            Name = name,
            Description = instance.Description?.Trim(),

            Profiles = profiles,

            // IP Scanner
            IPScanner_OverrideSNMP = instance.IPScanner_SNMP.IsOverridden,
            IPScanner_SNMPVersion = instance.IPScanner_SNMP.Version,
            IPScanner_SNMPCommunity = instance.IPScanner_SNMP.CommunityToSave,
            IPScanner_SNMPSecurity = instance.IPScanner_SNMP.Security,
            IPScanner_SNMPUsername = instance.IPScanner_SNMP.Username?.Trim(),
            IPScanner_SNMPAuthenticationProvider = instance.IPScanner_SNMP.AuthenticationProvider,
            IPScanner_SNMPAuth = instance.IPScanner_SNMP.AuthToSave,
            IPScanner_SNMPPrivacyProvider = instance.IPScanner_SNMP.PrivacyProvider,
            IPScanner_SNMPPriv = instance.IPScanner_SNMP.PrivToSave,
            IPScanner_UseWindowsCredentials = instance.IPScanner_WindowsCredentials.UseCredentials,
            IPScanner_WindowsUsername = instance.IPScanner_WindowsCredentials.UsernameToSave,
            IPScanner_WindowsDomain = instance.IPScanner_WindowsCredentials.DomainToSave,
            IPScanner_WindowsPassword = instance.IPScanner_WindowsCredentials.PasswordToSave,

            // Port Scanner
            PortScanner_OverridePorts = instance.PortScanner_OverridePorts,
            PortScanner_Ports = portScannerPorts,
            PortScanner_PortsInput = portScannerPortsInput,

            // Ping Monitor
            PingMonitor_OverrideMethod = instance.PingMonitor_OverrideMethod,
            PingMonitor_Method = instance.PingMonitor_Method,
            PingMonitor_OverrideTcpOptions = instance.PingMonitor_OverrideTcpOptions,
            PingMonitor_Port = pingMonitorPort,
            PingMonitor_PortInput = pingMonitorPortInput,
            PingMonitor_OverrideHttpOptions = instance.PingMonitor_OverrideHttpOptions,
            PingMonitor_HttpMethod = instance.PingMonitor_HttpMethod,
            PingMonitor_HttpStatusCodes = instance.PingMonitor_HttpStatusCodes?.Trim(),
            PingMonitor_HttpFollowRedirects = instance.PingMonitor_HttpFollowRedirects,
            PingMonitor_HttpIgnoreCertificateErrors = instance.PingMonitor_HttpIgnoreCertificateErrors,
            PingMonitor_HttpContent = string.IsNullOrEmpty(instance.PingMonitor_HttpContent)
                ? null
                : instance.PingMonitor_HttpContent,
            PingMonitor_HttpContentMode = instance.PingMonitor_HttpContentMode,
            PingMonitor_HttpContentTarget = instance.PingMonitor_HttpContentTarget,

            // Traceroute
            Traceroute_OverrideMode = instance.Traceroute_OverrideMode,
            Traceroute_Mode = instance.Traceroute_Mode,

            // DNS Lookup
            DNSLookup_OverrideDNSServer = instance.DNSLookup_OverrideDNSServer,
            DNSLookup_DNSServer = dnsLookupDNSServer,
            DNSLookup_DNSServerInput = dnsLookupDNSServerInput,
            DNSLookup_OverrideQueryType = instance.DNSLookup_OverrideQueryType,
            DNSLookup_QueryType = instance.DNSLookup_QueryType,

            // Remote Desktop
            RemoteDesktop_UseCredentials = instance.RemoteDesktop_Credentials.UseCredentials,
            RemoteDesktop_Username = instance.RemoteDesktop_Credentials.UsernameToSave,
            RemoteDesktop_Domain = instance.RemoteDesktop_Credentials.DomainToSave,
            RemoteDesktop_Password = instance.RemoteDesktop_Credentials.PasswordToSave,
            RemoteDesktop_AdminSession = instance.RemoteDesktop_AdminSession,
            RemoteDesktop_OverrideDisplay = instance.RemoteDesktop_OverrideDisplay,
            RemoteDesktop_AdjustScreenAutomatically = instance.RemoteDesktop_AdjustScreenAutomatically,
            RemoteDesktop_UseCurrentViewSize = instance.RemoteDesktop_UseCurrentViewSize,
            RemoteDesktop_UseFixedScreenSize = instance.RemoteDesktop_UseFixedScreenSize,
            RemoteDesktop_ScreenWidth = instance.RemoteDesktop_ScreenWidth,
            RemoteDesktop_ScreenHeight = instance.RemoteDesktop_ScreenHeight,
            RemoteDesktop_UseCustomScreenSize = instance.RemoteDesktop_UseCustomScreenSize,
            RemoteDesktop_CustomScreenWidth = int.Parse(instance.RemoteDesktop_CustomScreenWidth),
            RemoteDesktop_CustomScreenHeight = int.Parse(instance.RemoteDesktop_CustomScreenHeight),
            RemoteDesktop_OverrideColorDepth = instance.RemoteDesktop_OverrideColorDepth,
            RemoteDesktop_ColorDepth = instance.RemoteDesktop_SelectedColorDepth,
            RemoteDesktop_OverridePort = instance.RemoteDesktop_OverridePort,
            RemoteDesktop_Port = instance.RemoteDesktop_Port,
            RemoteDesktop_OverrideViewOnly = instance.RemoteDesktop_OverrideViewOnly,
            RemoteDesktop_ViewOnly = instance.RemoteDesktop_ViewOnly,
            RemoteDesktop_OverrideCredSspSupport = instance.RemoteDesktop_OverrideCredSspSupport,
            RemoteDesktop_EnableCredSspSupport = instance.RemoteDesktop_EnableCredSspSupport,
            RemoteDesktop_OverrideAuthenticationLevel = instance.RemoteDesktop_OverrideAuthenticationLevel,
            RemoteDesktop_AuthenticationLevel = instance.RemoteDesktop_AuthenticationLevel,
            RemoteDesktop_OverrideGatewayServer = instance.RemoteDesktop_OverrideGatewayServer,
            RemoteDesktop_EnableGatewayServer = instance.RemoteDesktop_EnableGatewayServer,
            RemoteDesktop_GatewayServerHostname = instance.RemoteDesktop_GatewayServerHostname,
            RemoteDesktop_GatewayServerBypassLocalAddresses = instance.RemoteDesktop_GatewayServerBypassLocalAddresses,
            RemoteDesktop_GatewayServerLogonMethod = instance.RemoteDesktop_GatewayServerLogonMethod,
            RemoteDesktop_GatewayServerShareCredentialsWithRemoteComputer =
                instance.RemoteDesktop_GatewayServerShareCredentialsWithRemoteComputer,
            RemoteDesktop_UseGatewayServerCredentials = instance.RemoteDesktop_UseGatewayServerCredentials,
            RemoteDesktop_GatewayServerUsername = instance.RemoteDesktop_EnableGatewayServer &&
                                                  Equals(instance.RemoteDesktop_GatewayServerLogonMethod,
                                                      GatewayUserSelectedCredsSource.Userpass) &&
                                                  instance.RemoteDesktop_UseGatewayServerCredentials
                ? instance.RemoteDesktop_GatewayServerUsername
                : string.Empty, // Remove sensitive info on disable
            RemoteDesktop_GatewayServerDomain = instance.RemoteDesktop_EnableGatewayServer &&
                                                Equals(instance.RemoteDesktop_GatewayServerLogonMethod,
                                                    GatewayUserSelectedCredsSource.Userpass) &&
                                                instance.RemoteDesktop_UseGatewayServerCredentials
                ? instance.RemoteDesktop_GatewayServerDomain
                : string.Empty, // Remove sensitive info on disable
            RemoteDesktop_GatewayServerPassword = instance.RemoteDesktop_EnableGatewayServer &&
                                                  Equals(instance.RemoteDesktop_GatewayServerLogonMethod,
                                                      GatewayUserSelectedCredsSource.Userpass) &&
                                                  instance.RemoteDesktop_UseGatewayServerCredentials
                ? instance.RemoteDesktop_GatewayServerPassword
                : new SecureString(), // Remove sensitive info on disable
            RemoteDesktop_OverrideAudioRedirectionMode = instance.RemoteDesktop_OverrideAudioRedirectionMode,
            RemoteDesktop_AudioRedirectionMode = instance.RemoteDesktop_AudioRedirectionMode,
            RemoteDesktop_OverrideAudioCaptureRedirectionMode =
                instance.RemoteDesktop_OverrideAudioCaptureRedirectionMode,
            RemoteDesktop_AudioCaptureRedirectionMode = instance.RemoteDesktop_AudioCaptureRedirectionMode,
            RemoteDesktop_OverrideApplyWindowsKeyCombinations =
                instance.RemoteDesktop_OverrideApplyWindowsKeyCombinations,
            RemoteDesktop_KeyboardHookMode = instance.RemoteDesktop_KeyboardHookMode,
            RemoteDesktop_OverrideRedirectClipboard = instance.RemoteDesktop_OverrideRedirectClipboard,
            RemoteDesktop_RedirectClipboard = instance.RemoteDesktop_RedirectClipboard,
            RemoteDesktop_OverrideRedirectDevices = instance.RemoteDesktop_OverrideRedirectDevices,
            RemoteDesktop_RedirectDevices = instance.RemoteDesktop_RedirectDevices,
            RemoteDesktop_OverrideRedirectDrives = instance.RemoteDesktop_OverrideRedirectDrives,
            RemoteDesktop_RedirectDrives = instance.RemoteDesktop_RedirectDrives,
            RemoteDesktop_OverrideRedirectPorts = instance.RemoteDesktop_OverrideRedirectPorts,
            RemoteDesktop_RedirectPorts = instance.RemoteDesktop_RedirectPorts,
            RemoteDesktop_OverrideRedirectSmartcards = instance.RemoteDesktop_OverrideRedirectSmartcards,
            RemoteDesktop_RedirectSmartCards = instance.RemoteDesktop_RedirectSmartCards,
            RemoteDesktop_OverrideRedirectPrinters = instance.RemoteDesktop_OverrideRedirectPrinters,
            RemoteDesktop_RedirectPrinters = instance.RemoteDesktop_RedirectPrinters,
            RemoteDesktop_OverridePersistentBitmapCaching = instance.RemoteDesktop_OverridePersistentBitmapCaching,
            RemoteDesktop_PersistentBitmapCaching = instance.RemoteDesktop_PersistentBitmapCaching,
            RemoteDesktop_OverrideReconnectIfTheConnectionIsDropped =
                instance.RemoteDesktop_OverrideReconnectIfTheConnectionIsDropped,
            RemoteDesktop_ReconnectIfTheConnectionIsDropped = instance.RemoteDesktop_ReconnectIfTheConnectionIsDropped,
            RemoteDesktop_OverrideNetworkConnectionType = instance.RemoteDesktop_OverrideNetworkConnectionType,
            RemoteDesktop_NetworkConnectionType = instance.RemoteDesktop_NetworkConnectionType,
            RemoteDesktop_DesktopBackground = instance.RemoteDesktop_DesktopBackground,
            RemoteDesktop_FontSmoothing = instance.RemoteDesktop_FontSmoothing,
            RemoteDesktop_DesktopComposition = instance.RemoteDesktop_DesktopComposition,
            RemoteDesktop_ShowWindowContentsWhileDragging = instance.RemoteDesktop_ShowWindowContentsWhileDragging,
            RemoteDesktop_MenuAndWindowAnimation = instance.RemoteDesktop_MenuAndWindowAnimation,
            RemoteDesktop_VisualStyles = instance.RemoteDesktop_VisualStyles,

            // PowerShell
            PowerShell_OverrideCommand = instance.PowerShell_OverrideCommand,
            PowerShell_Command = instance.PowerShell_Command,
            PowerShell_OverrideAdditionalCommandLine = instance.PowerShell_OverrideAdditionalCommandLine,
            PowerShell_AdditionalCommandLine = instance.PowerShell_AdditionalCommandLine,
            PowerShell_OverrideExecutionPolicy = instance.PowerShell_OverrideExecutionPolicy,
            PowerShell_ExecutionPolicy = instance.PowerShell_ExecutionPolicy,

            // PuTTY
            PuTTY_OverrideUsername = instance.PuTTY_OverrideUsername,
            PuTTY_Username = instance.PuTTY_Username?.Trim(),
            PuTTY_OverridePrivateKeyFile = instance.PuTTY_OverridePrivateKeyFile,
            PuTTY_PrivateKeyFile = instance.PuTTY_PrivateKeyFile,
            PuTTY_OverrideProfile = instance.PuTTY_OverrideProfile,
            PuTTY_Profile = instance.PuTTY_Profile?.Trim(),
            PuTTY_OverrideEnableLog = instance.PuTTY_OverrideEnableLog,
            PuTTY_EnableLog = instance.PuTTY_EnableLog,
            PuTTY_OverrideLogMode = instance.PuTTY_OverrideLogMode,
            PuTTY_LogMode = instance.PuTTY_LogMode,
            PuTTY_OverrideLogPath = instance.PuTTY_OverrideLogPath,
            PuTTY_LogPath = instance.PuTTY_LogPath,
            PuTTY_OverrideLogFileName = instance.PuTTY_OverrideLogFileName,
            PuTTY_LogFileName = instance.PuTTY_LogFileName,
            PuTTY_OverrideAdditionalCommandLine = instance.PuTTY_OverrideAdditionalCommandLine,
            PuTTY_AdditionalCommandLine = instance.PuTTY_AdditionalCommandLine?.Trim(),

            // TigerVNC
            TigerVNC_OverridePort = instance.TigerVNC_OverridePort,
            TigerVNC_Port = instance.TigerVNC_Port,

            // SNMP
            SNMP_OverrideOIDAndMode = instance.SNMP_OverrideOIDAndMode,
            SNMP_OID = instance.SNMP_OID,
            SNMP_Mode = instance.SNMP_Mode,
            SNMP_OverrideVersionAndAuth = instance.SNMP_Credentials.IsOverridden,
            SNMP_Version = instance.SNMP_Credentials.Version,
            SNMP_Community = instance.SNMP_Credentials.CommunityToSave,
            SNMP_Security = instance.SNMP_Credentials.Security,
            SNMP_Username = instance.SNMP_Credentials.Username,
            SNMP_AuthenticationProvider = instance.SNMP_Credentials.AuthenticationProvider,
            SNMP_Auth = instance.SNMP_Credentials.AuthToSave,
            SNMP_PrivacyProvider = instance.SNMP_Credentials.PrivacyProvider,
            SNMP_Priv = instance.SNMP_Credentials.PrivToSave
        };
    }

    #endregion

    #region Dialog to add, edit, copy as and delete profile

    public static Task ShowAddProfileDialog(Window parentWindow, IProfileManagerMinimal viewModel, ProfileInfo profile = null, string group = null, ApplicationName applicationName = ApplicationName.None)
    {
        var childWindow = new ProfileChildWindow(parentWindow);

        void CloseChild()
        {
            childWindow.IsOpen = false;
            Settings.ConfigurationManager.Current.IsChildWindowOpen = false;

            viewModel.OnProfileManagerDialogClose();
        }

        ProfileViewModel childWindowViewModel = new(instance =>
        {
            CloseChild();

            ProfileManager.AddProfile(ParseProfileInfo(instance));
        }, _ => CloseChild(), ProfileManager.GetGroupNames(), group, ProfileEditMode.Add, profile, applicationName);

        childWindow.Title = Strings.AddProfile;

        childWindow.DataContext = childWindowViewModel;

        viewModel.OnProfileManagerDialogOpen();

        Settings.ConfigurationManager.Current.IsChildWindowOpen = true;

        return parentWindow.ShowChildWindowAsync(childWindow);
    }

    public static Task ShowEditProfileDialog(Window parentWindow, IProfileManagerMinimal viewModel, ProfileInfo profile)
    {
        var childWindow = new ProfileChildWindow(parentWindow);

        void CloseChild()
        {
            childWindow.IsOpen = false;
            Settings.ConfigurationManager.Current.IsChildWindowOpen = false;

            viewModel.OnProfileManagerDialogClose();
        }

        ProfileViewModel childWindowViewModel = new(instance =>
        {
            CloseChild();

            ProfileManager.ReplaceProfile(profile, ParseProfileInfo(instance));
        }, _ => CloseChild(), ProfileManager.GetGroupNames(), profile.Group, ProfileEditMode.Edit, profile);

        childWindow.Title = Strings.EditProfile;

        childWindow.DataContext = childWindowViewModel;

        viewModel.OnProfileManagerDialogOpen();

        Settings.ConfigurationManager.Current.IsChildWindowOpen = true;

        return parentWindow.ShowChildWindowAsync(childWindow);
    }

    public static Task ShowCopyAsProfileDialog(Window parentWindow, IProfileManagerMinimal viewModel, ProfileInfo profile)
    {
        var childWindow = new ProfileChildWindow(parentWindow);

        void CloseChild()
        {
            childWindow.IsOpen = false;
            Settings.ConfigurationManager.Current.IsChildWindowOpen = false;

            viewModel.OnProfileManagerDialogClose();
        }

        ProfileViewModel childWindowViewModel = new(instance =>
        {
            CloseChild();

            ProfileManager.AddProfile(ParseProfileInfo(instance));
        }, _ => CloseChild(), ProfileManager.GetGroupNames(), profile.Group, ProfileEditMode.Copy, profile);

        childWindow.Title = Strings.CopyProfile;

        childWindow.DataContext = childWindowViewModel;

        viewModel.OnProfileManagerDialogOpen();

        Settings.ConfigurationManager.Current.IsChildWindowOpen = true;

        return parentWindow.ShowChildWindowAsync(childWindow);
    }

    public static async Task ShowDeleteProfileDialog(Window parentWindow, IProfileManagerMinimal viewModel, IList<ProfileInfo> profiles)
    {
        viewModel.OnProfileManagerDialogOpen();

        var result = await DialogHelper.ShowConfirmationMessageAsync(parentWindow,
            profiles.Count == 1 ? Strings.DeleteProfile : Strings.DeleteProfiles,
            profiles.Count == 1 ? Strings.DeleteProfileMessage : Strings.DeleteProfilesMessage,
            ChildWindowIcon.Info,
            Strings.Delete);

        viewModel.OnProfileManagerDialogClose();

        if (!result)
            return;

        ProfileManager.RemoveProfiles(profiles);
    }

    public static Task ShowImportProfilesDialog(Window parentWindow, IProfileManagerMinimal viewModel,
        string targetGroup)
    {
        var childWindow = new ImportProfilesChildWindow();

        void CloseChild()
        {
            childWindow.IsOpen = false;
            Settings.ConfigurationManager.Current.IsChildWindowOpen = false;

            viewModel.OnProfileManagerDialogClose();
        }

        var childWindowViewModel = new ImportProfilesViewModel(instance =>
        {
            CloseChild();

            switch (instance.SelectedMethod.Method)
            {
                case ProfileImportSource.ActiveDirectory:
                    _ = ShowSearchAdComputersDialog(parentWindow, viewModel, targetGroup, previousState: null);
                    break;
                case ProfileImportSource.Csv:
                    _ = ShowImportCsvFileDialog(parentWindow, viewModel, targetGroup, previousState: null);
                    break;
            }
        }, _ => CloseChild());

        childWindow.Title = Strings.ImportProfiles;
        childWindow.DataContext = childWindowViewModel;

        viewModel.OnProfileManagerDialogOpen();

        Settings.ConfigurationManager.Current.IsChildWindowOpen = true;

        return parentWindow.ShowChildWindowAsync(childWindow);
    }

    private static Task ShowSearchAdComputersDialog(Window parentWindow, IProfileManagerMinimal viewModel,
        string targetGroup, ImportAdComputersViewModel previousState)
    {
        var childWindow = new ImportAdComputersChildWindow(parentWindow);

        void CloseChild()
        {
            childWindow.IsOpen = false;
            Settings.ConfigurationManager.Current.IsChildWindowOpen = false;

            viewModel.OnProfileManagerDialogClose();
        }

        var childWindowViewModel = new ImportAdComputersViewModel(
            (candidates, searchViewModel) =>
            {
                CloseChild();

                _ = ShowImportProfilesResultDialog(parentWindow, viewModel, targetGroup, candidates,
                    ProfileImportSource.ActiveDirectory, Strings.ImportProfiles_Source_ActiveDirectory,
                    backToSourceCallback: () => _ = ShowSearchAdComputersDialog(parentWindow, viewModel, targetGroup, searchViewModel));
            }, CloseChild, previousState);

        childWindow.Title = Strings.ImportComputersFromActiveDirectory;
        childWindow.DataContext = childWindowViewModel;

        viewModel.OnProfileManagerDialogOpen();

        Settings.ConfigurationManager.Current.IsChildWindowOpen = true;

        return parentWindow.ShowChildWindowAsync(childWindow);
    }

    private static Task ShowImportCsvFileDialog(Window parentWindow, IProfileManagerMinimal viewModel,
        string targetGroup, ImportCsvFileViewModel previousState)
    {
        var childWindow = new ImportCsvFileChildWindow();

        void CloseChild()
        {
            childWindow.IsOpen = false;
            Settings.ConfigurationManager.Current.IsChildWindowOpen = false;

            viewModel.OnProfileManagerDialogClose();
        }

        var childWindowViewModel = new ImportCsvFileViewModel(
            (candidates, csvViewModel) =>
            {
                CloseChild();

                _ = ShowImportProfilesResultDialog(parentWindow, viewModel, targetGroup, candidates,
                    ProfileImportSource.Csv, Strings.ImportProfiles_Source_Csv,
                    backToSourceCallback: () => _ = ShowImportCsvFileDialog(parentWindow, viewModel, targetGroup, csvViewModel));
            }, CloseChild, previousState);

        childWindow.Title = Strings.ImportProfilesFromCsvFile;
        childWindow.DataContext = childWindowViewModel;

        viewModel.OnProfileManagerDialogOpen();

        Settings.ConfigurationManager.Current.IsChildWindowOpen = true;

        return parentWindow.ShowChildWindowAsync(childWindow);
    }

    private static Task ShowImportProfilesResultDialog(Window parentWindow, IProfileManagerMinimal viewModel,
        string targetGroup, IReadOnlyList<ProfileImportCandidate> candidates, ProfileImportSource importSource, string sourceLabel,
        Action backToSourceCallback)
    {
        var childWindow = new ImportProfilesResultChildWindow(parentWindow);

        void CloseChild()
        {
            childWindow.IsOpen = false;
            Settings.ConfigurationManager.Current.IsChildWindowOpen = false;

            viewModel.OnProfileManagerDialogClose();
        }

        async void ShowSummary(int imported, int skippedDuplicates, int skippedNoHost)
        {
            CloseChild();

            Settings.ConfigurationManager.OnDialogOpen();

            await DialogHelper.ShowMessageAsync(parentWindow, Strings.ImportResults,
                string.Format(Strings.ProfileImportSummary, imported, skippedDuplicates, skippedNoHost));

            Settings.ConfigurationManager.OnDialogClose();
        }

        var childWindowViewModel = new ImportProfilesResultViewModel(candidates, importSource, targetGroup,
            backCallback: () =>
            {
                CloseChild();
                backToSourceCallback();
            }, cancelCallback: CloseChild, completedCallback: ShowSummary);

        childWindow.Title = $"{Strings.ImportResults} - {string.Format(Strings.ImportResultsHeader, sourceLabel, candidates.Count)}";
        childWindow.DataContext = childWindowViewModel;

        viewModel.OnProfileManagerDialogOpen();

        Settings.ConfigurationManager.Current.IsChildWindowOpen = true;

        return parentWindow.ShowChildWindowAsync(childWindow);
    }

    #endregion

    #region Dialog to add, edit and delete group

    public static Task ShowAddGroupDialog(Window parentWindow, IProfileManagerMinimal viewModel)
    {
        var childWindow = new GroupChildWindow(parentWindow);

        void CloseChild()
        {
            childWindow.IsOpen = false;
            Settings.ConfigurationManager.Current.IsChildWindowOpen = false;

            viewModel.OnProfileManagerDialogClose();
        }

        GroupViewModel childWindowViewModel = new(instance =>
        {
            CloseChild();

            ProfileManager.AddGroup(ParseGroupInfo(instance));
        }, _ => CloseChild(), ProfileManager.GetGroupNames());

        childWindow.Title = Strings.AddGroup;

        childWindow.DataContext = childWindowViewModel;

        viewModel.OnProfileManagerDialogOpen();

        Settings.ConfigurationManager.Current.IsChildWindowOpen = true;

        return parentWindow.ShowChildWindowAsync(childWindow);
    }

    public static Task ShowEditGroupDialog(Window parentWindow, IProfileManagerMinimal viewModel,
        GroupInfo group)
    {
        var childWindow = new GroupChildWindow(parentWindow);

        void CloseChild()
        {
            childWindow.IsOpen = false;
            Settings.ConfigurationManager.Current.IsChildWindowOpen = false;

            viewModel.OnProfileManagerDialogClose();
        }

        GroupViewModel childWindowViewModel = new(instance =>
        {
            CloseChild();

            ProfileManager.ReplaceGroup(group, ParseGroupInfo(instance));
        }, _ => CloseChild(), ProfileManager.GetGroupNames(), GroupEditMode.Edit, group);

        childWindow.Title = Strings.EditGroup;

        childWindow.DataContext = childWindowViewModel;

        viewModel.OnProfileManagerDialogOpen();

        Settings.ConfigurationManager.Current.IsChildWindowOpen = true;

        return parentWindow.ShowChildWindowAsync(childWindow);
    }

    public static async Task ShowDeleteGroupDialog(Window parentWindow, IProfileManagerMinimal viewModel,
        GroupInfo group)
    {
        viewModel.OnProfileManagerDialogOpen();

        var result = await DialogHelper.ShowConfirmationMessageAsync(parentWindow,
            Strings.DeleteGroup,
            Strings.DeleteGroupMessage,
            ChildWindowIcon.Info,
            Strings.Delete);

        viewModel.OnProfileManagerDialogClose();

        if (!result)
            return;

        ProfileManager.RemoveGroup(group);
    }

    #endregion
}
