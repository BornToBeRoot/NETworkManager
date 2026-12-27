using DnsClient;
using NETworkManager.Models.Network;
using NETworkManager.Models.Terminal;
using NETworkManager.Models.PuTTY;
using NETworkManager.Models.RemoteDesktop;
using NETworkManager.Profiles;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Security;
using System.Windows.Data;
using System.Windows.Input;

// ReSharper disable InconsistentNaming

namespace NETworkManager.ViewModels;

/// <summary>
/// View model for a profile group.
/// </summary>
public class GroupViewModel : ViewModelBase
{
    #region Variables

    /// <summary>
    /// Indicates whether the view model is loading.
    /// </summary>
    private readonly bool _isLoading = true;

    /// <summary>
    /// Gets a value indicating whether the profile file is encrypted.
    /// </summary>
    public bool IsProfileFileEncrypted => ProfileManager.LoadedProfileFile.IsEncrypted;

    /// <summary>
    /// Gets the collection view of group views.
    /// </summary>
    public ICollectionView GroupViews { get; }

    /// <summary>
    /// Gets the group info.
    /// </summary>
    public GroupInfo Group { get; }

    /// <summary>
    /// The list of existing group names.
    /// </summary>
    private IReadOnlyCollection<string> _groups { get; }

    #region General

    /// <summary>
    /// Gets or sets a value indicating whether the name is valid.
    /// </summary>
    public bool NameIsValid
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
    /// Gets or sets the name of the group.
    /// </summary>
    public string Name
    {
        get;
        set
        {
            if (value == field)
                return;

            // Check name for duplicate...
            if (_groups.Contains(value, StringComparer.OrdinalIgnoreCase) &&
                !value.Equals(Group.Name, StringComparison.OrdinalIgnoreCase))
                NameIsValid = false;
            else
                NameIsValid = true;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the description of the group.
    /// </summary>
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

    #endregion

    #region IP Scanner

    /// <summary>
    ///     Override of the SNMP version and credentials of the IP Scanner for the profiles of the group.
    /// </summary>
    public SNMPCredentialsViewModel IPScanner_SNMP { get; }

    /// <summary>
    ///     Windows credentials for the Windows host information of the IP Scanner for the profiles of the group
    ///     (otherwise the user running the application).
    /// </summary>
    public WindowsCredentialsViewModel IPScanner_WindowsCredentials { get; }

    #endregion

    #region Ping Monitor

    /// <summary>
    /// Gets or sets whether the protocol overrides the input of the Ping Monitor for the profiles of the group.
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
    /// Gets or sets whether the TCP options (port) override the ones of the input of the Ping Monitor for the profiles of the group, if the host is checked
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

    // Where the content was searched before HEAD switched it to the headers (restored with GET)
    private HttpContentTarget? _pingMonitorContentTargetBeforeHead;

    /// <summary>
    /// Gets or sets whether the options of the HTTP checks override the ones of the settings.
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

    #region Port Scanner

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

    #region Traceroute

    /// <summary>
    /// Gets or sets whether the mode overrides the one of the Traceroute for the profiles of the group.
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

    /// <summary>
    /// Gets or sets whether the profiles of the group with hostnames use <see cref="DNSLookup_QueryType"/>.
    /// </summary>
    public bool DNSLookup_OverrideQueryType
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
    /// Query types of the group: without PTR (profiles with IP addresses use PTR automatically, hostnames can't be
    /// looked up with PTR).
    /// </summary>
    public List<QueryType> DNSLookup_QueryTypes { get; } =
        [.. Models.Network.DNSLookup.QueryTypes.Where(x => x != QueryType.PTR).OrderBy(x => x.ToString())];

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

    #endregion

    #region Remote Desktop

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

    public IEnumerable<string> RemoteDesktop_ScreenResolutions => RemoteDesktop.ScreenResolutions;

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
        }
    }

    /// <summary>
    /// Gets a value indicating whether the options for PowerShell can be used: no other console is selected (a console that
    /// isn't configured on this computer can be PowerShell).
    /// </summary>
    public bool Terminal_IsPowerShell =>
        !Terminal_OverrideConsole || Terminal_Console is null or { FilePath: null } or { IsPowerShell: true };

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

    public IEnumerable<ExecutionPolicy> Terminal_ExecutionPolicies { get; set; }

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
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #region TigerVNC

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

    #region Wake on LAN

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

    #region SNMP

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

    #endregion

    #region Constructor

    public GroupViewModel(Action<GroupViewModel> saveCommand, Action<GroupViewModel> cancelHandler,
        IReadOnlyCollection<string> groups, GroupInfo group = null)
    {
        // Load the view
        GroupViews = new CollectionViewSource { Source = GroupViewManager.List }.View;
        GroupViews.SortDescriptions.Add(new SortDescription(nameof(GroupViewInfo.Name), ListSortDirection.Ascending));

        SaveCommand = new RelayCommand(_ => saveCommand(this));
        CancelCommand = new RelayCommand(_ => cancelHandler(this));

        var groupInfo = group ?? new GroupInfo();

        Group = groupInfo;
        _groups = groups;

        // General
        Name = groupInfo.Name;
        Description = groupInfo.Description;

        // IP Scanner
        IPScanner_SNMP = new SNMPCredentialsViewModel(groupInfo.IPScanner_OverrideSNMP, groupInfo.IPScanner_SNMPVersion,
            groupInfo.IPScanner_SNMPCommunity, groupInfo.IPScanner_SNMPSecurity, groupInfo.IPScanner_SNMPUsername,
            groupInfo.IPScanner_SNMPAuthenticationProvider, groupInfo.IPScanner_SNMPAuth,
            groupInfo.IPScanner_SNMPPrivacyProvider, groupInfo.IPScanner_SNMPPriv, IsProfileFileEncrypted);
        IPScanner_WindowsCredentials = new WindowsCredentialsViewModel(groupInfo.IPScanner_UseWindowsCredentials,
            groupInfo.IPScanner_WindowsUsername, groupInfo.IPScanner_WindowsDomain,
            groupInfo.IPScanner_WindowsPassword, IsProfileFileEncrypted);

        // Port Scanner
        PortScanner_OverridePorts = groupInfo.PortScanner_OverridePorts;
        PortScanner_Ports = PortProfile.Decode(groupInfo.PortScanner_Ports, groupInfo.PortScanner_PortsInput,
            SettingsManager.Current.PortScanner_PortProfiles, out var portScannerPortProfileNotFound);
        PortScanner_PortsUnresolved = portScannerPortProfileNotFound
            ? new NamedReferenceInput.Unresolved<string>(PortScanner_Ports, groupInfo.PortScanner_Ports,
                groupInfo.PortScanner_PortsInput)
            : null;

        // Ping Monitor
        PingMonitor_OverrideMethod = groupInfo.PingMonitor_OverrideMethod;
        PingMonitor_Method = groupInfo.PingMonitor_Method;
        PingMonitor_OverrideTcpOptions = groupInfo.PingMonitor_OverrideTcpOptions;
        PingMonitor_Port = PingMonitorPortProfile.Decode(groupInfo.PingMonitor_Port, groupInfo.PingMonitor_PortInput,
            SettingsManager.Current.PingMonitor_PortProfiles, out var pingMonitorPortProfileNotFound);
        PingMonitor_PortUnresolved = pingMonitorPortProfileNotFound
            ? new NamedReferenceInput.Unresolved<int>(PingMonitor_Port, groupInfo.PingMonitor_Port,
                groupInfo.PingMonitor_PortInput)
            : null;
        PingMonitor_OverrideHttpOptions = groupInfo.PingMonitor_OverrideHttpOptions;
        // The target before the method: HEAD would otherwise remember the default (Body) to restore it with GET
        PingMonitor_HttpContentTarget = groupInfo.PingMonitor_HttpContentTarget;
        PingMonitor_HttpMethod = groupInfo.PingMonitor_HttpMethod;
        _pingMonitorContentTargetBeforeHead = null;
        PingMonitor_HttpStatusCodes = groupInfo.PingMonitor_HttpStatusCodes;
        PingMonitor_HttpFollowRedirects = groupInfo.PingMonitor_HttpFollowRedirects;
        PingMonitor_HttpIgnoreCertificateErrors = groupInfo.PingMonitor_HttpIgnoreCertificateErrors;
        PingMonitor_HttpContent = groupInfo.PingMonitor_HttpContent;
        PingMonitor_HttpContentMode = groupInfo.PingMonitor_HttpContentMode;

        // Traceroute
        Traceroute_OverrideMode = groupInfo.Traceroute_OverrideMode;
        Traceroute_Mode = groupInfo.Traceroute_Mode;

        // DNS Lookup
        DNSLookup_OverrideDNSServer = groupInfo.DNSLookup_OverrideDNSServer;
        DNSLookup_OverrideQueryType = groupInfo.DNSLookup_OverrideQueryType;
        DNSLookup_QueryType = DNSLookup_QueryTypes.Contains(groupInfo.DNSLookup_QueryType)
            ? groupInfo.DNSLookup_QueryType
            : QueryType.A;
        DNSLookup_DNSServer = DNSServer.Decode(groupInfo.DNSLookup_DNSServer, groupInfo.DNSLookup_DNSServerInput,
            SettingsManager.Current.DNSLookup_DNSServers, out var dnsServerNotFound);
        DNSLookup_DNSServerUnresolved = dnsServerNotFound
            ? new NamedReferenceInput.Unresolved<string>(DNSLookup_DNSServer, groupInfo.DNSLookup_DNSServer,
                groupInfo.DNSLookup_DNSServerInput)
            : null;

        // Remote Desktop
        RemoteDesktop_Credentials = new WindowsCredentialsViewModel(groupInfo.RemoteDesktop_UseCredentials,
            groupInfo.RemoteDesktop_Username, groupInfo.RemoteDesktop_Domain, groupInfo.RemoteDesktop_Password,
            IsProfileFileEncrypted);
        RemoteDesktop_OverrideAdminSession = groupInfo.RemoteDesktop_OverrideAdminSession;
        RemoteDesktop_AdminSession = groupInfo.RemoteDesktop_AdminSession;
        RemoteDesktop_OverrideDisplay = groupInfo.RemoteDesktop_OverrideDisplay;
        RemoteDesktop_AdjustScreenAutomatically = groupInfo.RemoteDesktop_AdjustScreenAutomatically;
        RemoteDesktop_UseCurrentViewSize = groupInfo.RemoteDesktop_UseCurrentViewSize;
        RemoteDesktop_UseFixedScreenSize = groupInfo.RemoteDesktop_UseFixedScreenSize;
        RemoteDesktop_SelectedScreenResolution = RemoteDesktop_ScreenResolutions.FirstOrDefault(x =>
            x == $"{groupInfo.RemoteDesktop_ScreenWidth}x{groupInfo.RemoteDesktop_ScreenHeight}");
        RemoteDesktop_UseCustomScreenSize = groupInfo.RemoteDesktop_UseCustomScreenSize;
        RemoteDesktop_CustomScreenWidth = groupInfo.RemoteDesktop_CustomScreenWidth.ToString();
        RemoteDesktop_CustomScreenHeight = groupInfo.RemoteDesktop_CustomScreenHeight.ToString();
        RemoteDesktop_OverrideColorDepth = groupInfo.RemoteDesktop_OverrideColorDepth;
        RemoteDesktop_SelectedColorDepth =
            RemoteDesktop_ColorDepths.FirstOrDefault(x => x == groupInfo.RemoteDesktop_ColorDepth);
        RemoteDesktop_OverridePort = groupInfo.RemoteDesktop_OverridePort;
        RemoteDesktop_Port = groupInfo.RemoteDesktop_Port;
        RemoteDesktop_OverrideViewOnly = groupInfo.RemoteDesktop_OverrideViewOnly;
        RemoteDesktop_ViewOnly = groupInfo.RemoteDesktop_ViewOnly;
        RemoteDesktop_OverrideCredSspSupport = groupInfo.RemoteDesktop_OverrideCredSspSupport;
        RemoteDesktop_EnableCredSspSupport = groupInfo.RemoteDesktop_EnableCredSspSupport;
        RemoteDesktop_OverrideAuthenticationLevel = groupInfo.RemoteDesktop_OverrideAuthenticationLevel;
        RemoteDesktop_AuthenticationLevel = groupInfo.RemoteDesktop_AuthenticationLevel;
        RemoteDesktop_OverrideGatewayServer = groupInfo.RemoteDesktop_OverrideGatewayServer;
        RemoteDesktop_EnableGatewayServer = groupInfo.RemoteDesktop_EnableGatewayServer;
        RemoteDesktop_GatewayServerHostname = groupInfo.RemoteDesktop_GatewayServerHostname;
        RemoteDesktop_GatewayServerBypassLocalAddresses = groupInfo.RemoteDesktop_GatewayServerBypassLocalAddresses;
        RemoteDesktop_GatewayServerLogonMethod = groupInfo.RemoteDesktop_GatewayServerLogonMethod;
        RemoteDesktop_GatewayServerShareCredentialsWithRemoteComputer =
            groupInfo.RemoteDesktop_GatewayServerShareCredentialsWithRemoteComputer;
        RemoteDesktop_UseGatewayServerCredentials = groupInfo.RemoteDesktop_UseGatewayServerCredentials;
        RemoteDesktop_GatewayServerUsername = groupInfo.RemoteDesktop_GatewayServerUsername;
        RemoteDesktop_GatewayServerDomain = groupInfo.RemoteDesktop_GatewayServerDomain;
        RemoteDesktop_GatewayServerPassword = groupInfo.RemoteDesktop_GatewayServerPassword;
        RemoteDesktop_OverrideAudioRedirectionMode = groupInfo.RemoteDesktop_OverrideAudioRedirectionMode;
        RemoteDesktop_AudioRedirectionMode =
            RemoteDesktop_AudioRedirectionModes.FirstOrDefault(x => x == groupInfo.RemoteDesktop_AudioRedirectionMode);
        RemoteDesktop_OverrideAudioCaptureRedirectionMode = groupInfo.RemoteDesktop_OverrideAudioCaptureRedirectionMode;
        RemoteDesktop_AudioCaptureRedirectionMode =
            RemoteDesktop_AudioCaptureRedirectionModes.FirstOrDefault(x =>
                x == groupInfo.RemoteDesktop_AudioCaptureRedirectionMode);
        RemoteDesktop_OverrideApplyWindowsKeyCombinations = groupInfo.RemoteDesktop_OverrideApplyWindowsKeyCombinations;
        RemoteDesktop_KeyboardHookMode =
            RemoteDesktop_KeyboardHookModes.FirstOrDefault(x => x == groupInfo.RemoteDesktop_KeyboardHookMode);
        RemoteDesktop_OverrideRedirectClipboard = groupInfo.RemoteDesktop_OverrideRedirectClipboard;
        RemoteDesktop_RedirectClipboard = groupInfo.RemoteDesktop_RedirectClipboard;
        RemoteDesktop_OverrideRedirectDevices = groupInfo.RemoteDesktop_OverrideRedirectDevices;
        RemoteDesktop_RedirectDevices = groupInfo.RemoteDesktop_RedirectDevices;
        RemoteDesktop_OverrideRedirectDrives = groupInfo.RemoteDesktop_OverrideRedirectDrives;
        RemoteDesktop_RedirectDrives = groupInfo.RemoteDesktop_RedirectDrives;
        RemoteDesktop_OverrideRedirectPorts = groupInfo.RemoteDesktop_OverrideRedirectPorts;
        RemoteDesktop_RedirectPorts = groupInfo.RemoteDesktop_RedirectPorts;
        RemoteDesktop_OverrideRedirectSmartcards = groupInfo.RemoteDesktop_OverrideRedirectSmartcards;
        RemoteDesktop_RedirectSmartCards = groupInfo.RemoteDesktop_RedirectSmartCards;
        RemoteDesktop_OverrideRedirectPrinters = groupInfo.RemoteDesktop_OverrideRedirectPrinters;
        RemoteDesktop_RedirectPrinters = groupInfo.RemoteDesktop_RedirectPrinters;
        RemoteDesktop_OverridePersistentBitmapCaching = groupInfo.RemoteDesktop_OverridePersistentBitmapCaching;
        RemoteDesktop_PersistentBitmapCaching = groupInfo.RemoteDesktop_PersistentBitmapCaching;
        RemoteDesktop_OverrideReconnectIfTheConnectionIsDropped =
            groupInfo.RemoteDesktop_OverrideReconnectIfTheConnectionIsDropped;
        RemoteDesktop_ReconnectIfTheConnectionIsDropped = groupInfo.RemoteDesktop_ReconnectIfTheConnectionIsDropped;
        RemoteDesktop_OverrideNetworkConnectionType = groupInfo.RemoteDesktop_OverrideNetworkConnectionType;
        RemoteDesktop_NetworkConnectionType =
            RemoteDesktop_NetworkConnectionTypes.FirstOrDefault(x =>
                x == groupInfo.RemoteDesktop_NetworkConnectionType);
        RemoteDesktop_DesktopBackground = groupInfo.RemoteDesktop_DesktopBackground;
        RemoteDesktop_FontSmoothing = groupInfo.RemoteDesktop_FontSmoothing;
        RemoteDesktop_DesktopComposition = groupInfo.RemoteDesktop_DesktopComposition;
        RemoteDesktop_ShowWindowContentsWhileDragging = groupInfo.RemoteDesktop_ShowWindowContentsWhileDragging;
        RemoteDesktop_MenuAndWindowAnimation = groupInfo.RemoteDesktop_MenuAndWindowAnimation;
        RemoteDesktop_VisualStyles = groupInfo.RemoteDesktop_VisualStyles;

        // Terminal
        Terminal_OverrideConsole = groupInfo.Terminal_OverrideConsole;
        (Terminal_Consoles, Terminal_Console) = ConsoleManager.GetSelection(
            SettingsManager.Current.Terminal_Consoles, groupInfo.Terminal_ConsoleId, groupInfo.Terminal_ConsoleName);
        Terminal_OverrideCommand = groupInfo.Terminal_OverrideCommand;
        Terminal_Command = groupInfo.Terminal_Command;
        Terminal_OverrideAdditionalCommandLine = groupInfo.Terminal_OverrideAdditionalCommandLine;
        Terminal_AdditionalCommandLine = groupInfo.Terminal_AdditionalCommandLine;
        Terminal_OverrideExecutionPolicy = groupInfo.Terminal_OverrideExecutionPolicy;
        Terminal_ExecutionPolicies = Enum.GetValues(typeof(ExecutionPolicy)).Cast<ExecutionPolicy>().ToList();
        Terminal_ExecutionPolicy =
            Terminal_ExecutionPolicies.FirstOrDefault(x => x == groupInfo.Terminal_ExecutionPolicy);

        // PuTTY
        PuTTY_OverrideUsername = groupInfo.PuTTY_OverrideUsername;
        PuTTY_Username = groupInfo.PuTTY_Username;
        PuTTY_OverridePrivateKeyFile = groupInfo.PuTTY_OverridePrivateKeyFile;
        PuTTY_PrivateKeyFile = groupInfo.PuTTY_PrivateKeyFile;
        PuTTY_OverrideProfile = groupInfo.PuTTY_OverrideProfile;
        PuTTY_Profile = groupInfo.PuTTY_Profile;
        PuTTY_OverrideEnableLog = groupInfo.PuTTY_OverrideEnableLog;
        PuTTY_EnableLog = groupInfo.PuTTY_EnableLog;
        PuTTY_OverrideLogMode = groupInfo.PuTTY_OverrideLogMode;
        PuTTY_LogMode = PuTTY_LogModes.FirstOrDefault(x => x == groupInfo.PuTTY_LogMode);
        PuTTY_OverrideLogPath = groupInfo.PuTTY_OverrideLogPath;
        PuTTY_LogPath = groupInfo.PuTTY_LogPath;
        PuTTY_OverrideLogFileName = groupInfo.PuTTY_OverrideLogFileName;
        PuTTY_LogFileName = groupInfo.PuTTY_LogFileName;
        PuTTY_OverrideAdditionalCommandLine = groupInfo.PuTTY_OverrideAdditionalCommandLine;
        PuTTY_AdditionalCommandLine = groupInfo.PuTTY_AdditionalCommandLine;

        // TigerVNC
        TigerVNC_OverridePort = groupInfo.TigerVNC_OverridePort;
        TigerVNC_Port = groupInfo.TigerVNC_Port;

        // SNMP
        SNMP_OverrideOIDAndMode = groupInfo.SNMP_OverrideOIDAndMode;
        SNMP_OID = groupInfo.SNMP_OID;
        SNMP_Modes = [SNMPMode.Get, SNMPMode.Walk, SNMPMode.Set];
        SNMP_Mode = SNMP_Modes.FirstOrDefault(x => x == groupInfo.SNMP_Mode);
        SNMP_Credentials = new SNMPCredentialsViewModel(groupInfo.SNMP_OverrideVersionAndAuth, groupInfo.SNMP_Version,
            groupInfo.SNMP_Community, groupInfo.SNMP_Security, groupInfo.SNMP_Username, groupInfo.SNMP_AuthenticationProvider,
            groupInfo.SNMP_Auth, groupInfo.SNMP_PrivacyProvider, groupInfo.SNMP_Priv, IsProfileFileEncrypted);

        // Wake on LAN
        WakeOnLAN_OverrideBroadcast = groupInfo.WakeOnLAN_OverrideBroadcast;
        WakeOnLAN_Broadcast = groupInfo.WakeOnLAN_Broadcast;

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

    #region ICommand & Actions

    public ICommand SaveCommand { get; }

    public ICommand CancelCommand { get; }

    #endregion
}