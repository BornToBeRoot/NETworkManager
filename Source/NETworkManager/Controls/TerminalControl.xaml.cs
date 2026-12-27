// Contains code from: https://stackoverflow.com/questions/5028598/hosting-external-app-in-wpf-window

using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using log4net;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Terminal;
using NETworkManager.Profiles;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using TerminalProfile = NETworkManager.Profiles.Application.Terminal;

namespace NETworkManager.Controls;

public partial class TerminalControl : UserControlBase, IDragablzTabItem, IEmbeddedWindow
{
    #region Events

    private void WindowGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        ResizeEmbeddedWindow();
    }

    private void WindowsFormsHost_DpiChanged(object sender, DpiChangedEventArgs e)
    {
        ResizeEmbeddedWindow();

        if (!IsConnected)
            return;

        // Rescale the console font of the embedded conhost process so it remains the same physical size when the DPI changes.
        NativeMethods.TryRescaleConsoleFont(
            (uint)_process.Id,
            e.NewDpi.PixelsPerInchX / e.OldDpi.PixelsPerInchX);
    }

    #endregion

    #region Variables

    private static readonly ILog Log = LogManager.GetLogger(typeof(TerminalControl));

    private bool _initialized;
    private bool _closed;

    private readonly Guid _tabId;
    private readonly ProfileInfo _profile;
    private TerminalSessionInfo _sessionInfo;

    private Process _process;
    private IntPtr _appWin;

    public bool IsConnected
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();

            // Changed by the process, not by an input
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

            // Changed by the process, not by an input
            CommandManager.InvalidateRequerySuggested();
        }
    }

    /// <summary>
    ///     Host of the remote console or name of the console.
    /// </summary>
    public string SessionName => _sessionInfo.EnableRemoteConsole ? _sessionInfo.Host : _sessionInfo.ConsoleName;

    /// <summary>
    ///     Level of the <see cref="DisconnectReason" />: an error or ended by the user.
    /// </summary>
    public StatusLevel DisconnectReasonLevel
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

    #endregion

    #region Constructor, load

    public TerminalControl(Guid tabId, TerminalSessionInfo sessionInfo, ProfileInfo profile = null)
    {
        _tabId = tabId;
        _sessionInfo = sessionInfo;
        _profile = profile;

        InitializeComponent();
        DataContext = this;

        ConfigurationManager.Current.TerminalTabCount++;

        Dispatcher.ShutdownStarted += Dispatcher_ShutdownStarted;
    }

    private void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        // Connect after the control is drawn and only on the first init
        if (_initialized || _closed)
            return;

        // Fix 1: The control is not visible by default, thus height and width is not set. If the values are not set, the size does not scale properly
        // Fix 2: Somehow the initial size need to be 20px smaller than the actual size after using Dragablz (https://github.com/BornToBeRoot/NETworkManager/pull/2678)
        // Fix 3: The size needs to be scaled by the DPI, otherwise the embedded window is too small on high DPI screens (https://github.com/BornToBeRoot/NETworkManager/pull/3352)
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
        WindowHost.Height = (int)((ActualHeight - 20) * dpi.DpiScaleY);
        WindowHost.Width = (int)((ActualWidth - 20) * dpi.DpiScaleX);

        _ = Connect();

        _initialized = true;
    }

    private void Dispatcher_ShutdownStarted(object sender, EventArgs e)
    {
        CloseTab();
    }

    #endregion

    #region ICommands & Actions

    // Used by the buttons of the control and the context menu of the tab (TerminalTabContextMenu)

    public ICommand ReconnectCommand => new RelayCommand(_ => Reconnect(), _ => !IsConnecting);

    public ICommand DisconnectCommand => new RelayCommand(_ => Disconnect(), _ => IsConnected || IsConnecting);

    public ICommand ResizeWindowCommand => new RelayCommand(_ => ResizeEmbeddedWindow(), _ => IsConnected);

    #endregion

    #region Methods

    private async Task Connect()
    {
        if (_closed || IsConnecting || IsConnected)
            return;

        UpdateConsole();

        // The console of the profile or group doesn't exist in the settings (never start another one instead)
        if (_sessionInfo.Console == null)
        {
            SetDisconnected(string.Format(Strings.ConsoleXIsNotConfiguredMessage, _sessionInfo.ConsoleName),
                StatusLevel.Error);

            return;
        }

        IsConnecting = true;

        Process process = null;

        try
        {
            var info = Terminal.CreateStartInfo(_sessionInfo);

            // Windows Terminal as default terminal doesn't take over a console that is started minimized (it couldn't be
            // embedded). The window is maximized after it is embedded.
            info.WindowStyle = ProcessWindowStyle.Minimized;

            process = Process.Start(info) ?? throw new InvalidOperationException(Strings.ConsoleWindowNotFoundMessage);

            _process = process;

            process.Exited += Process_Exited;
            process.EnableRaisingEvents = true;

            var appWin = await WaitForWindow(process);

            // Closed, disconnected or ended in the meantime
            if (_process != process)
                return;

            if (appWin == IntPtr.Zero)
            {
                var hasEnded = process.HasExited;

                EndProcess();
                SetDisconnected(hasEnded ? Strings.ConsoleProcessHasEnded : Strings.ConsoleWindowNotFoundMessage,
                    StatusLevel.Error);

                return;
            }

            _appWin = appWin;

            // Capture DPI before embedding to correct font scaling afterwards
            var initialWindowDpi = NativeMethods.GetDpiForWindow(_appWin);

            NativeMethods.SetParent(_appWin, WindowHost.Handle);

            // Show window before set style and resize
            NativeMethods.ShowWindow(_appWin, NativeMethods.WindowShowStyle.Maximize);

            // Remove border etc.
            long style = (int)NativeMethods.GetWindowLong(_appWin, NativeMethods.GWL_STYLE);
            style &= ~(NativeMethods.WS_CAPTION | NativeMethods.WS_POPUP | NativeMethods.WS_THICKFRAME);
            NativeMethods.SetWindowLongPtr(_appWin, NativeMethods.GWL_STYLE, new IntPtr(style));

            IsConnected = true;
            IsConnecting = false;

            // Resize after short delay — not applied immediately
            await Task.Delay(250);

            if (_process != process)
                return;

            ResizeEmbeddedWindow();

            // Correct font if conhost started at a different DPI than our panel
            var currentPanelDpi = NativeMethods.GetDpiForWindow(WindowHost.Handle);

            if (initialWindowDpi != currentPanelDpi)
                NativeMethods.TryRescaleConsoleFont((uint)process.Id, (double)currentPanelDpi / initialWindowDpi);

            FocusNewSession();
        }
        catch (Exception ex)
        {
            // Closed, disconnected or ended in the meantime
            if (process != null && _process != process)
                return;

            Log.Error($"Could not start the console \"{_sessionInfo.ConsoleName}\"!", ex);

            EndProcess();
            SetDisconnected(ex.Message, StatusLevel.Error);
        }
    }

    /// <summary>
    ///     Applies changes since the last connect, so a reconnect works after the user fixed the console.
    /// </summary>
    private void UpdateConsole()
    {
        var profile = ProfileManager.GetCurrentProfile(_profile);

        // Not if the profile was deleted or another profile file is loaded (it can have a group with the same name)
        if (profile != null && ProfileManager.FindGroup(profile)?.Profiles.Contains(profile) == true)
        {
            // Added in the settings, or another one selected in the profile or group. The other values of the session
            // depend on the console.
            _sessionInfo = TerminalProfile.CreateSessionInfo(profile);

            // The profile can be renamed
            DragablzTabItem.SetTabHeader(_tabId, profile.Name);
        }
        else if (_sessionInfo.Console != null)
        {
            // Edited in the settings, e.g. another path
            _sessionInfo.Console =
                ConsoleManager.GetCurrent(SettingsManager.Current.Terminal_Consoles, _sessionInfo.Console);
            _sessionInfo.ConsoleName = _sessionInfo.Console.Name;
        }

        OnPropertyChanged(nameof(SessionName));
    }

    /// <summary>
    ///     Waits for the window of the console (up to 10 seconds).
    /// </summary>
    /// <returns>Handle of the window, <see cref="IntPtr.Zero" /> if there is none.</returns>
    private async Task<IntPtr> WaitForWindow(Process process)
    {
        for (var i = 0; i < 100 && _process == process; i++)
        {
            process.Refresh();

            if (process.HasExited)
                break;

            if (process.MainWindowHandle != IntPtr.Zero)
                return process.MainWindowHandle;

            await Task.Delay(100);
        }

        return IntPtr.Zero;
    }

    private void SetDisconnected(string reason, StatusLevel level)
    {
        DisconnectReason = reason;
        DisconnectReasonLevel = level;
        IsConnected = false;
        IsConnecting = false;
    }

    private void Process_Exited(object sender, EventArgs e)
    {
        // Raised by a thread of the thread pool
        Dispatcher.BeginInvoke(() =>
        {
            // Not the process of a previous connection
            if (_process == null || _process != sender)
                return;

            // Ended before the window was found, e.g. wrong arguments
            var level = IsConnecting ? StatusLevel.Error : StatusLevel.None;

            EndProcess();
            SetDisconnected(Strings.ConsoleProcessHasEnded, level);

            // After the command is enabled again (requery with the priority Background)
            if (CanTakeFocus())
                Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, () => ButtonReconnect.Focus());
        });
    }

    /// <summary>
    ///     Checks if this tab is shown in the active window and the user doesn't type somewhere else (e.g. in the profile
    ///     search or a dialog).
    /// </summary>
    private bool CanTakeFocus()
    {
        return !_closed && IsVisible && Window.GetWindow(this) is { IsActive: true } &&
               !ConfigurationManager.IsDialogOpen && !DialogHelper.IsAnyDialogOpen() &&
               Keyboard.FocusedElement is not TextBoxBase;
    }

    /// <summary>
    ///     Focuses the console after it was started (a minimized window doesn't take the focus itself).
    /// </summary>
    private void FocusNewSession()
    {
        if (CanTakeFocus())
            FocusEmbeddedWindow();
    }

    public void FocusEmbeddedWindow()
    {
        // Screenshot mode: don't take the focus (foreground) from the screenshot tool
        if (ScreenshotData.IsEnabled)
            return;

        if (IsConnected)
            NativeMethods.SetForegroundWindow(_appWin);
    }

    public void ResizeEmbeddedWindow()
    {
        if (IsConnected)
            NativeMethods.SetWindowPos(_appWin, IntPtr.Zero, 0, 0, WindowHost.ClientSize.Width,
                WindowHost.ClientSize.Height, NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
    }

    /// <summary>
    ///     Ends the process of the session, also while it is connecting. The window is closed, which ends all programs that
    ///     run in the console (e.g. WSL), but no windows that were opened from it (e.g. an editor).
    /// </summary>
    private void EndProcess()
    {
        var process = _process;
        var appWin = _appWin;

        _process = null;
        _appWin = IntPtr.Zero;

        if (process == null)
            return;

        process.Exited -= Process_Exited;

        try
        {
            if (process.HasExited)
            {
                process.Dispose();

                return;
            }

            if (appWin == IntPtr.Zero)
            {
                process.Kill();
                process.Dispose();

                return;
            }

            // Not a child of the tab any more, which is released
            NativeMethods.ShowWindow(appWin, NativeMethods.WindowShowStyle.Hide);
            NativeMethods.SetParent(appWin, IntPtr.Zero);
            NativeMethods.PostMessage(appWin, (uint)NativeMethods.WM.CLOSE, IntPtr.Zero, IntPtr.Zero);

            _ = KillIfStillRunning(process);
        }
        catch (Exception ex)
        {
            Log.Warn("Could not end the process of the console!", ex);
        }
    }

    private static async Task KillIfStillRunning(Process process)
    {
        try
        {
            using var cancellationTokenSource = new CancellationTokenSource(TimeSpan.FromSeconds(5));

            await process.WaitForExitAsync(cancellationTokenSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill();
            }
            catch (Exception ex)
            {
                Log.Warn("Could not end the process of the console!", ex);
            }
        }
        finally
        {
            process.Dispose();
        }
    }

    /// <summary>
    ///     Ends the session or cancels connecting.
    /// </summary>
    private void Disconnect()
    {
        if (_closed || (!IsConnected && !IsConnecting))
            return;

        EndProcess();
        SetDisconnected(null, StatusLevel.None);
    }

    private void Reconnect()
    {
        Disconnect();

        _ = Connect();
    }

    public void CloseTab()
    {
        // Prevent multiple calls
        if (_closed)
            return;

        _closed = true;

        // Detach the events, nothing may touch the released host
        Dispatcher.ShutdownStarted -= Dispatcher_ShutdownStarted;
        TerminalHost.DpiChanged -= WindowsFormsHost_DpiChanged;

        EndProcess();

        IsConnected = false;
        IsConnecting = false;

        // Release the embedded window (and its memory)
        WindowsFormsHostHelper.Release(TerminalHost);

        ConfigurationManager.Current.TerminalTabCount--;
    }

    #endregion
}
