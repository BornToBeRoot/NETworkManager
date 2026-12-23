using MahApps.Metro.Controls;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;

namespace NETworkManager.ViewModels;

public class SNTPLookupSettingsViewModel : ViewModelBase
{
    #region Variables

    private readonly bool _isLoading;

    private readonly ServerConnectionInfo _profileDialogDefaultValues =
        new("time.example.com", 123, TransportProtocol.Tcp);

    public ICollectionView SNTPServers
    {
        get;
        private init
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public ServerConnectionInfoProfile SelectedSNTPServer
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = new();

    private List<string> ServerInfoProfileNames =>
        SettingsManager.Current.SNTPLookup_SNTPServers.Select(x => x.Name).ToList();

    public int Timeout
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.SNTPLookup_Timeout = value;

            field = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #region Constructor, load settings

    public SNTPLookupSettingsViewModel()
    {
        _isLoading = true;

        SNTPServers = CollectionViewSource.GetDefaultView(SettingsManager.Current.SNTPLookup_SNTPServers);
        SNTPServers.SortDescriptions.Add(new SortDescription(nameof(ServerConnectionInfoProfile.Name),
            ListSortDirection.Ascending));

        SelectedSNTPServer = SNTPServers.Cast<ServerConnectionInfoProfile>().FirstOrDefault();

        LoadSettings();

        _isLoading = false;
    }

    private void LoadSettings()
    {
        Timeout = SettingsManager.Current.SNTPLookup_Timeout;
    }

    #endregion

    #region ICommand & Actions

    public ICommand AddServerCommand => new RelayCommand(_ => AddServerAction(), _ => !DialogHelper.IsAnyDialogOpen());

    private void AddServerAction()
    {
        _ = AddServer();
    }

    public ICommand EditServerCommand => new RelayCommand(_ => EditServerAction(), EditServer_CanExecute);

    // Also with F2 while no server is selected
    private bool EditServer_CanExecute(object obj)
    {
        return !DialogHelper.IsAnyDialogOpen() && SelectedSNTPServer != null;
    }

    private void EditServerAction()
    {
        _ = EditServer();
    }

    public ICommand DeleteServerCommand => new RelayCommand(_ => DeleteServerAction(), DeleteServer_CanExecute);

    private bool DeleteServer_CanExecute(object obj)
    {
        // At least one server must exist
        return !DialogHelper.IsAnyDialogOpen() && SelectedSNTPServer != null &&
               SettingsManager.Current.SNTPLookup_SNTPServers.Count > 1;
    }

    private void DeleteServerAction()
    {
        _ = DeleteServer();
    }

    #endregion

    #region Methods

    private async Task AddServer()
    {
        var childWindow = new ServerConnectionInfoProfileChildWindow();

        var childWindowViewModel = new ServerConnectionInfoProfileViewModel(instance =>
        {
            childWindow.IsOpen = false;

            SettingsManager.Current.SNTPLookup_SNTPServers.Add(
                new ServerConnectionInfoProfile(instance.Name, [.. instance.Servers]));
        }, _ =>
        {
            childWindow.IsOpen = false;
        },
            (ServerInfoProfileNames, false, false), _profileDialogDefaultValues);


        childWindow.Title = Strings.AddSNTPServer;

        childWindow.DataContext = childWindowViewModel;

        await Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    public async Task EditServer()
    {
        var childWindow = new ServerConnectionInfoProfileChildWindow();

        var sntpServer = SelectedSNTPServer;

        var childWindowViewModel = new ServerConnectionInfoProfileViewModel(instance =>
        {
            childWindow.IsOpen = false;

            var editedSNTPServer = new ServerConnectionInfoProfile(instance.Name, [.. instance.Servers]);

            // Before the list is changed (open tabs may select another server while it is removed)
            var isLastSelected = SettingsManager.Current.SNTPLookup_SelectedSNTPServer?.Name == sntpServer.Name;

            SettingsManager.Current.SNTPLookup_SNTPServers.Remove(sntpServer);
            SettingsManager.Current.SNTPLookup_SNTPServers.Add(editedSNTPServer);

            // The last selected server (new tabs) follows a rename
            if (isLastSelected)
                SettingsManager.Current.SNTPLookup_SelectedSNTPServer = editedSNTPServer;

            SelectedSNTPServer = editedSNTPServer;
        }, _ =>
        {
            childWindow.IsOpen = false;
        },
        (ServerInfoProfileNames, true, false),
            _profileDialogDefaultValues, sntpServer);

        childWindow.Title = Strings.EditSNTPServer;

        childWindow.DataContext = childWindowViewModel;

        await Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    private async Task DeleteServer()
    {
        var sntpServer = SelectedSNTPServer;

        var result = await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
            Strings.DeleteSNTPServer,
            Strings.DeleteSNTPServerMessage + Environment.NewLine + Environment.NewLine +
            DialogHelper.FormatItemList([sntpServer.Name]),
            ChildWindowIcon.Info,
            Strings.Delete);

        if (!result)
            return;

        SettingsManager.Current.SNTPLookup_SNTPServers.Remove(sntpServer);
    }

    #endregion
}