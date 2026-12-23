using DnsClient;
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

/// <summary>
/// View model for the DNS lookup settings.
/// </summary>
public class DNSLookupSettingsViewModel : ViewModelBase
{
    #region Variables

    /// <summary>
    /// Indicates whether the view model is loading.
    /// </summary>
    private readonly bool _isLoading;

    /// <summary>
    /// Default values for the profile dialog.
    /// </summary>
    private readonly ServerConnectionInfo _profileDialogDefaultValues = new("10.0.0.1", 53, TransportProtocol.Udp);

    /// <summary>
    /// Gets the collection view of DNS servers.
    /// </summary>
    public ICollectionView DNSServers { get; }

    /// <summary>
    /// Gets or sets the selected DNS server.
    /// </summary>
    public DNSServerConnectionInfoProfile SelectedDNSServer
    {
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
    /// Gets the list of server info profile names.
    /// </summary>
    private List<string> ServerInfoProfileNames =>
    [
        // Also the Windows DNS server - names are used in the DNS server input, they must be unique
        .. SettingsManager.Current.DNSLookup_DNSServers.Select(x => x.Name)
    ];

    /// <summary>
    /// Gets or sets a value indicating whether to add DNS suffix.
    /// </summary>
    public bool AddDNSSuffix
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.DNSLookup_AddDNSSuffix = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether to use a custom DNS suffix.
    /// </summary>
    public bool UseCustomDNSSuffix
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.DNSLookup_UseCustomDNSSuffix = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the custom DNS suffix.
    /// </summary>
    public string CustomDNSSuffix
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.DNSLookup_CustomDNSSuffix = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether recursion is enabled.
    /// </summary>
    public bool Recursion
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.DNSLookup_Recursion = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets the list of available query classes.
    /// </summary>
    public List<QueryClass> QueryClasses { get; private set; }

    /// <summary>
    /// Gets or sets the selected query class.
    /// </summary>
    public QueryClass QueryClass
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.DNSLookup_QueryClass = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether to use TCP only.
    /// </summary>
    public bool UseTCPOnly
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.DNSLookup_UseTCPOnly = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the number of retries.
    /// </summary>
    public int Retries
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.DNSLookup_Retries = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the timeout in milliseconds.
    /// </summary>
    public int Timeout
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.DNSLookup_Timeout = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether a notification is shown when a repeated lookup found changes.
    /// </summary>
    public bool ShowNotificationPopup
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.DNSLookup_ShowNotificationPopup = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether a sound is played when a repeated lookup found changes.
    /// </summary>
    public bool NotificationSound
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.DNSLookup_NotificationSound = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the seconds until the notification is closed.
    /// </summary>
    public int NotificationCloseTime
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.DNSLookup_NotificationCloseTime = value;

            field = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #region Constructor, load settings

    /// <summary>
    /// Initializes a new instance of the <see cref="DNSLookupSettingsViewModel"/> class.
    /// </summary>
    public DNSLookupSettingsViewModel()
    {
        _isLoading = true;

        DNSServers = CollectionViewSource.GetDefaultView(SettingsManager.Current.DNSLookup_DNSServers);
        DNSServers.SortDescriptions.Add(new SortDescription(nameof(DNSServerConnectionInfoProfile.Name),
            ListSortDirection.Ascending));
        DNSServers.Filter = o =>
        {
            if (o is not DNSServerConnectionInfoProfile info)
                return false;

            return !info.UseWindowsDNSServer;
        };

        SelectedDNSServer = DNSServers.Cast<DNSServerConnectionInfoProfile>().FirstOrDefault(x => !x.UseWindowsDNSServer);

        LoadSettings();

        _isLoading = false;
    }

    /// <summary>
    /// Loads the settings.
    /// </summary>
    private void LoadSettings()
    {
        AddDNSSuffix = SettingsManager.Current.DNSLookup_AddDNSSuffix;
        UseCustomDNSSuffix = SettingsManager.Current.DNSLookup_UseCustomDNSSuffix;
        CustomDNSSuffix = SettingsManager.Current.DNSLookup_CustomDNSSuffix;
        Recursion = SettingsManager.Current.DNSLookup_Recursion;
        QueryClasses = [.. Enum.GetValues<QueryClass>().OrderBy(x => x.ToString())];
        QueryClass = QueryClasses.First(x => x == SettingsManager.Current.DNSLookup_QueryClass);
        UseTCPOnly = SettingsManager.Current.DNSLookup_UseTCPOnly;
        Retries = SettingsManager.Current.DNSLookup_Retries;
        Timeout = SettingsManager.Current.DNSLookup_Timeout;
        ShowNotificationPopup = SettingsManager.Current.DNSLookup_ShowNotificationPopup;
        NotificationSound = SettingsManager.Current.DNSLookup_NotificationSound;
        NotificationCloseTime = SettingsManager.Current.DNSLookup_NotificationCloseTime;
    }

    #endregion

    #region ICommand & Actions

    /// <summary>
    /// Gets the command to add a DNS server.
    /// </summary>
    public ICommand AddDNSServerCommand => new RelayCommand(_ => AddDNSServerAction(),
        _ => !DialogHelper.IsAnyDialogOpen());

    /// <summary>
    /// Action to add a DNS server.
    /// </summary>
    private void AddDNSServerAction()
    {
        _ = AddDNSServer();
    }

    /// <summary>
    /// Gets the command to edit a DNS server.
    /// </summary>
    public ICommand EditDNSServerCommand => new RelayCommand(_ => EditDNSServerAction(), DNSServerSelected_CanExecute);

    /// <summary>
    /// Action to edit a DNS server.
    /// </summary>
    private void EditDNSServerAction()
    {
        _ = EditDNSServer();
    }

    /// <summary>
    /// Gets the command to delete a DNS server.
    /// </summary>
    public ICommand DeleteDNSServerCommand => new RelayCommand(_ => DeleteDNSServerAction(), DNSServerSelected_CanExecute);

    /// <summary>
    /// Checks if a DNS server is selected (edit / delete, also with F2 / Del in an empty list).
    /// </summary>
    private bool DNSServerSelected_CanExecute(object parameter)
    {
        return !DialogHelper.IsAnyDialogOpen() && SelectedDNSServer != null;
    }

    /// <summary>
    /// Action to delete a DNS server.
    /// </summary>
    private void DeleteDNSServerAction()
    {
        _ = DeleteDNSServer();
    }

    #endregion

    #region Methods

    /// <summary>
    /// Adds a new DNS server.
    /// </summary>
    private async Task AddDNSServer()
    {
        var childWindow = new ServerConnectionInfoProfileChildWindow();

        var childWindowViewModel = new ServerConnectionInfoProfileViewModel(instance =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;

            SettingsManager.Current.DNSLookup_DNSServers.Add(
                new DNSServerConnectionInfoProfile(instance.Name, [.. instance.Servers]));
        }, _ =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;
        },
            (ServerInfoProfileNames, false, false),
            _profileDialogDefaultValues);

        childWindow.Title = Strings.AddDNSServer;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.Current.IsChildWindowOpen = true;

        await Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    /// <summary>
    /// Edits the selected DNS server.
    /// </summary>
    public async Task EditDNSServer()
    {
        var childWindow = new ServerConnectionInfoProfileChildWindow();

        var dnsServer = SelectedDNSServer;

        var childWindowViewModel = new ServerConnectionInfoProfileViewModel(instance =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;

            // Same ID, profiles that reference the DNS server still find it (also with a new name)
            var editedDNSServer = new DNSServerConnectionInfoProfile(instance.Name, [.. instance.Servers]);

            if (dnsServer.Id != Guid.Empty)
                editedDNSServer.Id = dnsServer.Id;

            SettingsManager.Current.DNSLookup_DNSServers.Remove(dnsServer);
            SettingsManager.Current.DNSLookup_DNSServers.Add(editedDNSServer);

            // The last used DNS server input (new tabs) and the host history follow a rename
            ReplaceDNSServerName(dnsServer.Name, editedDNSServer.Name);
        }, _ =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;
        },
            (ServerInfoProfileNames, true, false),
            _profileDialogDefaultValues, dnsServer);

        childWindow.Title = Strings.EditDNSServer;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.Current.IsChildWindowOpen = true;

        await Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    /// <summary>
    /// Deletes the selected DNS server.
    /// </summary>
    private async Task DeleteDNSServer()
    {
        var dnsServer = SelectedDNSServer;

        var result = await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
            Strings.DeleteDNSServer,
            Strings.DeleteDNSServerMessage + Environment.NewLine + Environment.NewLine +
            DialogHelper.FormatItemList([dnsServer.Name]),
            ChildWindowIcon.Info,
            Strings.Delete);

        if (!result)
            return;

        SettingsManager.Current.DNSLookup_DNSServers.Remove(dnsServer);

        // The deleted DNS server is removed from the last used DNS server input (new tabs) and the host history, see
        // DNSLookupViewModel
        ReplaceDNSServerName(dnsServer.Name, null);
    }

    /// <summary>
    /// Replaces the name of a DNS server in the last used DNS server input and in the DNS servers of the host history
    /// (otherwise an old name would be looked up as a hostname).
    /// </summary>
    /// <param name="oldName">Old name of the DNS server.</param>
    /// <param name="newName">New name, null if the DNS server was deleted.</param>
    private static void ReplaceDNSServerName(string oldName, string newName)
    {
        SettingsManager.Current.DNSLookup_SelectedDNSServer_v2 = NamedReferenceInput.ReplaceName(
            SettingsManager.Current.DNSLookup_SelectedDNSServer_v2, oldName, newName);

        foreach (var entry in SettingsManager.Current.DNSLookup_HostHistoryOptions)
            entry.DNSServer = NamedReferenceInput.ReplaceName(entry.DNSServer, oldName, newName);

        // History of the DNS server input (e.g. "Cloudflare; 9.9.9.9"): an entry that is empty now, a single DNS
        // server name (the list shows it) or a duplicate is removed
        var history = SettingsManager.Current.DNSLookup_DNSServerHistory;
        List<string> entries = [];

        foreach (var entry in history)
        {
            var newEntry = NamedReferenceInput.ReplaceName(entry, oldName, newName);

            if (string.IsNullOrWhiteSpace(newEntry) ||
                DNSServer.FindByName(SettingsManager.Current.DNSLookup_DNSServers, newEntry) != null ||
                entries.Contains(newEntry, StringComparer.OrdinalIgnoreCase))
                continue;

            entries.Add(newEntry);
        }

        if (entries.SequenceEqual(history))
            return;

        history.Clear();

        foreach (var entry in entries)
            history.Add(entry);
    }

    #endregion
}