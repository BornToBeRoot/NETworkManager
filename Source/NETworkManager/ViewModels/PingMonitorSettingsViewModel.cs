using MahApps.Metro.SimpleChildWindow;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Views;
using System;
using System.Collections;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;

namespace NETworkManager.ViewModels;

/// <summary>
/// Represents the settings for the Ping Monitor.
/// </summary>
public class PingMonitorSettingsViewModel : ViewModelBase
{
    #region Variables

    private readonly bool _isLoading;

    /// <summary>
    /// Gets the port profiles of the TCP checks (sorted by name).
    /// </summary>
    public ICollectionView PortProfiles { get; }

    /// <summary>
    /// Gets or sets the selected port profile.
    /// </summary>
    public PingMonitorPortProfileInfo SelectedPortProfile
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
    /// Gets or sets the selected port profiles (several can be deleted at once).
    /// </summary>
    public IList SelectedPortProfiles
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    } = new ArrayList();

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
                SettingsManager.Current.PingMonitor_Timeout = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the buffer size in bytes.
    /// </summary>
    public int Buffer
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_Buffer = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the time to live (TTL).
    /// </summary>
    public int TTL
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_TTL = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the Don't Fragment flag is set.
    /// </summary>
    public bool DontFragment
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_DontFragment = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the timeout of TCP checks in milliseconds.
    /// </summary>
    public int TCPTimeout
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_TCPTimeout = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the wait time between the TCP checks in milliseconds.
    /// </summary>
    public int TCPWaitTime
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_TCPWaitTime = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the wait time between pings in milliseconds.
    /// </summary>
    public int WaitTime
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_WaitTime = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the host view is expanded.
    /// </summary>
    public bool ExpandHostView
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_ExpandHostView = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the chart time window in seconds.
    /// </summary>
    public int ChartTime
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_ChartTime = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the hours the pings of a host are kept in the history.
    /// </summary>
    public int HistoryHours
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_HistoryHours = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether a notification popup is shown on status change.
    /// </summary>
    public bool ShowNotificationPopup
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_ShowNotificationPopup = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether a sound is played on status change.
    /// </summary>
    public bool NotificationSound
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_NotificationSound = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the number of consecutive successful pings required before an UP notification fires.
    /// </summary>
    public int NotificationSuccessThreshold
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_NotificationSuccessThreshold = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the number of consecutive failed pings required before a DOWN notification fires.
    /// </summary>
    public int NotificationFailureThreshold
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_NotificationFailureThreshold = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the time in seconds the notification popup is shown before it closes automatically.
    /// </summary>
    public int NotificationCloseTime
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_NotificationCloseTime = value;

            field = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #region Contructor, load settings

    /// <summary>
    /// Initializes a new instance of the <see cref="PingMonitorSettingsViewModel"/> class.
    /// </summary>
    public PingMonitorSettingsViewModel()
    {
        _isLoading = true;

        // Own view (not the default view of the collection), sort and selection only apply to the settings
        PortProfiles = new CollectionViewSource { Source = SettingsManager.Current.PingMonitor_PortProfiles }.View;
        PortProfiles.SortDescriptions.Add(
            new SortDescription(nameof(PingMonitorPortProfileInfo.Name), ListSortDirection.Ascending));

        SelectFirstPortProfile();

        LoadSettings();

        _isLoading = false;
    }

    private void LoadSettings()
    {
        Timeout = SettingsManager.Current.PingMonitor_Timeout;
        Buffer = SettingsManager.Current.PingMonitor_Buffer;
        TTL = SettingsManager.Current.PingMonitor_TTL;
        DontFragment = SettingsManager.Current.PingMonitor_DontFragment;
        WaitTime = SettingsManager.Current.PingMonitor_WaitTime;
        TCPTimeout = SettingsManager.Current.PingMonitor_TCPTimeout;
        TCPWaitTime = SettingsManager.Current.PingMonitor_TCPWaitTime;
        ExpandHostView = SettingsManager.Current.PingMonitor_ExpandHostView;
        ChartTime = SettingsManager.Current.PingMonitor_ChartTime;
        HistoryHours = SettingsManager.Current.PingMonitor_HistoryHours;
        ShowNotificationPopup = SettingsManager.Current.PingMonitor_ShowNotificationPopup;
        NotificationSound = SettingsManager.Current.PingMonitor_NotificationSound;
        NotificationSuccessThreshold = SettingsManager.Current.PingMonitor_NotificationSuccessThreshold;
        NotificationFailureThreshold = SettingsManager.Current.PingMonitor_NotificationFailureThreshold;
        NotificationCloseTime = SettingsManager.Current.PingMonitor_NotificationCloseTime;
    }

    #endregion

    #region ICommand & Actions

    public ICommand AddPortProfileCommand => new RelayCommand(_ => AddPortProfileAction());

    private void AddPortProfileAction()
    {
        _ = AddPortProfile();
    }

    public ICommand EditPortProfileCommand =>
        new RelayCommand(_ => EditPortProfileAction(), EditPortProfile_CanExecute);

    /// <summary>
    /// Checks if exactly one port profile is selected (e.g. F2 without a selection or with several selected).
    /// </summary>
    private bool EditPortProfile_CanExecute(object parameter)
    {
        return SelectedPortProfile != null && SelectedPortProfiles.Count == 1;
    }

    private void EditPortProfileAction()
    {
        _ = EditPortProfile();
    }

    public ICommand DeletePortProfileCommand =>
        new RelayCommand(_ => DeletePortProfileAction(), DeletePortProfile_CanExecute);

    /// <summary>
    /// Checks if at least one port profile is selected (e.g. Del without a selection).
    /// </summary>
    private bool DeletePortProfile_CanExecute(object parameter)
    {
        return SelectedPortProfiles.Count > 0;
    }

    private void DeletePortProfileAction()
    {
        _ = DeletePortProfile();
    }

    #endregion

    #region Methods

    private Task AddPortProfile()
    {
        var childWindow = new PingMonitorPortProfileChildWindow();

        var childWindowViewModel = new PingMonitorPortProfileViewModel(instance =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;

            SettingsManager.Current.PingMonitor_PortProfiles.Add(
                new PingMonitorPortProfileInfo(instance.Name.Trim(), instance.PortNumber));
        }, _ =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;
        });

        childWindow.Title = Strings.AddPortProfile;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.Current.IsChildWindowOpen = true;

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    public Task EditPortProfile()
    {
        var childWindow = new PingMonitorPortProfileChildWindow();

        var portProfile = SelectedPortProfile;

        var childWindowViewModel = new PingMonitorPortProfileViewModel(instance =>
            {
                childWindow.IsOpen = false;
                ConfigurationManager.Current.IsChildWindowOpen = false;

                // Same ID, profiles and groups that reference the port profile still find it (also with a new name)
                var editedPortProfile = new PingMonitorPortProfileInfo(instance.Name.Trim(), instance.PortNumber);

                if (portProfile.Id != Guid.Empty)
                    editedPortProfile.Id = portProfile.Id;

                SettingsManager.Current.PingMonitor_PortProfiles.Remove(portProfile);
                SettingsManager.Current.PingMonitor_PortProfiles.Add(editedPortProfile);

                // Profiles and groups refer to the ID; the last port and the host history save the name
                if (!string.Equals(portProfile.Name, editedPortProfile.Name, StringComparison.OrdinalIgnoreCase))
                    RenamePortProfileInHistory(portProfile.Name, editedPortProfile.Name);
            }, _ =>
            {
                childWindow.IsOpen = false;
                ConfigurationManager.Current.IsChildWindowOpen = false;
            }, true,
            portProfile);

        childWindow.Title = Strings.EditPortProfile;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.Current.IsChildWindowOpen = true;

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    /// <summary>
    /// Replaces the old name of a renamed port profile in the last port and in the host history of the Ping Monitor
    /// (they save the name as entered).
    /// </summary>
    private static void RenamePortProfileInHistory(string oldName, string newName)
    {
        if (string.Equals(SettingsManager.Current.PingMonitor_LastPort?.Trim(), oldName?.Trim(),
                StringComparison.OrdinalIgnoreCase))
            SettingsManager.Current.PingMonitor_LastPort = newName;

        var entries = SettingsManager.Current.PingMonitor_HostHistoryOptions;

        for (var i = 0; i < entries.Count; i++)
        {
            if (!string.Equals(entries[i].Port?.Trim(), oldName?.Trim(), StringComparison.OrdinalIgnoreCase))
                continue;

            // Replaced (not changed in place), so the settings are saved
            entries[i] = new PingMonitorHostHistoryInfo(entries[i].Host, entries[i].Method, newName);
        }
    }

    /// <summary>
    /// Deletes the selected port profiles (after a confirmation that lists them).
    /// </summary>
    private async Task DeletePortProfile()
    {
        var portProfiles = SelectedPortProfiles.Cast<PingMonitorPortProfileInfo>().ToList();

        var result = await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
            portProfiles.Count == 1 ? Strings.DeletePortProfile : Strings.DeletePortProfiles,
            (portProfiles.Count == 1 ? Strings.DeletePortProfileMessage : Strings.DeletePortProfilesMessage) +
            Environment.NewLine + Environment.NewLine +
            DialogHelper.FormatItemList([.. portProfiles.Select(x => x.Name)]),
            ChildWindowIcon.Info,
            Strings.Delete);

        if (!result)
            return;

        foreach (var portProfile in portProfiles)
            SettingsManager.Current.PingMonitor_PortProfiles.Remove(portProfile);

        SelectFirstPortProfile();
    }

    /// <summary>
    /// Selects the first port profile (also in the list of selected port profiles, which the grid applies).
    /// </summary>
    private void SelectFirstPortProfile()
    {
        SelectedPortProfile = PortProfiles.Cast<PingMonitorPortProfileInfo>().FirstOrDefault();
        SelectedPortProfiles = SelectedPortProfile != null ? new ArrayList { SelectedPortProfile } : new ArrayList();
    }

    #endregion
}
