using Dragablz;
using MahApps.Metro.Controls;
using NETworkManager.Controls;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.RemoteDesktop;
using NETworkManager.Profiles;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;
using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using RemoteDesktop = NETworkManager.Profiles.Application.RemoteDesktop;

namespace NETworkManager.ViewModels;

public class RemoteDesktopHostViewModel : ProfileHostViewModelBase
{
    #region Variables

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

    #endregion

    #region Constructor

    public RemoteDesktopHostViewModel()
    {
        InterTabClient = new DragablzInterTabClient(ApplicationName.RemoteDesktop);
        InterTabPartition = nameof(ApplicationName.RemoteDesktop);

        TabItems = [];

        InitializeProfileHost();
    }

    #endregion

    #region Profile host

    protected override ApplicationName ApplicationName => ApplicationName.RemoteDesktop;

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

    public ICommand ConnectCommand => new RelayCommand(_ => ConnectAction(), _ => !DialogHelper.IsAnyDialogOpen());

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

    public ICommand ConnectProfileAsCommand => new RelayCommand(_ => ConnectProfileAsAction(),
        x => ConnectProfile_CanExecute(x) && !DialogHelper.IsAnyDialogOpen());

    private void ConnectProfileAsAction()
    {
        _ = ConnectProfileAs();
    }

    public ICommand ConnectProfileExternalCommand =>
        new RelayCommand(_ => ConnectProfileExternalAction(), ConnectProfile_CanExecute);

    private async void ConnectProfileExternalAction()
    {
        try
        {
            Process.Start(RemoteDesktopExternal.FileName,
                RemoteDesktopExternal.GetArguments(RemoteDesktop.CreateSessionInfo(SelectedProfile)));
        }
        catch (Exception ex)
        {
            ConfigurationManager.OnDialogOpen();

            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, ex.Message,
                ChildWindowIcon.Error);

            ConfigurationManager.OnDialogClose();
        }
    }

    public ItemActionCallback CloseItemCommand => CloseItemAction;

    private static void CloseItemAction(ItemActionCallbackArgs<TabablzControl> args)
    {
        ((args.DragablzItem.Content as DragablzTabItem)?.View as IDragablzTabItem)?.CloseTab();
    }

    #endregion

    #region Methods

    // Connect via Dialog
    private Task Connect(string host = null)
    {
        var childWindow = new RemoteDesktopConnectChildWindow();

        var childWindowViewModel = new RemoteDesktopConnectViewModel(instance =>
        {
            childWindow.IsOpen = false;

            ConfigurationManager.OnDialogClose();

            // Create new session info with default settings
            var sessionInfo = RemoteDesktop.CreateSessionInfo();

            // The input is validated by the UI
            if (!RemoteDesktopHost.TryParse(instance.Host, out var hostname, out var port))
                return;

            sessionInfo.Hostname = hostname;

            if (port.HasValue)
                sessionInfo.Port = port.Value;

            if (instance.UseCredentials)
            {
                sessionInfo.UseCredentials = true;

                sessionInfo.Username = instance.Username;
                sessionInfo.Domain = instance.Domain;
                sessionInfo.Password = instance.Password;
            }

            sessionInfo.AdminSession = instance.AdminSession;
            sessionInfo.ViewOnly = instance.ViewOnly;

            // Add to history
            // Note: The history can only be updated after the values have been read.
            //       Otherwise, in some cases, incorrect values are taken over.
            ListHelper.Modify(SettingsManager.Current.RemoteDesktop_HostHistory, instance.Host,
                SettingsManager.Current.General_HistoryListEntries);

            Connect(sessionInfo);
        }, _ =>
        {
            childWindow.IsOpen = false;

            ConfigurationManager.OnDialogClose();
        })
        {
            Host = host
        };

        childWindow.Title = Strings.Connect;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.OnDialogOpen();

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    // Connect via Profile
    /// <summary>
    ///     Connects to the profile.
    /// </summary>
    /// <param name="profileInfo">Profile to connect to.</param>
    public void ConnectProfile(ProfileInfo profileInfo)
    {
        var sessionInfo = RemoteDesktop.CreateSessionInfo(profileInfo);

        Connect(sessionInfo, profileInfo.Name);
    }

    // Connect via Profile with Credentials
    private Task ConnectProfileAs()
    {
        var profileInfo = SelectedProfile;

        var sessionInfo = RemoteDesktop.CreateSessionInfo(profileInfo);

        var childWindow = new RemoteDesktopConnectChildWindow();

        var childWindowViewModel = new RemoteDesktopConnectViewModel(instance =>
        {
            childWindow.IsOpen = false;

            ConfigurationManager.OnDialogClose();

            if (instance.UseCredentials)
            {
                sessionInfo.UseCredentials = true;

                sessionInfo.Username = instance.Username;
                sessionInfo.Domain = instance.Domain;
                sessionInfo.Password = instance.Password;
            }

            sessionInfo.AdminSession = instance.AdminSession;
            sessionInfo.ViewOnly = instance.ViewOnly;

            Connect(sessionInfo, instance.Name);
        }, _ =>
        {
            childWindow.IsOpen = false;

            ConfigurationManager.OnDialogClose();
        },
        (
            profileInfo.Name,
            profileInfo.RemoteDesktop_Host,
            sessionInfo.AdminSession,
            sessionInfo.ViewOnly
        ));

        childWindow.Title = Strings.ConnectAs;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.OnDialogOpen();

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    private void Connect(RemoteDesktopSessionInfo sessionInfo, string header = null)
    {
        var tabId = Guid.NewGuid();

        TabItems.Add(new DragablzTabItem(header ?? sessionInfo.Hostname, new RemoteDesktopControl(tabId, sessionInfo),
            tabId));

        SelectedTabIndex = TabItems.Count - 1;

        // After the tab is drawn, it has to be visible to be replaced by a screenshot
        Application.Current.Dispatcher.BeginInvoke(ConfigurationManager.OnTabOpened, DispatcherPriority.ContextIdle);
    }

    public void AddTab(string host)
    {
        _ = Connect(host);
    }

    // Modify history list
    #endregion
}
