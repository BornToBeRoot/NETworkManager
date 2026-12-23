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
    [
        // Also the NTP servers of Windows - names are used in the SNTP server input, they must be unique
        .. SettingsManager.Current.SNTPLookup_SNTPServers.Select(x => x.Name),
        SNTPServer.WindowsNTPServerName
    ];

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

    public bool ShowLocalTime
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.SNTPLookup_ShowLocalTime = value;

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
        ShowLocalTime = SettingsManager.Current.SNTPLookup_ShowLocalTime;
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

            SettingsManager.Current.SNTPLookup_SNTPServers.Remove(sntpServer);
            SettingsManager.Current.SNTPLookup_SNTPServers.Add(editedSNTPServer);

            // The last used input (new tabs) and the history follow a rename
            ReplaceSNTPServerName(sntpServer.Name, editedSNTPServer.Name);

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

        ReplaceSNTPServerName(sntpServer.Name, null);
    }

    /// <summary>
    /// Replaces the name of an SNTP server in the last used input and in the history (otherwise an old name would be
    /// queried as a hostname).
    /// </summary>
    /// <param name="oldName">Old name of the SNTP server.</param>
    /// <param name="newName">New name, null if the SNTP server was deleted.</param>
    private static void ReplaceSNTPServerName(string oldName, string newName)
    {
        SettingsManager.Current.SNTPLookup_SelectedSNTPServer_v2 = NamedReferenceInput.ReplaceName(
            SettingsManager.Current.SNTPLookup_SelectedSNTPServer_v2, oldName, newName);

        // An entry that is empty now, a single SNTP server name (the list shows it) or a duplicate is removed
        var history = SettingsManager.Current.SNTPLookup_SNTPServerHistory;
        var entries = history.Select(x => NamedReferenceInput.ReplaceName(x, oldName, newName))
            .Where(x => !string.IsNullOrWhiteSpace(x) &&
                        !SNTPServer.IsSingleName(x, SettingsManager.Current.SNTPLookup_SNTPServers))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        if (entries.SequenceEqual(history))
            return;

        history.Clear();

        foreach (var entry in entries)
            history.Add(entry);
    }

    #endregion
}