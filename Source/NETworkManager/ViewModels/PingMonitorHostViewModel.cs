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

    // Group of the host set by SetHost (e.g. the group of a profile) and the input it belongs to: only used while the
    // input wasn't changed, a host typed afterwards is added to the default group (Strings.Hosts)
    private string _group;
    private string _groupHost;

    /// <summary>
    ///     Status changes (up / down) of the hosts that are not notified yet: collected for
    ///     <see cref="GlobalStaticConfiguration.PingMonitor_NotificationDelay" /> and shown as one notification (e.g. an
    ///     uplink outage with many hosts). A host that changes back within this time is removed.
    /// </summary>
    private readonly List<PingMonitorViewModel> _pendingStatusChanges = [];

    private readonly DispatcherTimer _notificationTimer;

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

        _notificationTimer = new DispatcherTimer { Interval = GlobalStaticConfiguration.PingMonitor_NotificationDelay };
        _notificationTimer.Tick += NotificationTimer_Tick;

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

        _group = group;
        _groupHost = host;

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
        // The input and its group when the start was requested (the input can be changed while the dialog is open or
        // the hostnames are resolved)
        var input = Host;
        var group = _group != null && input == _groupHost ? _group : Strings.Hosts;

        // Every host is pinged continuously and has its own chart - ask before adding many hosts and refuse a too
        // large input (e.g. a /16 subnet) instead of freezing the application
        long hostCount;

        try
        {
            hostCount = HostRangeHelper.GetHostCount(HostRangeHelper.CreateListFromInput(input));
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
            hosts = await HostRangeHelper.ResolveAsync(HostRangeHelper.CreateListFromInput(input),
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
        ListHelper.Modify(SettingsManager.Current.PingMonitor_HostHistory, input,
            SettingsManager.Current.General_HistoryListEntries);

        // Hosts already monitored in the group are skipped (the same IP address in another group is added)
        var (hostsToAdd, alreadyMonitored) = PingMonitorHostHelper.SplitAlreadyMonitored(hosts.hosts,
            Hosts.Where(x => x.Group == group).Select(x => x.ViewModel.IPAddress));

        if (alreadyMonitored.Count > 0)
            AddStatusMessage(
                $"{Strings.TheFollowingHostsAreAlreadyMonitoredInThisGroup} {string.Join(", ", alreadyMonitored.Select(x => NotificationLine.FormatHost(x.ipAddress, x.hostname)))}",
                StatusLevel.None);

        // Add host(s) to list and start the ping
        foreach (var hostView in hostsToAdd.Select(currentHost =>
                     new PingMonitorView(Guid.NewGuid(), RemoveHostByGuid, currentHost, group)))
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

        // Also if every host was already monitored (nothing to correct)
        Host = string.Empty;
        _group = null;
        _groupHost = null;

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
        foreach (var host in Hosts.Where(x => x.Group == group).ToList())
            RemoveHost(host);
    }

    private void RemoveHostByGuid(Guid hostId)
    {
        var host = Hosts.FirstOrDefault(x => x.HostId == hostId);

        if (host != null)
            RemoveHost(host);
    }

    /// <summary>
    ///     Stops the host, releases its subscriptions and removes it from the list.
    /// </summary>
    /// <param name="host">Host to remove.</param>
    private void RemoveHost(PingMonitorView host)
    {
        host.Stop();
        host.Cleanup();
        Hosts.Remove(host);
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
            {
                host.ViewModel.PropertyChanged += HostViewModel_PropertyChanged;
                host.ViewModel.StatusChanged += HostViewModel_StatusChanged;
            }

        if (e.OldItems != null)
            foreach (PingMonitorView host in e.OldItems)
            {
                host.ViewModel.PropertyChanged -= HostViewModel_PropertyChanged;
                host.ViewModel.StatusChanged -= HostViewModel_StatusChanged;

                // A closed host is not notified anymore
                _pendingStatusChanges.Remove(host.ViewModel);
            }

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

    /// <summary>
    ///     Collects the status change of a host for the combined notification. A host that changes back before the
    ///     notification is shown (e.g. down and up again) is removed - its status is the same as before.
    /// </summary>
    private void HostViewModel_StatusChanged(object sender, EventArgs e)
    {
        if (sender is not PingMonitorViewModel host)
            return;

        if (!_pendingStatusChanges.Remove(host))
            _pendingStatusChanges.Add(host);

        // Not restarted by further changes, so a notification is shown at the latest after the delay
        if (!_notificationTimer.IsEnabled)
            _notificationTimer.Start();
    }

    private void NotificationTimer_Tick(object sender, EventArgs e)
    {
        _notificationTimer.Stop();

        var changes = _pendingStatusChanges.ToList();
        _pendingStatusChanges.Clear();

        ShowStatusNotification(changes);
    }

    /// <summary>
    ///     Shows one notification for the status changes of the hosts (see settings): one host as before (title = host,
    ///     line = IP address and status), several hosts one per line (up to three), otherwise the counters. Only up =
    ///     up, only down = down, both = up and down.
    /// </summary>
    /// <param name="changes">Hosts whose status changed.</param>
    private static void ShowStatusNotification(List<PingMonitorViewModel> changes)
    {
        var showPopup = SettingsManager.Current.PingMonitor_ShowNotificationPopup;
        var playSound = SettingsManager.Current.PingMonitor_NotificationSound;

        if (changes.Count == 0 || (!showPopup && !playSound))
            return;

        var up = changes.Count(x => x.IsReachable);
        var down = changes.Count - up;

        var status = NotificationStatusHelper.FromChanges(up, down, 0);

        NotificationInfo notification;

        if (changes.Count == 1)
        {
            var host = changes[0];

            notification = new NotificationInfo(ApplicationName.PingMonitor, status, host.NotificationHostDisplay,
                [GetNotificationLine(host, host.NotificationIPAddress)],
                SettingsManager.Current.PingMonitor_NotificationCloseTime);
        }
        else
        {
            changes.Sort((x, y) => IPAddressHelper.CompareIPAddresses(x.IPAddress, y.IPAddress));

            // "10.0.0.5 (server) · Down"
            var lines = changes.Select(x => GetNotificationLine(x,
                NotificationLine.FormatHost(x.IPAddress, DNSClientHelper.SanitizeHostname(x.Hostname)))).ToList();

            var summary = new[]
                {
                    (Count: up, Format: Strings.XUp, Status: NotificationStatus.Up),
                    (Count: down, Format: Strings.XDown, Status: NotificationStatus.Down)
                }
                .Where(x => x.Count > 0)
                .Select(x => new NotificationLine(null, string.Format(x.Format, x.Count), x.Status)).ToList();

            // The group if all hosts are in the same group, otherwise the tool
            var groups = changes.Select(x => x.Group).Distinct().ToList();

            notification = new NotificationInfo(ApplicationName.PingMonitor, status,
                groups.Count == 1 ? groups[0] : Strings.PingMonitor, NotificationManager.FormatChanges(lines, summary),
                SettingsManager.Current.PingMonitor_NotificationCloseTime);
        }

        NotificationManager.Show(notification, showPopup, playSound);
    }

    /// <summary>
    ///     Line of a notification with the current status of the host (up / down).
    /// </summary>
    private static NotificationLine GetNotificationLine(PingMonitorViewModel host, string text)
    {
        return host.IsReachable
            ? new NotificationLine(text, Strings.Up, NotificationStatus.Up)
            : new NotificationLine(text, Strings.Down, NotificationStatus.Down);
    }

    #endregion
}
