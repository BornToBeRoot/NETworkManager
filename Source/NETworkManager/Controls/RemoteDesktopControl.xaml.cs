// Documenation: https://docs.microsoft.com/en-us/windows/desktop/termserv/remote-desktop-web-connection-reference

using AxMSTSCLib;
using log4net;
using MSTSCLib;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.RemoteDesktop;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace NETworkManager.Controls;

public partial class RemoteDesktopControl : UserControlBase, IDragablzTabItem
{
    #region Variables
    private static readonly ILog Log = LogManager.GetLogger(typeof(RemoteDesktopControl));

    private bool _initialized;
    private bool _configured;
    private bool _closed;

    // Restarted with every change of the size, so that the session is only adjusted at the end
    private readonly DispatcherTimer _adjustScreenTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };

    private readonly Guid _tabId;
    private readonly RemoteDesktopSessionInfo _sessionInfo;

    public double WindowsFormsHostMaxWidth
    {
        get;
        private set
        {
            if (Math.Abs(value - field) < double.Epsilon)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public double WindowsFormsHostMaxHeight
    {
        get;
        private set
        {
            if (Math.Abs(value - field) < double.Epsilon)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool IsConnected
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();

            // Changed by an event of the client, not by an input
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public bool IsConnecting
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();

            // Changed by an event of the client, not by an input
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public string DisconnectReason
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

    public bool IsViewOnly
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

    #region Constructor, load
    public RemoteDesktopControl(Guid tabId, RemoteDesktopSessionInfo sessionInfo)
    {
        InitializeComponent();
        DataContext = this;

        ConfigurationManager.Current.RemoteDesktopTabCount++;

        _tabId = tabId;
        _sessionInfo = sessionInfo;

        // Seed the initial view-only state from the session settings (applied on connect).
        IsViewOnly = sessionInfo.ViewOnly;

        _adjustScreenTimer.Tick += AdjustScreenTimer_Tick;

        RdpClient.OnConnected += RdpClient_OnConnected;
        RdpClient.OnLoginComplete += RdpClient_OnLoginComplete;
        RdpClient.OnDisconnected += RdpClient_OnDisconnected;

        Dispatcher.ShutdownStarted += Dispatcher_ShutdownStarted;
    }


    private void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        // Connect after the control is drawn and only on the first init
        if (_initialized || _closed)
            return;

        _initialized = true;

        Connect();
    }

    private void Dispatcher_ShutdownStarted(object sender, EventArgs e)
    {
        CloseTab();
    }

    #endregion

    #region ICommands & Actions

    // Used by the buttons of the control and the context menu of the tab (RemoteDesktopTabContextMenu)

    public ICommand ReconnectCommand => new RelayCommand(_ => Connect(), _ => !IsConnected && !IsConnecting);

    public ICommand DisconnectCommand => new RelayCommand(_ => Disconnect(), _ => IsConnected || IsConnecting);

    public ICommand FullscreenCommand =>
        new RelayCommand(_ => FullScreen(), _ => IsConnectedAndNotViewOnly_CanExecute());

    public ICommand AdjustScreenCommand => new RelayCommand(_ => AdjustScreen(true), _ => IsConnected);

    public ICommand ViewOnlyCommand => new RelayCommand(_ => ToggleViewOnly(), _ => IsConnected);

    public ICommand SendKeyCommand => new RelayCommand(keystroke => SendKeyAction((Keystroke)keystroke),
        _ => IsConnectedAndNotViewOnly_CanExecute());

    // Used to block actions that would bypass view-only mode (e.g. fullscreen, Ctrl+Alt+Del).
    private bool IsConnectedAndNotViewOnly_CanExecute()
    {
        return !DialogHelper.IsAnyDialogOpen() && IsConnected && !IsViewOnly;
    }

    private async void SendKeyAction(Keystroke keystroke)
    {
        try
        {
            SendKey(keystroke);
        }
        catch (Exception ex)
        {
            Log.Error($"Could not send keystroke {keystroke}!", ex);

            var message = $"{Strings.CouldNotSendKeystroke}\n\nMessage:\n{ex.Message}";

            // A dialog would be hidden behind the session in a dragged-out window
            if (Window.GetWindow(this) != Application.Current.MainWindow)
            {
                MessageBox.Show(message, Strings.Error, MessageBoxButton.OK, MessageBoxImage.Error);

                return;
            }

            ConfigurationManager.OnDialogOpen();

            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, message,
                ChildWindowIcon.Error);

            ConfigurationManager.OnDialogClose();
        }
    }

    #endregion

    #region Methods

    /// <summary>
    /// Get the size of the session in physical pixels.
    /// </summary>
    private (int Width, int Height) GetDesktopSize()
    {
        // Get the screen size
        double desktopWidth, desktopHeight;

        if (_sessionInfo.AdjustScreenAutomatically || _sessionInfo.UseCurrentViewSize)
        {
            desktopWidth = RdpGrid.ActualWidth;
            desktopHeight = RdpGrid.ActualHeight;
        }
        else
        {
            desktopWidth = _sessionInfo.DesktopWidth;
            desktopHeight = _sessionInfo.DesktopHeight;
        }

        var scaleFactor = GetDpiScaleFactor();

        return (RemoteDesktopDisplay.GetDesktopSize(desktopWidth, scaleFactor),
            RemoteDesktopDisplay.GetDesktopSize(desktopHeight, scaleFactor));
    }

    /// <summary>
    /// Connect to the remote session. The client is configured with the first connection and reused to reconnect.
    /// </summary>
    private void Connect()
    {
        if (_closed || IsConnecting || IsConnected)
            return;

        IsConnecting = true;

        try
        {
            if (!_configured)
            {
                Configure();

                _configured = true;
            }

            SetInitialDisplay();

            RdpClient.Connect();
        }
        catch (Exception ex)
        {
            Log.Error($"Could not connect to {_sessionInfo.Hostname}!", ex);

            IsConnecting = false;
            DisconnectReason = ex.Message;
        }
    }

    /// <summary>
    /// Set the size and scaling before connecting, both can change until the session is connected again.
    /// </summary>
    private void SetInitialDisplay()
    {
        var desktopSize = GetDesktopSize();

        RdpClient.DesktopWidth = desktopSize.Width;
        RdpClient.DesktopHeight = desktopSize.Height;

        FixWindowsFormsHostSize(desktopSize.Width, desktopSize.Height);

        var scaleFactor = GetDpiScaleFactor();
        var extendedSettings = (IMsRdpExtendedSettings)RdpClient.GetOcx();

        extendedSettings.set_Property("DesktopScaleFactor", RemoteDesktopDisplay.GetDesktopScaleFactor(scaleFactor));
        extendedSettings.set_Property("DeviceScaleFactor", RemoteDesktopDisplay.GetDeviceScaleFactor(scaleFactor));
    }

    /// <summary>
    /// Configure the RDP client with the given session info.
    /// </summary>
    private void Configure()
    {
        RdpClient.CreateControl();

        var advancedSettings = RdpClient.AdvancedSettings9;
        var transportSettings = RdpClient.TransportSettings2;

        // General
        RdpClient.Server = _sessionInfo.Hostname;

        // Credentials
        if (_sessionInfo.UseCredentials)
        {
            RdpClient.UserName = _sessionInfo.Username;

            if (!string.IsNullOrEmpty(_sessionInfo.Domain))
                RdpClient.Domain = _sessionInfo.Domain;

            advancedSettings.ClearTextPassword = SecureStringHelper.ConvertToString(_sessionInfo.Password);
        }

        // Admin (console) session
        advancedSettings.ConnectToAdministerServer = _sessionInfo.AdminSession;

        // Network
        advancedSettings.RDPPort = _sessionInfo.Port;

        // Display
        RdpClient.ColorDepth = _sessionInfo.ColorDepth; // 8, 15, 16, 24

        // Authentication
        advancedSettings.AuthenticationLevel = _sessionInfo.AuthenticationLevel;
        advancedSettings.EnableCredSspSupport = _sessionInfo.EnableCredSspSupport;

        // Gateway server
        if (_sessionInfo.EnableGatewayServer && !string.IsNullOrEmpty(_sessionInfo.GatewayServerHostname))
        {
            transportSettings.GatewayProfileUsageMethod = (uint)GatewayProfileUsageMethod.Explicit;
            transportSettings.GatewayUsageMethod = (uint)(_sessionInfo.GatewayServerBypassLocalAddresses
                ? GatewayUsageMethod.Detect
                : GatewayUsageMethod.Direct);
            transportSettings.GatewayHostname = _sessionInfo.GatewayServerHostname;
            transportSettings.GatewayCredsSource = (uint)_sessionInfo.GatewayServerLogonMethod;
            transportSettings.GatewayCredSharing =
                _sessionInfo.GatewayServerShareCredentialsWithRemoteComputer ? 1u : 0u;

            // Credentials            
            if (_sessionInfo.UseGatewayServerCredentials && Equals(_sessionInfo.GatewayServerLogonMethod,
                    GatewayUserSelectedCredsSource.Userpass))
            {
                transportSettings.GatewayUsername = _sessionInfo.GatewayServerUsername;

                if (!string.IsNullOrEmpty(_sessionInfo.GatewayServerDomain))
                    transportSettings.GatewayDomain = _sessionInfo.GatewayServerDomain;

                transportSettings.GatewayPassword =
                    SecureStringHelper.ConvertToString(_sessionInfo.GatewayServerPassword);
            }
        }
        else
        {
            transportSettings.GatewayProfileUsageMethod = (uint)GatewayProfileUsageMethod.Default;
            transportSettings.GatewayUsageMethod = (uint)GatewayUsageMethod.NoneDirect;
        }

        // Remote audio
        advancedSettings.AudioRedirectionMode = (uint)_sessionInfo.AudioRedirectionMode;
        advancedSettings.AudioCaptureRedirectionMode = _sessionInfo.AudioCaptureRedirectionMode == 0;

        // Keyboard
        RdpClient.SecuredSettings3.KeyboardHookMode = (int)_sessionInfo.KeyboardHookMode;

        // Devices and resources
        advancedSettings.RedirectClipboard = _sessionInfo.RedirectClipboard;
        advancedSettings.RedirectDevices = _sessionInfo.RedirectDevices;
        advancedSettings.RedirectDrives = _sessionInfo.RedirectDrives;
        advancedSettings.RedirectPorts = _sessionInfo.RedirectPorts;
        advancedSettings.RedirectSmartCards = _sessionInfo.RedirectSmartCards;
        advancedSettings.RedirectPrinters = _sessionInfo.RedirectPrinters;

        // Performance
        advancedSettings.BitmapPeristence = _sessionInfo.PersistentBitmapCaching ? 1 : 0;
        advancedSettings.EnableAutoReconnect = _sessionInfo.ReconnectIfTheConnectionIsDropped;

        // Experience
        if (_sessionInfo.NetworkConnectionType != 0)
        {
            advancedSettings.NetworkConnectionType = (uint)_sessionInfo.NetworkConnectionType;

            if (!_sessionInfo.DesktopBackground)
                advancedSettings.PerformanceFlags |=
                    RemoteDesktopPerformanceConstants.TS_PERF_DISABLE_WALLPAPER;

            if (_sessionInfo.FontSmoothing)
                advancedSettings.PerformanceFlags |=
                    RemoteDesktopPerformanceConstants.TS_PERF_ENABLE_FONT_SMOOTHING;

            if (_sessionInfo.DesktopComposition)
                advancedSettings.PerformanceFlags |=
                    RemoteDesktopPerformanceConstants.TS_PERF_ENABLE_DESKTOP_COMPOSITION;

            if (!_sessionInfo.ShowWindowContentsWhileDragging)
                advancedSettings.PerformanceFlags |=
                    RemoteDesktopPerformanceConstants.TS_PERF_DISABLE_FULLWINDOWDRAG;

            if (!_sessionInfo.MenuAndWindowAnimation)
                advancedSettings.PerformanceFlags |=
                    RemoteDesktopPerformanceConstants.TS_PERF_DISABLE_MENUANIMATIONS;

            if (!_sessionInfo.VisualStyles)
                advancedSettings.PerformanceFlags |=
                    RemoteDesktopPerformanceConstants.TS_PERF_DISABLE_THEMING;
        }

        // Static settings
        advancedSettings.EnableWindowsKey = 1; // Enable window key
        advancedSettings.allowBackgroundInput = 1; // Background input to send keystrokes like ctrl+alt+del
    }

    private void FullScreen()
    {
        if (_closed || !IsConnected)
            return;

        RdpClient.FullScreen = true;
    }

    private void AdjustScreen(bool force = false)
    {
        try
        {
            // Check preconditions
            if (_closed)
                return;

            if (IsConnecting)
            {
                Log.Debug("AdjustScreen - RDP session is connecting... We can't adjust the screen, yet.");
                return;
            }

            if (!IsConnected)
            {
                Log.Debug("AdjustScreen - RDP session is not connected! We can't adjust the screen.");
                return;
            }

            var desktopSize = GetDesktopSize();

            Log.Debug($"AdjustScreen - Desktop size: {desktopSize.Width}x{desktopSize.Height}");

            // Check if we need to adjust the screen (always on DPI changes or manual)
            if (force == false)
            {
                var needUpdate = false;

                var windowsFormsHostSize = GetWindowsFormsHostSize(desktopSize.Width, desktopSize.Height);

                Log.Debug($"AdjustScreen - WindowsFormsHost size: {windowsFormsHostSize.Item1}x{windowsFormsHostSize.Item2}");

                if (!(Math.Abs(WindowsFormsHostMaxWidth - windowsFormsHostSize.Item1) < double.Epsilon) ||
                    !(Math.Abs(WindowsFormsHostMaxHeight - windowsFormsHostSize.Item2) < double.Epsilon))
                {
                    Log.Debug("AdjustScreen - WindowsFormsHost size is not adjusted!" +
                              $" Old size: {WindowsFormsHostMaxWidth}x{WindowsFormsHostMaxHeight}, new size: {windowsFormsHostSize.Item1}x{windowsFormsHostSize.Item2}");
                    needUpdate = true;
                }


                if (!(Math.Abs(RdpClient.Width - desktopSize.Width) < double.Epsilon) ||
                    !(Math.Abs(RdpClient.Height - desktopSize.Height) < double.Epsilon))
                {
                    Log.Debug("AdjustScreen - RDP control size is not adjusted!" +
                              $" Old size: {RdpClient.Width}x{RdpClient.Height}, new size: {desktopSize.Width}x{desktopSize.Height}");
                    needUpdate = true;
                }

                if (!(Math.Abs(RdpClient.DesktopWidth - desktopSize.Width) < double.Epsilon) ||
                    !(Math.Abs(RdpClient.DesktopHeight - desktopSize.Height) < double.Epsilon))
                {
                    Log.Debug("AdjustScreen - RDP session size is not adjusted!" +
                              $" Old size: {RdpClient.DesktopWidth}x{RdpClient.DesktopHeight}, new size: {desktopSize.Width}x{desktopSize.Height}");
                    needUpdate = true;
                }

                if (needUpdate)
                {
                    Log.Debug("AdjustScreen - Adjusting screen size...");
                }
                else
                {
                    Log.Debug("AdjustScreen - Screen size is already adjusted!");
                    return;
                }
            }
            else
            {
                Log.Debug("AdjustScreen - Screen size adjustment is forced...");
            }

            // Fix the size of the WindowsFormsHost and the RDP control
            FixWindowsFormsHostSize(desktopSize.Width, desktopSize.Height);

            try
            {
                // This may fail if the RDP session was connected recently
                var scaleFactor = GetDpiScaleFactor();

                RdpClient.UpdateSessionDisplaySettings((uint)desktopSize.Width, (uint)desktopSize.Height,
                    (uint)desktopSize.Width, (uint)desktopSize.Height, 0,
                    RemoteDesktopDisplay.GetDesktopScaleFactor(scaleFactor),
                    RemoteDesktopDisplay.GetDeviceScaleFactor(scaleFactor));
            }
            catch (Exception ex)
            {
                Log.Error("Error while updating the session display settings of the RDP control!", ex);
            }
        }
        catch (Exception e)
        {
            Log.Error("Could not adjust screen!", e);
        }
    }

    /// <summary>
    ///    Fix the size of the WindowsFormsHost and the RDP control after the size
    ///    or DPI of the control has changed.
    /// </summary>
    /// <param name="width">Width of the RDP session.</param>
    /// <param name="height">Height of the RDP session.</param>
    private void FixWindowsFormsHostSize(double width, double height)
    {
        var windowsFormsHostSize = GetWindowsFormsHostSize(width, height);

        // Set the max width and height for the WindowsFormsHost
        WindowsFormsHostMaxWidth = windowsFormsHostSize.Item1;
        WindowsFormsHostMaxHeight = windowsFormsHostSize.Item2;

        // Update the size of the RDP control
        RdpClient.Width = (int)width;
        RdpClient.Height = (int)height;
    }

    /// <summary>
    /// Get the size of the WindowsFormsHost based on the DPI scale factor.
    /// </summary>
    /// <param name="width">Target width of the RDP session.</param>
    /// <param name="height">Target height of the RDP session.</param>
    /// <returns>Scaled width and height of the WindowsFormsHost.</returns>
    private Tuple<double, double> GetWindowsFormsHostSize(double width, double height)
    {
        var scaleFactor = GetDpiScaleFactor();

        var widthScaled = width / scaleFactor * 100;
        var heightScaled = height / scaleFactor * 100;

        widthScaled = Math.Ceiling(widthScaled / 2) * 2;
        heightScaled = Math.Ceiling(heightScaled / 2) * 2;

        return new Tuple<double, double>(widthScaled, heightScaled);
    }

    /// <summary>
    /// Send a keystroke to the remote session.
    /// </summary>
    /// <param name="keystroke">Keystroke to send.</param>
    private void SendKey(Keystroke keystroke)
    {
        if (_closed || !IsConnected)
            return;

        var ocx = (IMsRdpClientNonScriptable)RdpClient.GetOcx();

        var info = RemoteDesktop.GetKeystroke(keystroke);

        RdpClient.Focus();

        ocx?.SendKeys(info.KeyData.Length, info.ArrayKeyUp, info.KeyData);
    }

    /// <summary>
    /// Toggle view-only mode on or off.
    /// </summary>
    private void ToggleViewOnly()
    {
        SetViewOnly(!IsViewOnly);
    }

    /// <summary>
    /// Enable or disable view-only mode, which blocks keyboard and mouse input to the
    /// remote session while the screen keeps updating.
    /// </summary>
    /// <param name="viewOnly">Whether view-only mode should be enabled.</param>
    private void SetViewOnly(bool viewOnly)
    {
        if (_closed)
            return;

        IsViewOnly = viewOnly;

        ApplyViewOnly();
    }

    /// <summary>
    /// Apply the current <see cref="IsViewOnly" /> state to the RDP control. Called when the
    /// mode is toggled and after each (re)connect so the state survives a reconnect.
    /// </summary>
    private void ApplyViewOnly()
    {
        // Disabling the control (EnableWindow) blocks the mouse, but the inner RDP input
        // window keeps the keyboard focus it already had, so keystrokes still get through.
        RdpClient.Enabled = !IsViewOnly;

        if (IsViewOnly)
        {
            // Pull keyboard focus away from the RDP session. A disabled control is not a tab
            // stop and can't be clicked, so the focus cannot return until view-only is off.
            Focusable = true;
            Keyboard.ClearFocus();
            Focus();
        }
        else
        {
            // Hand input back to the session and restore the control's default focus
            // behavior (UserControl is not focusable by default), so toggling view-only
            // off leaves no lingering focus side effects.
            RdpClient.Focus();
            Focusable = false;
        }
    }

    /// <summary>
    /// Disconnect the RDP session or cancel connecting.
    /// </summary>
    private void Disconnect()
    {
        if (_closed || (!IsConnected && !IsConnecting))
            return;

        try
        {
            RdpClient.Disconnect();
        }
        catch (Exception ex)
        {
            Log.Error("Could not disconnect the RDP session!", ex);

            // Nothing to cancel, don't wait for the event
            IsConnecting = false;
        }
    }

    /// <summary>
    /// Close the tab.
    /// </summary>
    public void CloseTab()
    {
        // Prevent multiple calls
        if (_closed)
            return;

        _closed = true;

        _adjustScreenTimer.Stop();

        // Detach the events, nothing may touch the released client
        Dispatcher.ShutdownStarted -= Dispatcher_ShutdownStarted;
        RdpHost.DpiChanged -= WindowsFormsHost_DpiChanged;
        RdpClient.OnConnected -= RdpClient_OnConnected;
        RdpClient.OnLoginComplete -= RdpClient_OnLoginComplete;
        RdpClient.OnDisconnected -= RdpClient_OnDisconnected;

        // Disconnect the session, also while it is connecting (otherwise it could log on without a tab)
        try
        {
            if (IsConnected || IsConnecting)
                RdpClient.Disconnect();
        }
        catch (Exception ex)
        {
            Log.Warn("Could not disconnect the RDP session!", ex);
        }

        IsConnected = false;
        IsConnecting = false;

        // Release the RDP client (and its memory)
        WindowsFormsHostHelper.Release(RdpHost);

        ConfigurationManager.Current.RemoteDesktopTabCount--;
    }

    /// <summary>
    ///     Get disconnect reason by code.
    ///     Docs:
    ///     https://social.technet.microsoft.com/wiki/contents/articles/37870.remote-desktop-client-troubleshooting-disconnect-codes-and-reasons.aspx
    /// </summary>
    /// <param name="reason">Disconnect code</param>
    /// <returns>Disconnect message</returns>
    private static string GetDisconnectReason(int reason)
    {
        return reason switch
        {
            0 => Strings.RemoteDesktopDisconnectReason_NoInfo,
            1 => Strings.RemoteDesktopDisconnectReason_LocalNotError,
            2 => Strings.RemoteDesktopDisconnectReason_RemoteByUser,
            3 => Strings.RemoteDesktopDisconnectReason_ByServer,
            4 => Strings.RemoteDesktopDisconnectReason_TotalLoginTimeLimitReached,
            260 => Strings.RemoteDesktopDisconnectReason_DNSLookupFailed,
            262 => Strings.RemoteDesktopDisconnectReason_OutOfMemory,
            264 => Strings.RemoteDesktopDisconnectReason_ConnectionTimedOut,
            516 => Strings.RemoteDesktopDisconnectReason_SocketConnectFailed,
            518 => Strings.RemoteDesktopDisconnectReason_OutOfMemory2,
            520 => Strings.RemoteDesktopDisconnectReason_HostNotFound,
            772 => Strings.RemoteDesktopDisconnectReason_WinsockSendFailed,
            774 => Strings.RemoteDesktopDisconnectReason_OutOfMemory3,
            776 => Strings.RemoteDesktopDisconnectReason_InvalidIPAddr,
            1028 => Strings.RemoteDesktopDisconnectReason_SocketRecvFailed,
            1030 => Strings.RemoteDesktopDisconnectReason_InvalidSecurityData,
            1032 => Strings.RemoteDesktopDisconnectReason_InternalError,
            1286 => Strings.RemoteDesktopDisconnectReason_InvalidEncryption,
            1288 => Strings.RemoteDesktopDisconnectReason_DNSLookupFailed2,
            1540 => Strings.RemoteDesktopDisconnectReason_GetHostByNameFailed,
            1542 => Strings.RemoteDesktopDisconnectReason_InvalidServerSecurityInfo,
            1544 => Strings.RemoteDesktopDisconnectReason_TimerError,
            1796 => Strings.RemoteDesktopDisconnectReason_TimeoutOccurred,
            1798 => Strings.RemoteDesktopDisconnectReason_ServerCertificateUnpackErr,
            2052 => Strings.RemoteDesktopDisconnectReason_InvalidIP,
            2055 => Strings.RemoteDesktopDisconnectReason_SslErrLogonFailure,
            2056 => Strings.RemoteDesktopDisconnectReason_LicensingFailed,
            2308 => Strings.RemoteDesktopDisconnectReason_AtClientWinsockFDCLOSE,
            2310 => Strings.RemoteDesktopDisconnectReason_InternalSecurityError,
            2312 => Strings.RemoteDesktopDisconnectReason_LicensingTimeout,
            2566 => Strings.RemoteDesktopDisconnectReason_InternalSecurityError2,
            2567 => Strings.RemoteDesktopDisconnectReason_SslErrNoSuchUser,
            2822 => Strings.RemoteDesktopDisconnectReason_EncryptionError,
            2823 => Strings.RemoteDesktopDisconnectReason_SslErrAccountDisabled,
            3078 => Strings.RemoteDesktopDisconnectReason_DecryptionError,
            3079 => Strings.RemoteDesktopDisconnectReason_SslErrAccountRestriction,
            3080 => Strings.RemoteDesktopDisconnectReason_ClientDecompressionError,
            3335 => Strings.RemoteDesktopDisconnectReason_SslErrAccountLockedOut,
            3591 => Strings.RemoteDesktopDisconnectReason_SslErrAccountExpired,
            3847 => Strings.RemoteDesktopDisconnectReason_SslErrPasswordExpired,
            4360 => Strings.RemoteDesktopDisconnectReason_UnableToReconnectToRemoteSession,
            4615 => Strings.RemoteDesktopDisconnectReason_SslErrPasswordMustChange,
            5639 => Strings.RemoteDesktopDisconnectReason_SslErrDelegationPolicy,
            5895 => Strings.RemoteDesktopDisconnectReason_SslErrPolicyNTLMOnly,
            6151 => Strings.RemoteDesktopDisconnectReason_SslErrNoAuthenticatingAuthority,
            6919 => Strings.RemoteDesktopDisconnectReason_SslErrCertExpired,
            7175 => Strings.RemoteDesktopDisconnectReason_SslErrSmartcardWrongPIN,
            8455 => Strings.RemoteDesktopDisconnectReason_SslErrFreshCredRequiredByServer,
            8711 => Strings.RemoteDesktopDisconnectReason_SslErrSmartcardCardBlocked,
            50331651 => Strings.RemoteDesktopDisconnectReason_50331651,
            50331653 => Strings.RemoteDesktopDisconnectReason_50331653,
            50331654 => Strings.RemoteDesktopDisconnectReason_50331654,
            50331655 => Strings.RemoteDesktopDisconnectReason_50331655,
            50331657 => Strings.RemoteDesktopDisconnectReason_50331657,
            50331658 => Strings.RemoteDesktopDisconnectReason_50331658,
            50331660 => Strings.RemoteDesktopDisconnectReason_50331660,
            50331661 => Strings.RemoteDesktopDisconnectReason_50331661,
            50331663 => Strings.RemoteDesktopDisconnectReason_50331663,
            50331672 => Strings.RemoteDesktopDisconnectReason_50331672,
            50331673 => Strings.RemoteDesktopDisconnectReason_50331673,
            50331675 => Strings.RemoteDesktopDisconnectReason_50331675,
            50331676 => Strings.RemoteDesktopDisconnectReason_50331676,
            50331679 => Strings.RemoteDesktopDisconnectReason_50331679,
            50331680 => Strings.RemoteDesktopDisconnectReason_50331680,
            50331682 => Strings.RemoteDesktopDisconnectReason_50331682,
            50331683 => Strings.RemoteDesktopDisconnectReason_50331683,
            50331684 => Strings.RemoteDesktopDisconnectReason_50331684,
            50331685 => Strings.RemoteDesktopDisconnectReason_50331685,
            50331688 => Strings.RemoteDesktopDisconnectReason_50331688,
            50331689 => Strings.RemoteDesktopDisconnectReason_50331689,
            50331690 => Strings.RemoteDesktopDisconnectReason_50331690,
            50331691 => Strings.RemoteDesktopDisconnectReason_50331691,
            50331692 => Strings.RemoteDesktopDisconnectReason_50331692,
            50331700 => Strings.RemoteDesktopDisconnectReason_50331700,
            50331701 => Strings.RemoteDesktopDisconnectReason_50331701,
            50331703 => Strings.RemoteDesktopDisconnectReason_50331703,
            50331704 => Strings.RemoteDesktopDisconnectReason_50331704,
            50331705 => Strings.RemoteDesktopDisconnectReason_50331705,
            50331707 => Strings.RemoteDesktopDisconnectReason_50331707,
            50331713 => Strings.RemoteDesktopDisconnectReason_50331713,
            _ => "Disconnect reason code " + reason + " not found in resources!" + Environment.NewLine +
                 "(Please report this on GitHub issues)"
        };
    }

    /// <summary>
    /// Get the current DPI scale factor like 100, 125, 150, 175, 200, 225, etc.
    /// </summary>
    /// <returns>Returns the DPI scale factor.</returns>
    private int GetDpiScaleFactor()
    {
        return RemoteDesktopDisplay.GetScaleFactor(System.Windows.Media.VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }

    /// <summary>
    /// Adjust the screen automatically (if enabled) as soon as the size doesn't change anymore.
    /// </summary>
    private void AdjustScreenDelayed()
    {
        if (_closed || !_sessionInfo.AdjustScreenAutomatically)
            return;

        _adjustScreenTimer.Stop();
        _adjustScreenTimer.Start();
    }
    #endregion

    #region Events

    private void RdpClient_OnConnected(object sender, EventArgs e)
    {
        IsConnected = true;
        IsConnecting = false;

        // (Re)apply view-only mode if it is active for this session.
        if (IsViewOnly)
            ApplyViewOnly();
    }

    private void RdpClient_OnDisconnected(object sender, IMsTscAxEvents_OnDisconnectedEvent e)
    {
        IsConnected = false;
        IsConnecting = false;

        DisconnectReason = GetDisconnectReason(e.discReason);
    }

    private void RdpClient_OnLoginComplete(object sender, EventArgs e)
    {
        // The size may have changed while connecting
        AdjustScreenDelayed();
    }

    private void RdpGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Window, splitter or profile panel resized, or a tab selected that was hidden in the meantime
        AdjustScreenDelayed();
    }

    private void AdjustScreenTimer_Tick(object sender, EventArgs e)
    {
        _adjustScreenTimer.Stop();

        AdjustScreen();
    }

    private async void WindowsFormsHost_DpiChanged(object sender, DpiChangedEventArgs e)
    {
        // Wait for the control to be drawn
        await Task.Delay(250);

        AdjustScreen(force: true);
    }
    #endregion
}
