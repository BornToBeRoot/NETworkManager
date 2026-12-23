using MahApps.Metro.Controls;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;
using System;
using System.Collections;
using System.Collections.Generic;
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

    // Where the content was searched before HEAD switched it to the headers (restored with GET)
    private HttpContentTarget? _contentTargetBeforeHead;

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
    /// Gets the request methods of the HTTP checks.
    /// </summary>
    public IReadOnlyList<HttpCheckMethod> HTTPMethods { get; } = Enum.GetValues<HttpCheckMethod>();

    /// <summary>
    /// Gets the modes of the content check.
    /// </summary>
    public IReadOnlyList<HttpContentMode> HTTPContentModes { get; } = Enum.GetValues<HttpContentMode>();

    /// <summary>
    /// Gets where the content can be searched with the request method (HEAD: only the headers).
    /// </summary>
    public IReadOnlyList<HttpContentTarget> HTTPContentTargets => HttpCheckOptions.GetContentTargets(HTTPMethod);

    /// <summary>
    /// Gets or sets the timeout of HTTP checks in seconds.
    /// </summary>
    public int HTTPTimeout
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_HTTPTimeout = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the wait time between the HTTP checks in seconds.
    /// </summary>
    public int HTTPWaitTime
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_HTTPWaitTime = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the request method of the HTTP checks.
    /// </summary>
    public HttpCheckMethod HTTPMethod
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_HTTPMethod = value;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HTTPContentTargets));

            // A HEAD request has no body: the content is searched in the headers (the drop-down only offers them);
            // back to GET, a body check that was switched is a body check again
            if (!HttpCheckOptions.GetContentTargets(value).Contains(HTTPContentTarget))
            {
                _contentTargetBeforeHead = HTTPContentTarget;
                HTTPContentTarget = HttpContentTarget.Headers;
            }
            else if (value == HttpCheckMethod.GET && _contentTargetBeforeHead is { } target)
            {
                HTTPContentTarget = target;
            }

            if (value == HttpCheckMethod.GET)
                _contentTargetBeforeHead = null;
        }
    }

    /// <summary>
    /// Gets or sets the status codes that count as success (e.g. "200-399").
    /// </summary>
    public string HTTPStatusCodes
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_HTTPStatusCodes = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether redirects are followed.
    /// </summary>
    public bool HTTPFollowRedirects
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_HTTPFollowRedirects = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether certificate errors are ignored.
    /// </summary>
    public bool HTTPIgnoreCertificateErrors
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_HTTPIgnoreCertificateErrors = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the text of the content check (empty = not checked).
    /// </summary>
    public string HTTPContent
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_HTTPContent = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets how the text of the content check is matched.
    /// </summary>
    public HttpContentMode HTTPContentMode
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_HTTPContentMode = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets where the text of the content check is searched.
    /// </summary>
    public HttpContentTarget HTTPContentTarget
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.PingMonitor_HTTPContentTarget = value;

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
        HTTPTimeout = SettingsManager.Current.PingMonitor_HTTPTimeout;
        HTTPWaitTime = SettingsManager.Current.PingMonitor_HTTPWaitTime;
        HTTPStatusCodes = SettingsManager.Current.PingMonitor_HTTPStatusCodes;
        HTTPFollowRedirects = SettingsManager.Current.PingMonitor_HTTPFollowRedirects;
        HTTPIgnoreCertificateErrors = SettingsManager.Current.PingMonitor_HTTPIgnoreCertificateErrors;
        HTTPContent = SettingsManager.Current.PingMonitor_HTTPContent;
        HTTPContentMode = SettingsManager.Current.PingMonitor_HTTPContentMode;
        // The target before the method: HEAD would otherwise remember the default (Body) to restore it with GET
        HTTPContentTarget = SettingsManager.Current.PingMonitor_HTTPContentTarget;
        HTTPMethod = SettingsManager.Current.PingMonitor_HTTPMethod;
        _contentTargetBeforeHead = null;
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

    public ICommand AddPortProfileCommand => new RelayCommand(_ => AddPortProfileAction(),
        _ => !DialogHelper.IsAnyDialogOpen());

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
        return !DialogHelper.IsAnyDialogOpen() && SelectedPortProfile != null && SelectedPortProfiles.Count == 1;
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
        return !DialogHelper.IsAnyDialogOpen() && SelectedPortProfiles.Count > 0;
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
