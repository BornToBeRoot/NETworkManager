using Dragablz;
using log4net;
using MahApps.Metro.Controls;
using NETworkManager.Appearance;
using NETworkManager.Controls;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Terminal;
using NETworkManager.Navigation;
using NETworkManager.Profiles;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using TerminalProfile = NETworkManager.Profiles.Application.Terminal;

namespace NETworkManager.ViewModels;

public class TerminalHostViewModel : ProfileHostViewModelBase
{
    #region Variables
    private static readonly ILog Log = LogManager.GetLogger(typeof(TerminalHostViewModel));

    public IInterTabClient InterTabClient { get; }

    public string InterTabPartition
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ObservableCollection<DragablzTabItem> TabItems { get; }

    /// <summary>
    /// Gets a value indicating whether at least one console is configured.
    /// </summary>
    public bool HasConsoles
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int SelectedTabIndex
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    private bool _textBoxSearchIsFocused;

    /// <summary>
    /// Gets or sets a value indicating whether the profile context menu is open. Bound to
    /// <see cref="Controls.ProfileExpanderPanel.ProfileContextMenuIsOpen"/> so <see cref="FocusEmbeddedWindow"/>
    /// can avoid stealing focus while it is open.
    /// </summary>
    public bool ProfileContextMenuIsOpen
    {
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

    #region Constructor, load settings

    public TerminalHostViewModel()
    {
        // None was found on the first start: PowerShell can be installed since then
        if (SettingsManager.Current.Terminal_Consoles.Count == 0)
            foreach (var console in ConsoleManager.CreateInitialList(ConsoleManager.Detect()))
                SettingsManager.Current.Terminal_Consoles.Add(console);

        CheckConsoles();

        WriteDefaultProfilesToRegistry();

        InterTabClient = new DragablzInterTabClient(ApplicationName.Terminal);
        InterTabPartition = nameof(ApplicationName.Terminal);

        TabItems = [];

        InitializeProfileHost();

        SettingsManager.Current.PropertyChanged += SettingsManager_PropertyChanged;
        SettingsManager.Current.Terminal_Consoles.CollectionChanged += (_, _) =>
        {
            CheckConsoles();
            WriteDefaultProfilesToRegistry();
        };

        // Colors of the theme (also custom themes): the console blends into the application
        AppearanceManager.ConsoleColorsChanged += (_, _) => WriteDefaultProfilesToRegistry();
    }

    #endregion

    #region Profile host

    protected override ApplicationName ApplicationName => ApplicationName.Terminal;

    /// <summary>
    /// Also mirrors the popup state into <see cref="ConfigurationManager"/> so the main window can suppress
    /// global focus-stealing behavior (e.g. re-focusing the embedded terminal) while the filter popup is open.
    /// </summary>
    public new ICommand OpenProfileFilterCommand => new RelayCommand(_ => OpenProfileFilterAction());

    private void OpenProfileFilterAction()
    {
        ConfigurationManager.Current.IsProfileFilterPopupOpen = true;

        ProfileFilterIsOpen = true;
    }

    /// <summary>
    /// Called when the tag-filter popup closes (including an implicit close, e.g. clicking away), to keep
    /// <see cref="ConfigurationManager.Current"/> in sync.
    /// </summary>
    public ICommand ProfileFilterPopupClosedCommand => new RelayCommand(_ => OnProfileFilterClosed());

    public void OnProfileFilterClosed()
    {
        ConfigurationManager.Current.IsProfileFilterPopupOpen = false;
    }

    public override void OnProfileManagerDialogOpen()
    {
        ConfigurationManager.OnDialogOpen();
    }

    public override void OnProfileManagerDialogClose()
    {
        ConfigurationManager.OnDialogClose();
    }

    #endregion

    #region ICommand & Actions

    public ItemActionCallback CloseItemCommand => CloseItemAction;

    private void CloseItemAction(ItemActionCallbackArgs<TabablzControl> args)
    {
        ((args.DragablzItem.Content as DragablzTabItem)?.View as IDragablzTabItem)?.CloseTab();
    }

    private bool Connect_CanExecute(object obj)
    {
        return !DialogHelper.IsAnyDialogOpen() && HasConsoles;
    }

    public ICommand ConnectCommand => new RelayCommand(_ => ConnectAction(), Connect_CanExecute);

    private void ConnectAction()
    {
        _ = Connect();
    }

    public ICommand ConnectProfileCommand => new RelayCommand(_ => ConnectProfileAction(), ConnectProfile_CanExecute);

    private bool ConnectProfile_CanExecute(object obj)
    {
        return !IsProfileSearching && SelectedProfile != null;
    }

    private void ConnectProfileAction()
    {
        ConnectProfile(SelectedProfile);
    }

    public ICommand ConnectProfileExternalCommand =>
        new RelayCommand(_ => ConnectProfileExternalAction(), ConnectProfile_CanExecute);

    private async void ConnectProfileExternalAction()
    {
        try
        {
            var sessionInfo = TerminalProfile.CreateSessionInfo(SelectedProfile);

            if (sessionInfo.Console == null)
                throw new InvalidOperationException(string.Format(Strings.ConsoleXIsNotConfiguredMessage,
                    sessionInfo.ConsoleName));

            Process.Start(Terminal.CreateStartInfo(sessionInfo))?.Dispose();
        }
        catch (Exception ex)
        {
            await ShowError(ex.Message);
        }
    }

    public ICommand TextBoxSearchGotFocusCommand
    {
        get { return new RelayCommand(_ => _textBoxSearchIsFocused = true); }
    }

    public ICommand TextBoxSearchLostFocusCommand
    {
        get { return new RelayCommand(_ => _textBoxSearchIsFocused = false); }
    }

    public ICommand ClearSearchCommand => new RelayCommand(_ => ClearSearchAction());

    private void ClearSearchAction()
    {
        ProfileSearch = string.Empty;
    }

    public ICommand OpenSettingsCommand => new RelayCommand(_ => OpenSettingsAction());

    private static void OpenSettingsAction()
    {
        NavigationManager.OpenSettings();
    }

    #endregion

    #region Methods

    private void CheckConsoles()
    {
        HasConsoles = SettingsManager.Current.Terminal_Consoles.Count > 0;

        if (!HasConsoles)
            Log.Warn("No console found. Install PowerShell or add a console in the settings.");
    }

    private static async Task ShowError(string message)
    {
        ConfigurationManager.OnDialogOpen();

        await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, message,
            ChildWindowIcon.Error);

        ConfigurationManager.OnDialogClose();
    }

    private Task Connect(string host = null, ConsoleInfo console = null)
    {
        // A host needs PowerShell, never start a local console instead
        if (!string.IsNullOrEmpty(host) &&
            ConsoleManager.GetDefault(SettingsManager.Current.Terminal_Consoles, true) == null)
            return ShowError(string.Format(Strings.ConsoleXIsNotConfiguredMessage, "PowerShell"));

        var childWindow = new TerminalConnectChildWindow();

        var childWindowViewModel = new TerminalConnectViewModel(instance =>
        {
            childWindow.IsOpen = false;

            ConfigurationManager.OnDialogClose();

            // Create profile info
            var sessionInfo = new TerminalSessionInfo
            {
                Console = instance.Console,
                ConsoleName = instance.Console.Name,
                EnableRemoteConsole = instance.UseRemoteConsole,
                Host = instance.Host,
                Command = instance.Command,
                AdditionalCommandLine = PlaceholderHelper.Resolve(instance.AdditionalCommandLine,
                    (PlaceholderHelper.Host, instance.UseRemoteConsole ? instance.Host : null)),
                ExecutionPolicy = instance.ExecutionPolicy
            };

            // Add to history
            // Note: The history can only be updated after the values have been read.
            //       Otherwise, in some cases, incorrect values are taken over.
            if (instance.UseRemoteConsole)
                ListHelper.Modify(SettingsManager.Current.Terminal_HostHistory, instance.Host,
                    SettingsManager.Current.General_HistoryListEntries);

            Connect(sessionInfo);
        }, _ =>
        {
            childWindow.IsOpen = false;

            ConfigurationManager.OnDialogClose();
        }, host, console);

        childWindow.Title = Strings.Connect;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.OnDialogOpen();

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    /// <summary>
    ///     Connects to the profile.
    /// </summary>
    /// <param name="profileInfo">Profile to connect to.</param>
    public void ConnectProfile(ProfileInfo profileInfo)
    {
        Connect(TerminalProfile.CreateSessionInfo(profileInfo), profileInfo);
    }

    private void Connect(TerminalSessionInfo sessionInfo, ProfileInfo profileInfo = null)
    {
        var tabId = Guid.NewGuid();

        TabItems.Add(new DragablzTabItem(
            profileInfo?.Name ?? (sessionInfo.EnableRemoteConsole ? sessionInfo.Host : sessionInfo.ConsoleName),
            new TerminalControl(tabId, sessionInfo, profileInfo), tabId));

        // Select the added tab
        SelectedTabIndex = TabItems.Count - 1;

        // After the tab is shown, a dialog (run command) can still be open above it
        Application.Current.Dispatcher.BeginInvoke(ConfigurationManager.OnTabOpened, DispatcherPriority.ContextIdle);
    }

    /// <summary>
    ///     Opens the connect dialog for a host, or starts a local console without a host.
    /// </summary>
    /// <param name="host">Host of the remote console.</param>
    /// <param name="consoleName">Name of the console, <c>null</c> for the default.</param>
    public void Open(string host, string consoleName)
    {
        // The view shows how to add one
        if (!HasConsoles)
            return;

        var console = ConsoleManager.Find(SettingsManager.Current.Terminal_Consoles, Guid.Empty, consoleName);

        if (!string.IsNullOrEmpty(host))
            _ = Connect(host, console);
        else if (console != null)
            Connect(TerminalProfile.CreateSessionInfo(console));
    }

    public void FocusEmbeddedWindow()
    {
        /* Don't continue if
           - Search TextBox is focused
           - Header ContextMenu is opened
           - Profile ContextMenu is opened
        */
        if (_textBoxSearchIsFocused || ConfigurationManager.Current.IsTerminalTabContextMenuOpen || ProfileContextMenuIsOpen)
            return;

        var window = Application.Current.Windows.OfType<Window>().FirstOrDefault(x => x.IsActive);

        if (window == null)
            return;

        DragablzTabItem.FocusSelectedEmbeddedWindow(window);
    }

    /// <summary>
    ///     Serializes the background writes of the profiles for the real paths of App Execution Aliases (see
    ///     <see cref="WriteDefaultProfilesToRegistry" />).
    /// </summary>
    private static readonly object AliasProfileWriteLock = new();

    /// <summary>
    ///     Console colors for the background write (see <see cref="WriteDefaultProfilesToRegistry" />): set on the UI
    ///     thread, read by the task as one reference (the color tuples could be read half written otherwise).
    /// </summary>
    private sealed record ConsoleColors((byte R, byte G, byte B) Background, (byte R, byte G, byte B) Foreground,
        (byte R, byte G, byte B) BoldForeground)
    {
        public void Write(string consolePath)
        {
            try
            {
                Terminal.WriteDefaultProfileToRegistry(Background, Foreground, BoldForeground, consolePath);
            }
            catch (Exception ex)
            {
                Log.Error($"Could not write the profile of the console \"{consolePath}\" to the registry.", ex);
            }
        }
    }

    private static volatile ConsoleColors _aliasProfileColors;

    /// <summary>
    ///     Writes the colors of the theme for all consoles in the list.
    /// </summary>
    private void WriteDefaultProfilesToRegistry()
    {
        if (!SettingsManager.Current.Appearance_TerminalModifyGlobalProfile || !HasConsoles)
            return;

        Log.Debug("Write profiles of the consoles to registry...");

        var colors = new ConsoleColors(AppearanceManager.ConsoleBackground, AppearanceManager.ConsoleForeground,
            AppearanceManager.ConsoleBoldForeground);

        List<string> consolePaths =
        [
            .. SettingsManager.Current.Terminal_Consoles.Select(ConsoleManager.GetFilePath)
                .Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase)
        ];

        // Synchronously (only a few registry values), so a session started right after has the current colors
        foreach (var consolePath in consolePaths)
            colors.Write(consolePath);

        List<string> aliasPaths = [.. consolePaths.Where(Terminal.IsAppExecutionAlias)];

        if (aliasPaths.Count == 0)
            return;

        // App Execution Alias (Microsoft Store): the alias is started once to resolve the real path, in the background.
        // One write at a time with the current colors, so the last write always has the latest values (e.g. after
        // several theme changes) - not the values of a task that was started earlier
        _aliasProfileColors = colors;

        Task.Run(() =>
        {
            lock (AliasProfileWriteLock)
            {
                foreach (var aliasPath in aliasPaths)
                {
                    var realPath = Terminal.ResolveAppExecutionAlias(aliasPath);

                    if (realPath != null)
                        _aliasProfileColors.Write(realPath);
                }
            }
        });
    }

    #endregion

    #region Event

    private void SettingsManager_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(SettingsInfo.Appearance_TerminalModifyGlobalProfile):
                WriteDefaultProfilesToRegistry();
                break;
        }
    }

    #endregion
}
