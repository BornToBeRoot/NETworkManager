using log4net;
using NETworkManager.Controls;
using NETworkManager.Converters;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Network;
using NETworkManager.Profiles;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;

namespace NETworkManager.ViewModels;

/// <summary>
///     ViewModel for the Ping Monitor Host view.
/// </summary>
public class PingMonitorHostViewModel : ProfileHostViewModelBase
{
    #region Variables

    private static readonly ILog Log = LogManager.GetLogger(typeof(PingMonitorHostViewModel));

    private CancellationTokenSource _cancellationTokenSource;

    private string _group = Strings.Hosts; // Default group name

    /// <summary>
    ///     Gets or sets the host to ping.
    /// </summary>
    public string Host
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
    ///     Gets the view for the host history.
    /// </summary>
    public ICollectionView HostHistoryView { get; }

    /// <summary>
    ///     Gets or sets a value indicating whether the ping monitor is running.
    /// </summary>
    public bool IsRunning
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
    ///     Gets or sets a value indicating whether the ping monitor is canceling.
    /// </summary>
    public bool IsCanceling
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
    ///     Gets or sets a value indicating whether the status message is displayed.
    /// </summary>
    public bool IsStatusMessageDisplayed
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
    ///     Gets the status message.
    /// </summary>
    public string StatusMessage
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

    /// <summary>
    ///     Gets the level of the status message (icon and color, the most severe of the added messages).
    /// </summary>
    public StatusLevel StatusMessageLevel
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

    /// <summary>
    ///     Gets or sets the list of ping monitor views.
    /// </summary>
    public ObservableCollection<PingMonitorView> Hosts
    {
        get;
        set
        {
            if (value != null && value == field)
                return;

            field = value;
        }
    } = [];

    /// <summary>
    ///     Gets the view for the hosts.
    /// </summary>
    public ICollectionView HostsView { get; }

    /// <summary>
    ///     Bumped whenever a host is added/removed, or a host's reachability/running state
    ///     changes. Used only as a change-notification trigger for the per-group up/down summary
    ///     (see <see cref="PingMonitorGroupSummaryConverter"/>) - the value itself carries no
    ///     meaning.
    /// </summary>
    public int HostsChangeVersion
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

    #region Constructor, load settings

    /// <summary>
    ///     Initializes a new instance of the <see cref="PingMonitorHostViewModel" /> class.
    /// </summary>
    public PingMonitorHostViewModel()
    {
        // Host history
        HostHistoryView = CollectionViewSource.GetDefaultView(SettingsManager.Current.PingMonitor_HostHistory);

        // Hosts
        HostsView = CollectionViewSource.GetDefaultView(Hosts);
        HostsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(PingMonitorView.Group)));
        HostsView.SortDescriptions.Add(new SortDescription(nameof(PingMonitorView.Group), ListSortDirection.Ascending));
        Hosts.CollectionChanged += Hosts_CollectionChanged;

        InitializeProfileHost();
    }

    #endregion

    #region Profile host

    protected override ApplicationName ApplicationName => ApplicationName.PingMonitor;

    #endregion

    #region ICommands & Actions

    /// <summary>
    ///     Gets the command to start or stop pinging the host.
    /// </summary>
    public ICommand PingCommand => new RelayCommand(_ => PingAction(), Ping_CanExecute);

    private bool Ping_CanExecute(object parameter)
    {
        return !DialogHelper.IsAnyDialogOpen();
    }

    private void PingAction()
    {
        if (IsRunning)
            Stop();
        else
            _ = Start();
    }

    /// <summary>
    ///     Gets the command to ping the selected profile.
    /// </summary>
    public ICommand PingProfileCommand => new RelayCommand(_ => PingProfileAction(), PingProfile_CanExecute);

    private bool PingProfile_CanExecute(object obj)
    {
        return !IsSearching && SelectedProfile != null;
    }

    private void PingProfileAction()
    {
        AddHost(SelectedProfile);
    }

    /// <summary>
    ///     Gets the command to close a group of hosts.
    /// </summary>
    public ICommand CloseGroupCommand => new RelayCommand(CloseGroupAction);

    private void CloseGroupAction(object group)
    {
        RemoveGroup(group.ToString());
    }

    /// <summary>
    ///     Gets the command to start every host in a group that is not currently running.
    /// </summary>
    public ICommand StartGroupCommand => new RelayCommand(StartGroupAction);

    private void StartGroupAction(object group)
    {
        foreach (var host in Hosts.Where(host => host.Group.Equals(group.ToString()) && !host.IsRunning))
            host.Start();
    }

    /// <summary>
    ///     Gets the command to pause every host in a group that is currently running.
    /// </summary>
    public ICommand PauseGroupCommand => new RelayCommand(PauseGroupAction);

    private void PauseGroupAction(object group)
    {
        foreach (var host in Hosts.Where(host => host.Group.Equals(group.ToString()) && host.IsRunning))
            host.Stop();
    }

    #endregion

    #region Methods

    /// <summary>
    ///     Adds the host(s) and starts the ping monitor.
    /// </summary>
    /// <param name="host">Host(s) to ping.</param>
    /// <param name="start">Starts the ping monitor. If false, the host is only filled in.</param>
    public void AddHost(string host, bool start = true)
    {
        if (SetHost(host) && start)
            _ = Start();
    }

    /// <summary>
    ///     Adds the host(s) of the profile to its group and starts the ping monitor.
    /// </summary>
    /// <param name="profile">Profile to ping.</param>
    /// <param name="start">Starts the ping monitor. If false, the host is only filled in.</param>
    public void AddHost(ProfileInfo profile, bool start = true)
    {
        if (SetHost(profile.PingMonitor_Host, profile.Group) && start)
            _ = Start();
    }

    /// <summary>
    ///     Set the host to ping.
    /// </summary>
    /// <param name="host">Host to ping</param>
    /// <param name="group">Group to add the host to</param>
    /// <returns>True if the host was set successfully, otherwise false</returns>
    public bool SetHost(string host, string group = null)
    {
        // Check if it is already running or canceling
        if (IsRunning || IsCanceling)
        {
            DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error,
                Strings.CannotSetHostWhileRunningMessage, ChildWindowIcon.Error);

            return false;
        }

        if (group != null)
            _group = group;

        Host = host;

        return true;
    }

    /// <summary>
    /// Shows a message below the input, after the message that is already shown (e.g. hostnames that could not be
    /// resolved). The messages are cleared when a scan starts.
    /// </summary>
    /// <param name="message">Message to show.</param>
    /// <param name="level">Level of the message; the most severe of the shown messages is used.</param>
    private void AddStatusMessage(string message, StatusLevel level)
    {
        StatusMessage = IsStatusMessageDisplayed ? StatusMessage + Environment.NewLine + message : message;
        StatusMessageLevel = IsStatusMessageDisplayed ? StatusMessageLevel.MostSevere(level) : level;
        IsStatusMessageDisplayed = true;
    }

    /// <summary>
    ///     Starts the ping monitor.
    /// </summary>
    public async Task Start()
    {
        // Every host is pinged continuously and has its own chart - ask before adding many hosts and refuse a too
        // large input (e.g. a /16 subnet) instead of freezing the application
        long hostCount;

        try
        {
            hostCount = HostRangeHelper.GetHostCount(HostRangeHelper.CreateListFromInput(Host));
        }
        catch (Exception ex)
        {
            Log.Error("Error while counting the hosts", ex);

            StatusMessage = ex.Message;
            StatusMessageLevel = StatusLevel.Error;
            IsStatusMessageDisplayed = true;

            return;
        }

        if (hostCount > GlobalStaticConfiguration.PingMonitor_MaxHostCount)
        {
            StatusMessage = string.Format(Strings.PingMonitorTooManyHostsMessage, hostCount.ToString("N0"),
                GlobalStaticConfiguration.PingMonitor_MaxHostCount.ToString("N0"));
            StatusMessageLevel = StatusLevel.Error;
            IsStatusMessageDisplayed = true;

            return;
        }

        // The ping command can't be executed while the dialog is open (Ping_CanExecute)
        if (hostCount > GlobalStaticConfiguration.PingMonitor_ConfirmHostCount &&
            !await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow, Strings.PingMonitor,
                string.Format(Strings.PingMonitorManyHostsMessage, hostCount.ToString("N0")), ChildWindowIcon.Warn,
                Strings.Add))
            return;

        IsStatusMessageDisplayed = false;
        IsRunning = true;

        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = new CancellationTokenSource();

        // Resolve hostnames
        (List<(IPAddress ipAddress, string hostname)> hosts, List<string> hostnamesNotResolved, int excludedCount) hosts;

        try
        {
            hosts = await HostRangeHelper.ResolveAsync(HostRangeHelper.CreateListFromInput(Host),
                SettingsManager.Current.Network_ResolveHostnamePreferIPv4, keepAllHostnames: true,
                _cancellationTokenSource.Token);
        }
        catch (OperationCanceledException)
        {
            UserHasCanceled();

            return;
        }

        // Show error message if (some) hostnames could not be resolved
        if (hosts.hostnamesNotResolved.Count > 0)
            AddStatusMessage(
                $"{Strings.TheFollowingHostnamesCouldNotBeResolved} {string.Join(", ", hosts.hostnamesNotResolved)}",
                StatusLevel.Error);

        // The exclusions removed every host (also if hostnames could not be resolved, keep their message)
        if (hosts.hosts.Count == 0 && hosts.excludedCount > 0)
            AddStatusMessage(Strings.AllIPAddressesAreExcludedMessage, StatusLevel.Warning);

        // No host left (hostnames that could not be resolved, everything excluded): nothing to add, the input is kept
        // to correct it
        if (hosts.hosts.Count == 0)
        {
            // Also if Stop was clicked after the resolution - otherwise SetHost is rejected as still canceling
            IsCanceling = false;
            IsRunning = false;

            return;
        }

        // Add host(s) to history
        ListHelper.Modify(SettingsManager.Current.PingMonitor_HostHistory, Host,
            SettingsManager.Current.General_HistoryListEntries);

        // Add host(s) to list and start the ping
        foreach (var hostView in hosts.hosts.Select(currentHost =>
                     new PingMonitorView(Guid.NewGuid(), RemoveHostByGuid, currentHost, _group)))
        {
            // Check if the user has canceled the operation
            if (_cancellationTokenSource.IsCancellationRequested)
            {
                UserHasCanceled();

                return;
            }

            Hosts.Add(hostView);

            // Start the ping
            hostView.Start();

            // Wait a bit to prevent the UI from freezing
            await Task.Delay(25);
        }

        Host = string.Empty;
        _group = Strings.Hosts; // Reset the group

        IsCanceling = false;
        IsRunning = false;
    }

    private void Stop()
    {
        IsCanceling = true;
        _cancellationTokenSource.Cancel();
    }

    private void RemoveGroup(string group)
    {
        for (var i = Hosts.Count - 1; i >= 0; i--)
        {
            if (!Hosts[i].Group.Equals(group))
                continue;

            Hosts[i].Stop();
            Hosts[i].Cleanup();
            Hosts.RemoveAt(i);
        }
    }

    private void RemoveHostByGuid(Guid hostId)
    {
        var i = -1;

        foreach (var host in Hosts)
            if (host.HostId.Equals(hostId))
                i = Hosts.IndexOf(host);

        if (i == -1)
            return;

        Hosts[i].Stop();
        Hosts[i].Cleanup();
        Hosts.RemoveAt(i);
    }

    #endregion

    #region Event

    private void UserHasCanceled()
    {
        StatusMessage = Strings.CanceledByUserMessage;
        StatusMessageLevel = StatusLevel.None;
        IsStatusMessageDisplayed = true;

        IsCanceling = false;
        IsRunning = false;
    }

    /// <summary>
    ///     Keeps each host's <see cref="PingMonitorViewModel.PropertyChanged"/> subscription in
    ///     sync with <see cref="Hosts"/>, and bumps <see cref="HostsChangeVersion"/> so the
    ///     per-group up/down summary (<see cref="PingMonitorGroupSummaryConverter"/>) re-evaluates.
    /// </summary>
    private void Hosts_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
            foreach (PingMonitorView host in e.NewItems)
                host.ViewModel.PropertyChanged += HostViewModel_PropertyChanged;

        if (e.OldItems != null)
            foreach (PingMonitorView host in e.OldItems)
                host.ViewModel.PropertyChanged -= HostViewModel_PropertyChanged;

        HostsChangeVersion++;
    }

    /// <summary>
    ///     Bumps <see cref="HostsChangeVersion"/> whenever a host's reachability or running state
    ///     changes, so the per-group up/down summary re-evaluates.
    /// </summary>
    /// <remarks>
    ///     The state of a host is only changed on the UI thread (see
    ///     <see cref="PingMonitorViewModel"/>), so this handler is never called concurrently.
    /// </remarks>
    private void HostViewModel_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(PingMonitorViewModel.IsReachable) or nameof(PingMonitorViewModel.IsRunning)
            or nameof(PingMonitorViewModel.IsPending)))
            return;

        HostsChangeVersion++;
    }

    #endregion
}
