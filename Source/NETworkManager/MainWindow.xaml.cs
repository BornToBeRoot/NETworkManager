using log4net;
using MahApps.Metro.Controls;
using NETworkManager.Appearance;
using NETworkManager.Controls;
using NETworkManager.Dialogs;
using NETworkManager.Documentation;
using NETworkManager.Localization;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Network;
using NETworkManager.Navigation;
using NETworkManager.Profiles;
using NETworkManager.Settings;
using NETworkManager.Update;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.ViewModels;
using NETworkManager.Views;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Threading;
using Application = System.Windows.Application;
using ContextMenu = System.Windows.Controls.ContextMenu;
using MouseEventArgs = System.Windows.Forms.MouseEventArgs;

namespace NETworkManager;

public sealed partial class MainWindow : INotifyPropertyChanged
{
    #region Events

    /// <summary>
    ///     Indicates that a hotkey was changed in the settings (registered again when the settings are closed).
    /// </summary>
    private bool _hotKeysChanged;

    /// <summary>
    ///     Indicates that the interval of the background job was changed in the settings (applies after a restart).
    /// </summary>
    private bool _backgroundJobIntervalChanged;

    private void SettingsManager_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            // Register the hotkeys again when the settings are closed
            case nameof(SettingsInfo.HotKey_ShowWindowEnabled):
            case nameof(SettingsInfo.HotKey_ShowWindowKey):
            case nameof(SettingsInfo.HotKey_ShowWindowModifier):
            case nameof(SettingsInfo.HotKey_RunCommandEnabled):
            case nameof(SettingsInfo.HotKey_RunCommandKey):
            case nameof(SettingsInfo.HotKey_RunCommandModifier):
                _hotKeysChanged = true;

                break;

            // Show restart required note for some settings
            case nameof(SettingsInfo.Localization_CultureCode):
                CheckRestartRequired();

                break;

            case nameof(SettingsInfo.General_BackgroundJobInterval):
                _backgroundJobIntervalChanged = true;
                CheckRestartRequired();

                break;

            // Change the transparency of the main window, the windows of dragged-out tabs, the status window and the
            // notifications
            case nameof(SettingsInfo.Appearance_UseTransparency):
            case nameof(SettingsInfo.Appearance_Transparency):
                foreach (var window in Application.Current.Windows.OfType<Window>()
                             .Where(x => x is MainWindow or DragablzTabHostWindow or StatusWindow or NotificationWindow))
                    WindowTransparencyHelper.Apply(window, AppearanceManager.WindowTransparency);

                break;

            // Update TrayIcon if changed in the settings    
            case nameof(SettingsInfo.TrayIcon_AlwaysShowIcon):
                if (SettingsManager.Current.TrayIcon_AlwaysShowIcon && _notifyIcon == null)
                    InitNotifyIcon();

                if (_notifyIcon != null)
                    _notifyIcon.Visible = SettingsManager.Current.TrayIcon_AlwaysShowIcon;

                break;

            // Update DNS server if changed in the settings
            // Delayed via a timer, so rapid/successive changes (e.g. typing in the custom DNS
            // suffix textbox) don't reconfigure the DNS client on every single change.
            case nameof(SettingsInfo.Network_UseCustomDNSServer):
            case nameof(SettingsInfo.Network_CustomDNSServers):
            case nameof(SettingsInfo.Network_AddDNSSuffix):
            case nameof(SettingsInfo.Network_UseCustomDNSSuffix):
            case nameof(SettingsInfo.Network_CustomDNSSuffix):
                // Stop + Start (instead of just Start) to reset the due time on every change --
                // DispatcherTimer.Start() is a no-op while it's already running.
                _configureDNSServerDispatcherTimer.Stop();
                _configureDNSServerDispatcherTimer.Start();

                break;
        }
    }

    /// <summary>
    ///     Shows the restart required note if a changed setting only applies after a restart (not if the current language
    ///     is selected again).
    /// </summary>
    private void CheckRestartRequired()
    {
        IsRestartRequired = _backgroundJobIntervalChanged ||
                            SettingsManager.Current.Localization_CultureCode !=
                            LocalizationManager.GetInstance().Current.Code;
    }

    /// <summary>
    ///     Apply pending DNS server settings changes once they stopped changing for a short delay.
    /// </summary>
    private void ConfigureDNSServerDispatcherTimer_Tick(object sender, EventArgs e)
    {
        _configureDNSServerDispatcherTimer.Stop();

        ConfigureDNSServer();
    }

    #endregion

    #region Bugfixes

    private void ScrollViewer_ManipulationBoundaryFeedback(object sender, ManipulationBoundaryFeedbackEventArgs e)
    {
        e.Handled = true;
    }

    #endregion

    #region PropertyChangedEventHandler

    public event PropertyChangedEventHandler PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    #endregion

    #region Variables

    private static readonly ILog Log = LogManager.GetLogger(typeof(MainWindow));

    private NotifyIcon _notifyIcon;
    private StatusWindow _statusWindow;

    /// <summary>
    ///     Timer to delay <see cref="ConfigureDNSServer" /> while the related settings are still changing
    ///     (e.g. while typing in the custom DNS suffix textbox), so it's only applied once.
    /// </summary>
    private readonly DispatcherTimer _configureDNSServerDispatcherTimer = new();

    /// <summary>
    ///     Timer to handle a network change once the network has settled: Windows raises several events per change (e.g.
    ///     link up, then the DHCP address), every event restarts the timer.
    /// </summary>
    private readonly DispatcherTimer _networkChangeDispatcherTimer = new();

    /// <summary>
    ///     First network change event since the last handled change. The timer is not restarted anymore after 3 times
    ///     <see cref="GlobalStaticConfiguration.NetworkChangeDetectionDelay" />, so a network that keeps changing (e.g.
    ///     flapping Wi-Fi, VPN reconnects) is still handled.
    /// </summary>
    private DateTime _firstNetworkChange;

    private readonly bool _isLoading;
    private bool _isProfileFilesLoading;
    private bool _isProfileFileUpdating;
    private bool _isApplicationViewLoading;

    private bool _isInTray;
    private bool _isClosing;
    private bool _isConfirmingClose;

    // Kept in a field: RequerySuggested only has a weak reference
    private readonly EventHandler _requerySuggested;

    /// <summary>
    ///     Gets whether a dialog is open in any window, also in a dragged-out tab window: the title bar is disabled, e.g.
    ///     another profile file can't be selected while a profile is added. Evaluated together with the commands.
    /// </summary>
    public bool IsDialogOpen => DialogHelper.IsAnyDialogOpen();

    public bool ApplicationViewIsExpanded
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.ExpandApplicationView = value;

            if (!value)
                ClearSearchOnApplicationListMinimize();

            field = value;
            OnPropertyChanged();
        }
    }

    public bool TextBoxApplicationSearchIsFocused
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!value)
                ClearSearchOnApplicationListMinimize();

            field = value;
            OnPropertyChanged();
        }
    }

    public bool ApplicationViewIsOpen
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!value)
                ClearSearchOnApplicationListMinimize();

            field = value;
            OnPropertyChanged();
        }
    }

    public bool ApplicationViewIsMouseOver
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!value)
                ClearSearchOnApplicationListMinimize();

            field = value;
            OnPropertyChanged();
        }
    }

    public ICollectionView Applications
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

    public ApplicationInfo SelectedApplication
    {
        get;
        set
        {
            // Do not change the application view if the application view is loading
            if (_isApplicationViewLoading)
                return;

            // Should only be null if we try to re-set the selected application via search
            if (value == null && !_applicationViewIsEmpty)
                return;

            // Don't update the application view if the application is the same
            if (Equals(value, field))
                return;

            if (value != null && !_applicationViewIsEmpty)
            {
                // Hide the old application view
                if (field != null)
                    OnApplicationViewHide(field.Name);

                // Show the new application view
                OnApplicationViewVisible(value.Name);

                // Store the last selected application name
                ConfigurationManager.Current.CurrentApplication = value.Name;

                // After the view is shown, a dialog (run command) can still be open above it. Not for a dialog that is
                // opened afterwards (e.g. to connect), it has its own screenshot.
                if (ConfigurationManager.IsDialogOpen)
                    Dispatcher.BeginInvoke(ConfigurationManager.OnApplicationChanged, DispatcherPriority.ContextIdle);
            }

            field = value;
            OnPropertyChanged();
        }
    }

    private ApplicationInfo _previousSelectedApplication;

    private bool _applicationViewIsEmpty;

    public string ApplicationSearch
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;

            // Store the current selected application name
            if (SelectedApplication != null)
                _previousSelectedApplication = SelectedApplication;

            // Refresh (apply filter)
            Applications.Refresh();

            if (Applications.IsEmpty)
            {
                _applicationViewIsEmpty = true;
            }
            else if (_applicationViewIsEmpty) // Not empty anymore
            {
                SelectedApplication = null;

                // Try to select the last selected application, otherwise select the first one
                SelectedApplication = Applications.Cast<ApplicationInfo>()
                                          .FirstOrDefault(x => x.Name == _previousSelectedApplication.Name) ??
                                      Applications.Cast<ApplicationInfo>().FirstOrDefault();

                _applicationViewIsEmpty = false;
            }

            OnPropertyChanged();
        }
    } = string.Empty;

    private SettingsView _settingsView;

    public bool SettingsViewIsOpen
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool IsRestartRequired
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool IsUpdateAvailable
    {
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
    ///     Version of the available update (or pre-release) and what a click does.
    /// </summary>
    public string UpdateAvailableToolTip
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

    public string UpdateReleaseUrl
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

    public ICollectionView ProfileFiles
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

    public ProfileFileInfo SelectedProfileFile
    {
        get;
        set
        {
            if (_isProfileFilesLoading)
                return;

            if (value != null && value.Equals(field))
                return;

            field = value;

            if (value != null)
            {
                if (!_isProfileFileUpdating)
                    LoadProfile(value);

                ConfigurationManager.Current.ProfileManagerShowUnlock = value.IsEncrypted && !value.IsPasswordValid;
                SettingsManager.Current.Profiles_LastSelected = value.Name;
            }

            OnPropertyChanged();
        }
    }

    public bool IsProfileFileDropDownOpened
    {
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

    #region Constructor, window load and close events

    public MainWindow()
    {
        _isLoading = true;

        InitializeComponent();
        DataContext = this;

        _requerySuggested = (_, _) => OnPropertyChanged(nameof(IsDialogOpen));
        CommandManager.RequerySuggested += _requerySuggested;

        // Position, size and state of the window from the settings file. Without one (e.g. first start or the saved
        // position is not on the screens any more), the window opens centered with the default size.
        var windowPlacementSettings = new MainWindowPlacementSettings(this);
        windowPlacementSettings.Reload();

        if (windowPlacementSettings.Placement == null)
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

        WindowPlacementSettings = windowPlacementSettings;

        if (CommandLineManager.Current.Screenshot)
            ConfigureScreenshotMode();

        // Language metadata
        LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(
                XmlLanguage.GetLanguage(LocalizationManager.GetInstance().Culture.IetfLanguageTag)));

        // Load and change appearance
        AppearanceManager.Load();

        // Delay applying DNS server settings change
        _configureDNSServerDispatcherTimer.Interval = GlobalStaticConfiguration.NetworkConfigApplyDispatcherTimerTimeSpan;
        _configureDNSServerDispatcherTimer.Tick += ConfigureDNSServerDispatcherTimer_Tick;

        // Load and configure DNS server
        ConfigureDNSServer();

        // Set window title
        Title = $"NETworkManager {AssemblyManager.Current.Version}";

        // Register navigation requests (e.g. from the run command or other applications)
        SettingsManager.Current.PropertyChanged += SettingsManager_PropertyChanged;

        NavigationManager.ApplicationRequested += NavigationManager_ApplicationRequested;
        NavigationManager.SettingsRequested += NavigationManager_SettingsRequested;

        // Log off, shutdown or a setup closes the application: don't ask or minimize the window instead
        Application.Current.SessionEnding += (_, _) => _isClosing = true;

        _isLoading = false;
    }

    /// <summary>
    ///     Screenshot mode (<c>--screenshot</c>): fixed window size (device-independent pixels, e.g. 1280 x 800 is
    ///     1920 x 1200 pixels with 150 % display scaling), centered on the screen, not resizable and not maximizable.
    ///     The saved window position is neither loaded nor overwritten. The window always shows the glow of an active
    ///     window, so a screenshot tool that takes the focus doesn't change the look.
    /// </summary>
    private void ConfigureScreenshotMode()
    {
        // 16:10, readable when scaled to the width of the documentation
        const int screenshotWidth = 1280;
        const int screenshotHeight = 800;

        SaveWindowPosition = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowState = WindowState.Normal;

        Width = MinWidth = MaxWidth = screenshotWidth;
        Height = MinHeight = MaxHeight = screenshotHeight;

        SetResourceReference(BackgroundProperty, AppearanceManager.SurfaceWindowBrushKey);
        SetResourceReference(NonActiveWindowTitleBrushProperty, AppearanceManager.SurfaceWindowBrushKey);

        Log.Info($"Screenshot mode: {Width} x {Height}");
    }

    private void MetroMainWindow_ContentRendered(object sender, EventArgs e)
    {
        WelcomeThenLoadAsync();
    }

    private async void WelcomeThenLoadAsync()
    {
        // Show a note if settings have been restored from a backup or reset
        if (ConfigurationManager.Current.SettingsRestoredFromBackup is { } backupTimestamp)
        {
            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.SettingsRestored,
                string.Format(Strings.SettingsRestoredFromBackupMessage, backupTimestamp), ChildWindowIcon.Warn);
        }
        else if (ConfigurationManager.Current.ShowSettingsResetNoteOnStartup)
        {
            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.SettingsHaveBeenReset,
                   Strings.SettingsFileFoundWasCorruptOrNotCompatibleMessage, ChildWindowIcon.Error);
        }

        // Show a note if the local settings (with a custom location of the settings) couldn't be read
        if (ConfigurationManager.Current.ShowLocalSettingsNoteOnStartup)
        {
            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.LocalSettingsCouldNotBeRead,
                Strings.LocalSettingsCouldNotBeReadMessage, ChildWindowIcon.Warn);
        }

        // Show a note if the location of the settings (e.g. a network drive) wasn't available and the next one is used
        if (ConfigurationManager.Current.UnavailableSettingsFolderLocation is { } unavailableLocation)
        {
            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.SettingsLocationNotAvailable,
                string.Format(Strings.SettingsLocationNotAvailableMessage, unavailableLocation,
                    SettingsManager.GetSettingsFolderLocation()), ChildWindowIcon.Warn);
        }

        // Show welcome dialog
        if (SettingsManager.Current.WelcomeDialog_Show)
        {
            var childWindow = new WelcomeChildWindow(this);

            var viewModel = new WelcomeViewModel(instance =>
            {
                childWindow.IsOpen = false;

                // Set settings based on user choice
                SettingsManager.Current.Update_CheckForUpdatesAtStartup = instance.CheckForUpdatesAtStartup;
                SettingsManager.Current.Dashboard_PingPublicIPAddress = instance.PingPublicIPAddress;
                SettingsManager.Current.Dashboard_CheckPublicIPAddress = instance.CheckPublicIPAddress;
                SettingsManager.Current.Dashboard_CheckLatency = instance.CheckLatency;
                SettingsManager.Current.Dashboard_CheckIPApiIPGeolocation =
                    instance.CheckIPApiIPGeolocation;
                SettingsManager.Current.Dashboard_CheckIPApiDNSResolver = instance.CheckIPApiDNSResolver;
                SettingsManager.Current.Traceroute_CheckIPApiIPGeolocation = instance.CheckIPApiIPGeolocation;
                SettingsManager.Current.Appearance_TerminalModifyGlobalProfile =
                    instance.TerminalModifyGlobalProfile;

                SettingsManager.Current.WelcomeDialog_Show = false;

                // New settings: no "what's new" dialog after the welcome dialog (e.g. the first start was closed before
                // the welcome dialog was confirmed and the application was updated afterwards)
                SettingsManager.Current.UpgradeDialog_Show = false;

                // Save it to create a settings file
                SettingsManager.Save();

                Load();
            });

            childWindow.DataContext = viewModel;

            await this.ShowChildWindowAsync(childWindow);
        }
        else if (SettingsManager.Current.UpgradeDialog_Show)
        {
            var childWindow = new UpgradeChildWindow(this);

            var viewModel = new UpgradeViewModel(instance =>
            {
                childWindow.IsOpen = false;

                SettingsManager.Current.UpgradeDialog_Show = false;

                SettingsManager.Save();

                Load();
            });

            childWindow.DataContext = viewModel;

            await this.ShowChildWindowAsync(childWindow);
        }
        else
        {
            Load();
        }
    }

    private void Load()
    {
        // Load application list, filter, sort, etc.
        LoadApplicationList();

        // Load the profiles
        LoadProfiles();

        // Init notify icon
        if (SettingsManager.Current.TrayIcon_AlwaysShowIcon)
            InitNotifyIcon();

        // Hide to tray after the window shows up... not nice, but otherwise the hotkeys do not work
        if (CommandLineManager.Current.Autostart && SettingsManager.Current.Autostart_StartMinimizedInTray)
            HideWindowToTray();

        // Init status window
        _statusWindow = new StatusWindow(this);

        // Detect network changes...
        _networkChangeDispatcherTimer.Interval =
            TimeSpan.FromMilliseconds(GlobalStaticConfiguration.NetworkChangeDetectionDelay);
        _networkChangeDispatcherTimer.Tick += NetworkChangeDispatcherTimer_Tick;

        NetworkChange.NetworkAvailabilityChanged += (_, _) => OnNetworkHasChanged();
        NetworkChange.NetworkAddressChanged += (_, _) => OnNetworkHasChanged();

        // Search for updates... 
        if (PolicyManager.Current?.Update_CheckForUpdatesAtStartup
            ?? SettingsManager.Current.Update_CheckForUpdatesAtStartup)
            CheckForUpdates();
        else
            Log.Info("Skipping update check at startup because it is disabled in the settings or via policy");
    }

    private async void MetroWindowMain_Closing(object sender, CancelEventArgs e)
    {
        if (!_isClosing)
        {
            // Hide the application to tray
            if (SettingsManager.Current.Window_MinimizeInsteadOfTerminating && WindowState != WindowState.Minimized)
            {
                e.Cancel = true;

                WindowState = WindowState.Minimized;

                return;
            }

            // Confirm close
            if (SettingsManager.Current.Window_ConfirmClose)
            {
                e.Cancel = true;

                // If the window is minimized, bring it to front
                if (WindowState == WindowState.Minimized)
                    BringWindowToFront();

                // Already asked (e.g. X or Alt+F4 again), also possible while another dialog is open
                if (_isConfirmingClose)
                    return;

                _isConfirmingClose = true;

                var useScreenshot = !ConfigurationManager.IsDialogOpen;

                var messageTask = DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow, Strings.ConfirmClose,
                    Strings.ConfirmCloseMessage, ChildWindowIcon.Question, Strings.Close, Strings.Cancel);

                // After the message is opened: it closes the run command, which calls OnDialogClose(). Other dialogs
                // stay open below the message.
                var isOtherDialogOpen = ConfigurationManager.IsDialogOpen;

                ConfigurationManager.OnDialogOpen(useScreenshot);

                var result = await messageTask;

                _isConfirmingClose = false;

                if (!isOtherDialogOpen)
                    ConfigurationManager.OnDialogClose();

                if (!result)
                    return;

                _isClosing = true;
                Close();

                return;
            }
        }

        // Stop a running capture (its session would continue in Windows)
        _lldpCdpCaptureView?.OnClose();

        // Unregister HotKeys
        if (_registeredHotKeys.Count > 0)
            UnregisterHotKeys();

        // Dispose the notify icon to prevent errors
        _notifyIcon?.Dispose();
    }

    #endregion

    #region Application

    private void LoadApplicationList()
    {
        _isApplicationViewLoading = true;

        Applications = new CollectionViewSource
        {
            Source = SettingsManager.Current.General_ApplicationList
        }.View;

        Applications.Filter = o =>
        {
            if (o is not ApplicationInfo info)
                return false;

            if (string.IsNullOrEmpty(ApplicationSearch))
                return info.IsVisible;

            var regex = new Regex(@" |-");

            var search = regex.Replace(ApplicationSearch, "");

            // Search by TranslatedName and Name
            return info.IsVisible && (
                regex.Replace(ResourceTranslator.Translate(ResourceIdentifier.ApplicationName, info.Name), "")
                    .IndexOf(search, StringComparison.OrdinalIgnoreCase) > -1 || regex
                    .Replace(info.Name.ToString(), "").Contains(search, StringComparison.OrdinalIgnoreCase)
            );
        };

        SettingsManager.Current.General_ApplicationList.CollectionChanged += (_, _) => Applications.Refresh();

        _isApplicationViewLoading = false;

        // Select the application
        // Set application via command line, or select the default one, fallback to the first visible one
        var applicationList = Applications.Cast<ApplicationInfo>().ToArray();

        // (a hidden application from the command line isn't in the list)
        SelectedApplication = applicationList.FirstOrDefault(x => x.Name == CommandLineManager.Current.Application) ??
                              applicationList.FirstOrDefault(x => x.IsDefault) ??
                              applicationList.FirstOrDefault(x => x.IsVisible);

        // Expand application view
        ApplicationViewIsExpanded = SettingsManager.Current.ExpandApplicationView;
    }

    private DashboardView _dashboardView;
    private NetworkInterfaceView _networkInterfaceView;
    private WiFiView _wiFiView;
    private IPScannerHostView _ipScannerHostView;
    private PortScannerHostView _portScannerHostView;
    private PingMonitorHostView _pingMonitorHostView;
    private TracerouteHostView _tracerouteHostView;
    private DNSLookupHostView _dnsLookupHostView;
    private RemoteDesktopHostView _remoteDesktopHostView;
    private TerminalHostView _terminalHostView;
    private PuTTYHostView _puttyHostView;
    private TigerVNCHostView _tigerVNCHostView;
    private WebConsoleHostView _webConsoleHostView;
    private SNMPHostView _snmpHostView;
    private SNTPLookupHostView _sntpLookupHostView;
    private HostsFileEditorView _hostsFileEditorView;
    private FirewallView _firewallView;
    private LLDPCDPCaptureView _lldpCdpCaptureView;
    private MDNSDiscoveryView _mdnsDiscoveryView;
    private WakeOnLANView _wakeOnLanView;
    private SubnetCalculatorHostView _subnetCalculatorHostView;
    private BitCalculatorView _bitCalculatorView;
    private LookupHostView _lookupHostView;
    private RDAPHostView _rdapHostView;
    private WhoisHostView _whoisHostView;
    private IPGeolocationHostView _ipGeolocationHostView;
    private ConnectionsView _connectionsView;
    private ListenersView _listenersView;
    private NeighborTableView _neighborTableView;

    /// <summary>
    ///     Method when the application view becomes visible (again). Either when switching the applications
    ///     or after opening and closing the settings.
    /// </summary>
    /// <param name="name">Name of the application</param>
    private void OnApplicationViewVisible(ApplicationName name)
    {
        switch (name)
        {
            case ApplicationName.Dashboard:
                if (_dashboardView == null)
                    _dashboardView = new DashboardView();
                else
                    _dashboardView.OnViewVisible();

                ContentControlApplication.Content = _dashboardView;
                break;
            case ApplicationName.NetworkInterface:
                if (_networkInterfaceView == null)
                    _networkInterfaceView = new NetworkInterfaceView();
                else
                    _networkInterfaceView.OnViewVisible();

                ContentControlApplication.Content = _networkInterfaceView;
                break;
            case ApplicationName.WiFi:
                if (_wiFiView == null)
                    _wiFiView = new WiFiView();
                else
                    _wiFiView.OnViewVisible();

                ContentControlApplication.Content = _wiFiView;
                break;
            case ApplicationName.IPScanner:
                if (_ipScannerHostView == null)
                    _ipScannerHostView = new IPScannerHostView();
                else
                    _ipScannerHostView.OnViewVisible();

                ContentControlApplication.Content = _ipScannerHostView;
                break;
            case ApplicationName.PortScanner:
                if (_portScannerHostView == null)
                    _portScannerHostView = new PortScannerHostView();
                else
                    _portScannerHostView.OnViewVisible();

                ContentControlApplication.Content = _portScannerHostView;
                break;
            case ApplicationName.PingMonitor:
                if (_pingMonitorHostView == null)
                    _pingMonitorHostView = new PingMonitorHostView();
                else
                    _pingMonitorHostView.OnViewVisible();

                ContentControlApplication.Content = _pingMonitorHostView;
                break;
            case ApplicationName.Traceroute:
                if (_tracerouteHostView == null)
                    _tracerouteHostView = new TracerouteHostView();
                else
                    _tracerouteHostView.OnViewVisible();

                ContentControlApplication.Content = _tracerouteHostView;
                break;
            case ApplicationName.DNSLookup:
                if (_dnsLookupHostView == null)
                    _dnsLookupHostView = new DNSLookupHostView();
                else
                    _dnsLookupHostView.OnViewVisible();

                ContentControlApplication.Content = _dnsLookupHostView;
                break;
            case ApplicationName.RemoteDesktop:
                if (_remoteDesktopHostView == null)
                    _remoteDesktopHostView = new RemoteDesktopHostView();
                else
                    _remoteDesktopHostView.OnViewVisible();

                ContentControlApplication.Content = _remoteDesktopHostView;
                break;
            case ApplicationName.Terminal:
                if (_terminalHostView == null)
                    _terminalHostView = new TerminalHostView();
                else
                    _terminalHostView.OnViewVisible();

                ContentControlApplication.Content = _terminalHostView;

                // After the view is shown, otherwise a session of the previous tool is focused
                FocusEmbeddedWindow();
                break;
            case ApplicationName.PuTTY:
                if (_puttyHostView == null)
                    _puttyHostView = new PuTTYHostView();
                else
                    _puttyHostView.OnViewVisible();

                ContentControlApplication.Content = _puttyHostView;

                // After the view is shown, otherwise a session of the previous tool is focused
                FocusEmbeddedWindow();
                break;
            case ApplicationName.TigerVNC:
                if (_tigerVNCHostView == null)
                    _tigerVNCHostView = new TigerVNCHostView();
                else
                    _tigerVNCHostView.OnViewVisible();

                ContentControlApplication.Content = _tigerVNCHostView;
                break;
            case ApplicationName.WebConsole:
                if (_webConsoleHostView == null)
                    _webConsoleHostView = new WebConsoleHostView();
                else
                    _webConsoleHostView.OnViewVisible();

                ContentControlApplication.Content = _webConsoleHostView;
                break;
            case ApplicationName.SNMP:
                if (_snmpHostView == null)
                    _snmpHostView = new SNMPHostView();
                else
                    _snmpHostView.OnViewVisible();

                ContentControlApplication.Content = _snmpHostView;
                break;
            case ApplicationName.SNTPLookup:
                if (_sntpLookupHostView == null)
                    _sntpLookupHostView = new SNTPLookupHostView();
                else
                    _sntpLookupHostView.OnViewVisible();

                ContentControlApplication.Content = _sntpLookupHostView;
                break;
            case ApplicationName.HostsFileEditor:
                if (_hostsFileEditorView == null)
                    _hostsFileEditorView = new HostsFileEditorView();
                else
                    _hostsFileEditorView.OnViewVisible();

                ContentControlApplication.Content = _hostsFileEditorView;
                break;
            case ApplicationName.Firewall:
                if (_firewallView is null)
                    _firewallView = new FirewallView();
                else
                    _firewallView.OnViewVisible();

                ContentControlApplication.Content = _firewallView;
                break;
            case ApplicationName.LLDPCDPCapture:
                if (_lldpCdpCaptureView == null)
                    _lldpCdpCaptureView = new LLDPCDPCaptureView();
                else
                    _lldpCdpCaptureView.OnViewVisible();

                ContentControlApplication.Content = _lldpCdpCaptureView;
                break;
            case ApplicationName.MDNSDiscovery:
                if (_mdnsDiscoveryView == null)
                    _mdnsDiscoveryView = new MDNSDiscoveryView();
                else
                    _mdnsDiscoveryView.OnViewVisible();

                ContentControlApplication.Content = _mdnsDiscoveryView;
                break;
            case ApplicationName.WakeOnLAN:
                if (_wakeOnLanView == null)
                    _wakeOnLanView = new WakeOnLANView();
                else
                    _wakeOnLanView.OnViewVisible();

                ContentControlApplication.Content = _wakeOnLanView;
                break;
            case ApplicationName.RDAP:
                if (_rdapHostView == null)
                    _rdapHostView = new RDAPHostView();
                else
                    _rdapHostView.OnViewVisible();

                ContentControlApplication.Content = _rdapHostView;
                break;
            case ApplicationName.Whois:
                if (_whoisHostView == null)
                    _whoisHostView = new WhoisHostView();
                else
                    _whoisHostView.OnViewVisible();

                ContentControlApplication.Content = _whoisHostView;
                break;
            case ApplicationName.IPGeolocation:
                if (_ipGeolocationHostView == null)
                    _ipGeolocationHostView = new IPGeolocationHostView();
                else
                    _ipGeolocationHostView.OnViewVisible();

                ContentControlApplication.Content = _ipGeolocationHostView;
                break;
            case ApplicationName.SubnetCalculator:
                if (_subnetCalculatorHostView == null)
                    _subnetCalculatorHostView = new SubnetCalculatorHostView();
                else
                    _subnetCalculatorHostView.OnViewVisible();

                ContentControlApplication.Content = _subnetCalculatorHostView;
                break;
            case ApplicationName.BitCalculator:
                if (_bitCalculatorView == null)
                    _bitCalculatorView = new BitCalculatorView();
                else
                    _bitCalculatorView.OnViewVisible();

                ContentControlApplication.Content = _bitCalculatorView;
                break;
            case ApplicationName.Lookup:
                if (_lookupHostView == null)
                    _lookupHostView = new LookupHostView();
                else
                    _lookupHostView.OnViewVisible();

                ContentControlApplication.Content = _lookupHostView;
                break;
            case ApplicationName.Connections:
                if (_connectionsView == null)
                    _connectionsView = new ConnectionsView();
                else
                    _connectionsView.OnViewVisible();

                ContentControlApplication.Content = _connectionsView;
                break;
            case ApplicationName.Listeners:
                if (_listenersView == null)
                    _listenersView = new ListenersView();
                else
                    _listenersView.OnViewVisible();

                ContentControlApplication.Content = _listenersView;
                break;
            case ApplicationName.NeighborTable:
                if (_neighborTableView == null)
                    _neighborTableView = new NeighborTableView();
                else
                    _neighborTableView.OnViewVisible();

                ContentControlApplication.Content = _neighborTableView;
                break;
            default:
                Log.Error("Cannot show unknown application view: " + name);
                break;
        }
    }

    private void OnApplicationViewHide(ApplicationName name)
    {
        switch (name)
        {
            case ApplicationName.Dashboard:
                _dashboardView?.OnViewHide();
                break;
            case ApplicationName.NetworkInterface:
                _networkInterfaceView?.OnViewHide();
                break;
            case ApplicationName.WiFi:
                _wiFiView?.OnViewHide();
                break;
            case ApplicationName.IPScanner:
                _ipScannerHostView?.OnViewHide();
                break;
            case ApplicationName.PortScanner:
                _portScannerHostView?.OnViewHide();
                break;
            case ApplicationName.PingMonitor:
                _pingMonitorHostView?.OnViewHide();
                break;
            case ApplicationName.Traceroute:
                _tracerouteHostView?.OnViewHide();
                break;
            case ApplicationName.DNSLookup:
                _dnsLookupHostView?.OnViewHide();
                break;
            case ApplicationName.RemoteDesktop:
                _remoteDesktopHostView?.OnViewHide();
                break;
            case ApplicationName.Terminal:
                _terminalHostView?.OnViewHide();
                break;
            case ApplicationName.PuTTY:
                _puttyHostView?.OnViewHide();
                break;
            case ApplicationName.TigerVNC:
                _tigerVNCHostView?.OnViewHide();
                break;
            case ApplicationName.WebConsole:
                _webConsoleHostView?.OnViewHide();
                break;
            case ApplicationName.SNMP:
                _snmpHostView?.OnViewHide();
                break;
            case ApplicationName.SNTPLookup:
                _sntpLookupHostView?.OnViewHide();
                break;
            case ApplicationName.HostsFileEditor:
                _hostsFileEditorView?.OnViewHide();
                break;
            case ApplicationName.Firewall:
                _firewallView?.OnViewHide();
                break;
            case ApplicationName.LLDPCDPCapture:
                _lldpCdpCaptureView?.OnViewHide();
                break;
            case ApplicationName.MDNSDiscovery:
                _mdnsDiscoveryView?.OnViewHide();
                break;
            case ApplicationName.WakeOnLAN:
                _wakeOnLanView?.OnViewHide();
                break;
            case ApplicationName.RDAP:
                _rdapHostView?.OnViewHide();
                break;
            case ApplicationName.Whois:
                _whoisHostView?.OnViewHide();
                break;
            case ApplicationName.IPGeolocation:
                _ipGeolocationHostView?.OnViewHide();
                break;
            case ApplicationName.Lookup:
                _lookupHostView?.OnViewHide();
                break;
            case ApplicationName.SubnetCalculator:
                _subnetCalculatorHostView?.OnViewHide();
                break;
            case ApplicationName.BitCalculator:
                _bitCalculatorView?.OnViewHide();
                break;
            case ApplicationName.Connections:
                _connectionsView?.OnViewHide();
                break;
            case ApplicationName.Listeners:
                _listenersView?.OnViewHide();
                break;
            case ApplicationName.NeighborTable:
                _neighborTableView?.OnViewHide();
                break;
            default:
                Log.Error("Cannot hide unknown application view: " + name);
                break;
        }
    }

    private void ClearSearchOnApplicationListMinimize()
    {
        if (ApplicationViewIsExpanded)
            return;

        if (ApplicationViewIsOpen && TextBoxApplicationSearchIsFocused)
            return;

        if (ApplicationViewIsOpen && ApplicationViewIsMouseOver)
            return;

        ApplicationSearch = string.Empty;

        // Scroll into view. The selection doesn't change here, so ListViewApplication_OnSelectionChanged doesn't scroll.
        ListViewApplication.ScrollIntoView(SelectedApplication);
    }

    /// <summary>
    ///     Scrolls the selected application into view, also if it was selected from somewhere else (e.g. the dashboard,
    ///     another application or the run command).
    /// </summary>
    private void ListViewApplication_OnSelectionChanged(object sender,
        System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (ListViewApplication.SelectedItem != null)
            ListViewApplication.ScrollIntoView(ListViewApplication.SelectedItem);
    }

    private async void NavigationManager_ApplicationRequested(object sender, ApplicationRequest request)
    {
        // Requested from another window (e.g. the status window): show the main window, also for the error message below
        ShowWindow();

        // Clear the search, otherwise the application may be filtered out
        ApplicationSearch = string.Empty;

        // Try to find the application (hidden applications can't be opened)
        var application = Applications.Cast<ApplicationInfo>().FirstOrDefault(x => x.Name == request.Application);

        // Show error message if the application was not found
        if (application == null)
        {
            var useScreenshot = !ConfigurationManager.IsDialogOpen;

            var messageTask = DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error,
                string.Format(Strings.CouldNotFindApplicationXXXMessage,
                $"{request.Application}"), ChildWindowIcon.Error);

            // After the message is opened: it closes the run command, which calls OnDialogClose()
            ConfigurationManager.OnDialogOpen(useScreenshot);

            await messageTask;

            ConfigurationManager.OnDialogClose();

            return;
        }

        if (SettingsViewIsOpen)
            CloseSettings();

        // Change application view
        SelectedApplication = application;

        // Only open the application, unless the request shows a part of it (e.g. the port lookup)
        if (string.IsNullOrEmpty(request.Target) && request.Profile == null &&
            request is not (LookupRequest or ShowTabRequest or TerminalRequest))
            return;

        // Create a new tab / perform the action in the application (only if it is shown)
        if (SelectedApplication?.Name == request.Application &&
            ContentControlApplication.Content is IApplicationRequestHandler handler)
            handler.Open(request);
        else
            Log.Warn($"Application {request.Application} cannot handle a request with a target or profile.");
    }

    /// <summary>
    ///     Disable copy, cut, paste because we cannot handle it properly in the TextBoxApplicationSearch.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void TextBoxApplicationSearch_OnPreviewExecuted(object sender, ExecutedRoutedEventArgs e)
    {
        // Disable copy, cut, paste
        if (e.Command == ApplicationCommands.Copy ||
            e.Command == ApplicationCommands.Cut ||
            e.Command == ApplicationCommands.Paste)
            e.Handled = true;
    }

    #endregion

    #region Run Command

    public ICommand OpenRunCommand => new RelayCommand(_ => OpenRunAction(), _ => !DialogHelper.IsAnyDialogOpen());

    private void OpenRunAction()
    {
        var childWindow = new RunCommandChildWindow(this);

        // A message of an application that was run with Ctrl+Enter (the dialog stays open, e.g. an error of the Ping
        // Monitor) closes the dialog first, so the dialogs are not shown on top of each other.
        void DialogHelper_DialogOpening(object sender, EventArgs e) => CloseDialog();

        void CloseDialog()
        {
            DialogHelper.DialogOpening -= DialogHelper_DialogOpening;

            childWindow.IsOpen = false;

            ConfigurationManager.OnDialogClose();
        }

        DialogHelper.DialogOpening += DialogHelper_DialogOpening;

        var childWindowViewModel = new RunCommandViewModel(instance =>
        {
            // Ctrl+Enter: the dialog stays open to run another command.
            if (!instance.KeepOpen)
                CloseDialog();

            if (instance.IsSettings)
                NavigationManager.OpenSettings();
            else
                NavigationManager.Open(instance.Request);
        }, _ => CloseDialog());

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.OnDialogOpen();

        _ = this.ShowChildWindowAsync(childWindow);
    }

    #endregion

    #region Settings

    private void OpenSettings()
    {
        OnApplicationViewHide(SelectedApplication.Name);

        if (_settingsView == null)
        {
            _settingsView = new SettingsView();
            ContentControlSettings.Content = _settingsView;
        }
        else
        {
            _settingsView.OnViewVisible();
        }

        _settingsView.ChangeSettingsView(SelectedApplication.Name);

        // Show the view (this will hide other content)
        SettingsViewIsOpen = true;
    }

    private void NavigationManager_SettingsRequested(object sender, EventArgs e)
    {
        // The settings are already open (e.g. run command "settings"), keep the current page.
        if (SettingsViewIsOpen)
            return;

        // Clear the search, otherwise no application may be selected (the settings page depends on it)
        ApplicationSearch = string.Empty;

        OpenSettings();
    }

    private void CloseSettings()
    {
        SettingsViewIsOpen = false;

        _settingsView.OnViewHide();

        // Change HotKeys
        if (_hotKeysChanged)
        {
            UnregisterHotKeys();
            RegisterHotKeys();

            _hotKeysChanged = false;
        }

        // Refresh the application view
        OnApplicationViewVisible(SelectedApplication.Name);

        // A dialog (run command) can still be open, its screenshot shows the settings
        ConfigurationManager.OnApplicationChanged();
    }

    #endregion

    #region Profiles

    private void LoadProfiles()
    {
        _isProfileFilesLoading = true;
        ProfileFiles = new CollectionViewSource { Source = ProfileManager.ProfileFiles }.View;
        ProfileFiles.SortDescriptions.Add(
            new SortDescription(nameof(ProfileFileInfo.Name), ListSortDirection.Ascending));
        _isProfileFilesLoading = false;

        ProfileManager.OnLoadedProfileFileChangedEvent += ProfileManager_OnLoadedProfileFileChangedEvent;
        ProfileManager.OnProfileMigrationStarted += ProfileManager_OnProfileMigrationStarted;
        ProfileManager.OnProfileMigrationCompleted += ProfileManager_OnProfileMigrationCompleted;

        SelectedProfileFile = ProfileFiles.SourceCollection.Cast<ProfileFileInfo>()
            .FirstOrDefault(x => x.Name == SettingsManager.Current.Profiles_LastSelected);
        SelectedProfileFile ??= ProfileFiles.SourceCollection.Cast<ProfileFileInfo>().FirstOrDefault();
    }

    private async void LoadProfile(ProfileFileInfo info, bool showWrongPassword = false)
    {
        // Disable profile management while switching profiles
        ConfigurationManager.Current.ProfileManagerIsEnabled = false;
        ConfigurationManager.Current.ProfileManagerErrorMessage = string.Empty;

        if (info.IsEncrypted && !info.IsPasswordValid)
        {
            var childWindow = new CredentialsPasswordProfileFileChildWindow();

            var viewModel = new CredentialsPasswordProfileFileViewModel(instance =>
            {
                childWindow.IsOpen = false;

                ConfigurationManager.OnDialogClose();

                info.Password = instance.Password;

                SwitchProfile(info);
            }, _ =>
            {
                childWindow.IsOpen = false;

                ConfigurationManager.OnDialogClose();

                ProfileManager.Unload();
            }, info.Name, showWrongPassword);

            childWindow.Title = Strings.UnlockProfileFile;

            childWindow.DataContext = viewModel;

            ConfigurationManager.OnDialogOpen();

            await this.ShowChildWindowAsync(childWindow);
        }
        else
        {
            SwitchProfile(info);
        }
    }

    private async void SwitchProfile(ProfileFileInfo info)
    {
        try
        {
            ProfileManager.Switch(info);

            // Enable profile management after successfully loading the profiles
            ConfigurationManager.Current.ProfileManagerShowUnlock = false;
            ConfigurationManager.Current.ProfileManagerIsEnabled = true;
        }
        catch (CryptographicException)
        {
            // Wrong password, try again...
            LoadProfile(info, true);
        }
        catch (Exception ex)
        {
            ConfigurationManager.Current.ProfileManagerErrorMessage =
                Strings.ProfileFileCouldNotBeLoaded;

            ConfigurationManager.OnDialogOpen();

            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.ProfileFileCouldNotBeLoaded,
                   string.Format(Strings.ProfileFileCouldNotBeLoadedMessage, ex.Message), ChildWindowIcon.Error);

            ConfigurationManager.OnDialogClose();
        }
    }

    /// <summary>
    ///     Update the view when the loaded profile file changed
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void ProfileManager_OnLoadedProfileFileChangedEvent(object sender, ProfileFileInfoArgs e)
    {
        _isProfileFileUpdating = e.ProfileFileUpdating;

        SelectedProfileFile = ProfileFiles.SourceCollection.Cast<ProfileFileInfo>()
            .FirstOrDefault(x => x.Equals(e.ProfileFileInfo));

        _isProfileFileUpdating = false;
    }

    private void ProfileManager_OnProfileMigrationCompleted(object sender, EventArgs e)
    {
        _isProfileFileUpdating = false;
    }

    private void ProfileManager_OnProfileMigrationStarted(object sender, EventArgs e)
    {
        _isProfileFileUpdating = true;
    }

    #endregion

    #region Update check

    private void CheckForUpdates()
    {
        var updater = new Updater();

        updater.UpdateAvailable += Updater_UpdateAvailable;

        updater.CheckOnGitHub(Properties.Resources.NETworkManager_GitHub_User,
            Properties.Resources.NETworkManager_GitHub_Repo, AssemblyManager.Current.Version,
            SettingsManager.Current.Update_CheckForPreReleases);
    }

    private void Updater_UpdateAvailable(object sender, UpdateAvailableArgs e)
    {
        UpdateReleaseUrl = e.Release.Prerelease
            ? e.Release.HtmlUrl
            : Properties.Resources.NETworkManager_LatestReleaseUrl;
        UpdateAvailableToolTip = string.Format(
            e.Release.Prerelease ? Strings.PreReleaseAvailableVersionX : Strings.UpdateAvailableVersionX,
            e.Release.TagName);
        IsUpdateAvailable = true;
    }

    #endregion

    #region Handle WndProc messages (Single instance, handle HotKeys)

    private HwndSource _hwndSource;

    // This is called after MainWindow() and before OnContentRendered() --> to register hotkeys...
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        _hwndSource = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        _hwndSource?.AddHook(HwndHook);

        WindowTransparencyHelper.Apply(this, AppearanceManager.WindowTransparency);

        RegisterHotKeys();
    }

    [DebuggerStepThrough]
    private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // Single instance or Hotkey --> Show window
        if (msg == SingleInstance.WM_SHOWME || (msg == WmHotkey && wParam.ToInt32() == 1))
        {
            ShowWindow();
            handled = true;

            return IntPtr.Zero;
        }

        // Hotkey --> Show window and open the run command
        if (msg == WmHotkey && wParam.ToInt32() == 2)
        {
            ShowWindow();

            if (OpenRunCommand.CanExecute(null))
                OpenRunCommand.Execute(null);

            handled = true;

            return IntPtr.Zero;
        }

        handled = false;

        return IntPtr.Zero;
    }

    #endregion

    #region Global HotKeys

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, int fsModifiers, int vk);

    [DllImport("user32.dll")]

    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    // WM_HOTKEY
    private const int WmHotkey = 0x0312;

    /* ID | Command
     *  ---|-------------------
     *  1  | ShowWindow()
     *  2  | ShowWindow() + OpenRunAction()
     */

    private readonly List<int> _registeredHotKeys = [];

    private void RegisterHotKeys()
    {
        if (SettingsManager.Current.HotKey_ShowWindowEnabled)
            RegisterHotKey(1, SettingsManager.Current.HotKey_ShowWindowModifier,
                SettingsManager.Current.HotKey_ShowWindowKey);

        if (SettingsManager.Current.HotKey_RunCommandEnabled)
            RegisterHotKey(2, SettingsManager.Current.HotKey_RunCommandModifier,
                SettingsManager.Current.HotKey_RunCommandKey);
    }

    /// <summary>
    ///     Registers a hotkey. It fails if the combination is already used (e.g. by the other hotkey or another
    ///     application), then it is logged and not unregistered later.
    /// </summary>
    private void RegisterHotKey(int id, int modifier, int key)
    {
        if (RegisterHotKey(new WindowInteropHelper(this).Handle, id, modifier, key))
            _registeredHotKeys.Add(id);
        else
            Log.Warn($"Hotkey {id} could not be registered, the key combination is already in use.");
    }

    private void UnregisterHotKeys()
    {
        // Unregister all registered keys
        foreach (var i in _registeredHotKeys)
            UnregisterHotKey(new WindowInteropHelper(this).Handle, i);

        // Clear list
        _registeredHotKeys.Clear();
    }

    #endregion

    #region NotifyIcon

    private void InitNotifyIcon()
    {
        _notifyIcon = new NotifyIcon();

        // Get the application icon for the tray
        using (var iconStream = Application
                   .GetResourceStream(new Uri("pack://application:,,,/NETworkManager.ico"))?.Stream)
        {
            if (iconStream != null)
                _notifyIcon.Icon = new Icon(iconStream);
        }

        _notifyIcon.Text = Title;
        _notifyIcon.Click += NotifyIcon_Click;
        _notifyIcon.MouseDown += NotifyIcon_MouseDown;
        _notifyIcon.Visible = true;
    }

    private void NotifyIcon_MouseDown(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right)
            return;

        var trayMenu = (ContextMenu)FindResource("ContextMenuNotifyIcon");

        trayMenu.IsOpen = true;
    }

    private void NotifyIcon_Click(object sender, EventArgs e)
    {
        var mouse = (MouseEventArgs)e;

        if (mouse.Button != MouseButtons.Left)
            return;

        if (OpenStatusWindowCommand.CanExecute(null))
            OpenStatusWindowCommand.Execute(null);
    }

    /// <summary>
    ///     Window state before the last change: only a restore from minimized shows the window again (not maximize /
    ///     restore down). The window never starts minimized (the saved position is normal or maximized).
    /// </summary>
    private WindowState _previousWindowState = WindowState.Normal;

    private void MetroWindowMain_StateChanged(object sender, EventArgs e)
    {
        // Keep the fixed size in screenshot mode (e.g. double-click on the title bar)
        if (CommandLineManager.Current.Screenshot && WindowState == WindowState.Maximized)
        {
            WindowState = WindowState.Normal;
            return;
        }

        var wasMinimized = _previousWindowState == WindowState.Minimized;
        _previousWindowState = WindowState;

        if (WindowState != WindowState.Minimized)
        {
            // Restored from minimized: the dashboard may be outdated (e.g. a network change while minimized). Maximize /
            // restore down: the window was shown all the time, the widgets are not checked again
            if (wasMinimized)
                _dashboardView?.OnMainWindowShown();

            return;
        }

        // Minimized: no live values in the background (latency)
        _dashboardView?.OnMainWindowHidden();

        if (SettingsManager.Current.Window_MinimizeToTrayInsteadOfTaskbar)
            HideWindowToTray();
    }

    private void ContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is ContextMenu menu)
            menu.DataContext = this;
    }

    #endregion

    #region ICommands & Actions

    public ICommand OpenStatusWindowCommand => new RelayCommand(_ => OpenStatusWindowAction());

    private void OpenStatusWindowAction()
    {
        OpenStatusWindow();
    }

    public ICommand RestartApplicationCommand => new RelayCommand(_ => RestartApplicationAction());

    private void RestartApplicationAction()
    {
        RestartApplication();
    }

    public ICommand OpenWebsiteCommand => new RelayCommand(OpenWebsiteAction);

    private static void OpenWebsiteAction(object url)
    {
        ExternalProcessStarter.OpenUrl((string)url);
    }

    public ICommand OpenDocumentationCommand => new RelayCommand(_ => OpenDocumentationAction());

    private void OpenDocumentationAction()
    {
        DocumentationManager.OpenDocumentation(SettingsViewIsOpen
            ? _settingsView.GetDocumentationIdentifier()
            : DocumentationManager.GetIdentifierByApplicationName(SelectedApplication.Name));
    }

    public ICommand OpenApplicationListCommand => new RelayCommand(_ => OpenApplicationListAction());

    private void OpenApplicationListAction()
    {
        ApplicationViewIsOpen = true;
        TextBoxApplicationSearch.Focus();
    }

    public ICommand UnlockProfileCommand => new RelayCommand(_ => UnlockProfileAction(),
        _ => !DialogHelper.IsAnyDialogOpen());

    private void UnlockProfileAction()
    {
        LoadProfile(SelectedProfileFile);
    }

    public ICommand OpenSettingsCommand => new RelayCommand(_ => OpenSettingsAction());

    private void OpenSettingsAction()
    {
        OpenSettings();
    }

    public ICommand OpenSettingsFromTrayCommand => new RelayCommand(_ => OpenSettingsFromTrayAction());

    private void OpenSettingsFromTrayAction()
    {
        // Bring window to front
        ShowWindow();

        OpenSettings();
    }

    public ICommand CloseSettingsCommand => new RelayCommand(_ => CloseSettingsAction());

    private void CloseSettingsAction()
    {
        CloseSettings();
    }

    public ICommand ShowWindowCommand => new RelayCommand(_ => ShowWindowAction());

    private void ShowWindowAction()
    {
        ShowWindow();
    }

    public ICommand CloseApplicationCommand => new RelayCommand(_ => CloseApplicationAction());

    private void CloseApplicationAction()
    {
        CloseApplication();
    }

    private void CloseApplication()
    {
        _isClosing = true;

        // Make it thread safe when it's called inside a dialog
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(Close));
    }

    public void RestartApplication(bool asAdmin = false)
    {
        ExternalProcessStarter.RunProcess(AssemblyManager.Current.FilePath,
            $"{CommandLineManager.GetParameterWithSplitIdentifier(CommandLineManager.ParameterRestartPid)}{Environment.ProcessId} {CommandLineManager.GetParameterWithSplitIdentifier(CommandLineManager.ParameterApplication)}{SelectedApplication.Name}{GetScreenshotParameter()}",
            asAdmin);

        CloseApplication();
    }

    /// <summary>
    ///     Keeps the screenshot mode after a restart (e.g. language changed, restart as administrator).
    /// </summary>
    private static string GetScreenshotParameter()
    {
        if (!CommandLineManager.Current.Screenshot)
            return string.Empty;

        return $" {CommandLineManager.ParameterScreenshot}";
    }

    public ICommand ApplicationListMouseEnterCommand => new RelayCommand(_ => ApplicationListMouseEnterAction());

    private void ApplicationListMouseEnterAction()
    {
        ApplicationViewIsMouseOver = true;
    }

    public ICommand ApplicationListMouseLeaveCommand => new RelayCommand(_ => ApplicationListMouseLeaveAction());

    private void ApplicationListMouseLeaveAction()
    {
        // Don't minimize the list, if the user has accidentally moved the mouse while searching
        if (!TextBoxApplicationSearchIsFocused)
            ApplicationViewIsOpen = false;

        ApplicationViewIsMouseOver = false;
    }

    public ICommand TextBoxSearchGotFocusCommand => new RelayCommand(_ => TextBoxSearchGotFocusAction());

    private void TextBoxSearchGotFocusAction()
    {
        TextBoxApplicationSearchIsFocused = true;
    }

    public ICommand TextBoxSearchLostFocusCommand => new RelayCommand(_ => TextBoxSearchLostFocusAction());

    private void TextBoxSearchLostFocusAction()
    {
        if (!ApplicationViewIsMouseOver)
            ApplicationViewIsOpen = false;

        TextBoxApplicationSearchIsFocused = false;
    }

    public ICommand ClearSearchCommand => new RelayCommand(_ => ClearSearchAction());

    private void ClearSearchAction()
    {
        ApplicationSearch = string.Empty;
    }

    #endregion

    #region Methods

    private void ShowWindow()
    {
        if (_isInTray)
            ShowWindowFromTray();

        if (!IsActive)
            BringWindowToFront();
    }

    private void HideWindowToTray()
    {
        if (_notifyIcon == null)
            InitNotifyIcon();

        _isInTray = true;

        if (_notifyIcon != null)
            _notifyIcon.Visible = true;

        Hide();

        // No live values in the background (latency)
        _dashboardView?.OnMainWindowHidden();
    }

    private void ShowWindowFromTray()
    {
        _isInTray = false;

        Show();

        // The dashboard may be outdated (e.g. a network change while in the tray). Still minimized (minimized to the
        // tray): checked when it is restored (StateChanged), not while it is minimized
        if (WindowState != WindowState.Minimized)
            _dashboardView?.OnMainWindowShown();

        _notifyIcon.Visible = SettingsManager.Current.TrayIcon_AlwaysShowIcon;
    }

    private void BringWindowToFront()
    {
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;

        Activate();
    }

    private void ConfigureDNSServer()
    {
        Log.Info("Configure application DNS servers...");

        DNSClientSettings dnsSettings = new();

        if (SettingsManager.Current.Network_UseCustomDNSServer)
        {
            if (SettingsManager.Current.Network_CustomDNSServers.Count > 0)
            {
                Log.Info(
                    $"Use custom DNS servers ({string.Join("; ", SettingsManager.Current.Network_CustomDNSServers)})...");

                dnsSettings.UseCustomDNSServers = true;
                dnsSettings.DNSServers =
                [
                    .. SettingsManager.Current.Network_CustomDNSServers
                        // Trimmed: older versions saved a pasted IP address with its spaces, which can't be parsed
                        .Select(dnsServer => (dnsServer.Server.Trim(), dnsServer.Port))
                ];
            }
            else
            {
                Log.Info(
                    $"Custom DNS servers could not be set (Setting \"{nameof(SettingsManager.Current.Network_CustomDNSServers)}\" is empty)! Fallback to Windows default DNS servers...");
            }
        }
        else
        {
            Log.Info("Use Windows default DNS servers...");
        }

        if (SettingsManager.Current.Network_AddDNSSuffix)
        {
            dnsSettings.AddDNSSuffix = true;
            dnsSettings.DNSSuffix = SettingsManager.Current.Network_UseCustomDNSSuffix
                ? SettingsManager.Current.Network_CustomDNSSuffix?.TrimStart('.')
                : DNSClientHelper.DetectDNSSuffix();
        }

        DNSClient.GetInstance().Configure(dnsSettings);
    }

    #endregion

    #region Status window

    private void OpenStatusWindow(bool enableCloseTimer = false)
    {
        _statusWindow.ShowWindow(enableCloseTimer);
    }

    /// <summary>
    ///     Called by the <see cref="NetworkChange" /> events (thread pool, several times per change). (Re)starts the
    ///     timer on the UI thread, so the change is handled once, when the network has settled.
    /// </summary>
    private void OnNetworkHasChanged()
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (!_networkChangeDispatcherTimer.IsEnabled)
            {
                _firstNetworkChange = DateTime.Now;
            }
            else if (DateTime.Now - _firstNetworkChange >=
                     TimeSpan.FromMilliseconds(GlobalStaticConfiguration.NetworkChangeDetectionDelay * 3))
            {
                // Waited long enough: let the running timer handle the change
                return;
            }

            _networkChangeDispatcherTimer.Stop();
            _networkChangeDispatcherTimer.Start();
        });
    }

    private void NetworkChangeDispatcherTimer_Tick(object sender, EventArgs e)
    {
        _networkChangeDispatcherTimer.Stop();

        Log.Info("Network availability or address has changed!");

        // Reconfigure the DNS client if network changed - re-detects the Windows default DNS servers
        // and, if enabled, the auto-detected DNS suffix (both of which can differ on the new network).
        // On the UI thread like after a change of the DNS settings, so both can't overlap (the last one wins).
        try
        {
            Log.Info("Update DNS server configuration...");
            ConfigureDNSServer();
        }
        catch (Exception ex)
        {
            Log.Error("Could not update the DNS server configuration after the network has changed.", ex);
        }

        // Check the network connection on the dashboard again
        _dashboardView?.OnNetworkChanged(!_isInTray && WindowState != WindowState.Minimized);

        // Show status window on network change
        if (SettingsManager.Current.Status_ShowWindowOnNetworkChange)
            OpenStatusWindow(true);
    }

    #endregion

    #region Focus embedded window

    private void MetroMainWindow_Activated(object sender, EventArgs e)
    {
        FocusEmbeddedWindow();
    }

    private async void FocusEmbeddedWindow()
    {
        // Delay the focus to prevent blocking the ui
        // Detect if window is resizing
        do
        {
            await Task.Delay(250);
        } while (Control.MouseButtons == MouseButtons.Left);

        /* Don't continue if
           - Application is not set
           - Settings are opened
           - Profile file DropDown is opened
           - Application search TextBox is opened
           - Profile filter (tags) popup is opened
           - Dialog over an embedded window is opened (FixAirspace)
        */
        if (SelectedApplication == null ||
            // MainWindow
            SettingsViewIsOpen ||
            IsProfileFileDropDownOpened ||
            TextBoxApplicationSearchIsFocused ||
            // Global dialogs
            ConfigurationManager.Current.IsProfileFilterPopupOpen ||
            ConfigurationManager.Current.FixAirspace)
            return;

        // Switch by name
        switch (SelectedApplication.Name)
        {
            case ApplicationName.Terminal:
                _terminalHostView?.FocusEmbeddedWindow();
                break;
            case ApplicationName.PuTTY:
                _puttyHostView?.FocusEmbeddedWindow();
                break;
        }
    }

    #endregion
}
