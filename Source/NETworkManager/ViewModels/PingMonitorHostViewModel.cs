using log4net;
using NETworkManager.Converters;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Network;
using NETworkManager.Notifications;
using NETworkManager.Profiles;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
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
    private readonly List<(PingMonitorViewModel Host, bool IsUp)> _pendingStatusChanges = [];

    private readonly DispatcherTimer _notificationTimer;

    /// <summary>
    ///     Delays filtering the hosts while the user is typing (see <see cref="HostsSearch" />).
    /// </summary>
    private readonly SearchDelay _hostsSearchDelay;

    /// <summary>
    ///     Interval of the summary / filter updates after status changes, see <see cref="ScheduleStatusUpdate" />.
    /// </summary>
    private static readonly TimeSpan StatusUpdateInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>
    ///     Updates the summaries (and the status filter) after status changes, see <see cref="ScheduleStatusUpdate" />.
    /// </summary>
    private readonly DispatcherTimer _statusUpdateTimer;

    /// <summary>
    ///     Filters the hosts again after a hostname was resolved while a search is set - not on every change (a refresh
    ///     rebuilds the whole list with the charts).
    /// </summary>
    private readonly DispatcherTimer _refilterTimer;

    /// <summary>
    ///     Groups collapsed by the user. The group containers are created again when the hosts are filtered, so the
    ///     state is kept here.
    /// </summary>
    private readonly HashSet<string> _collapsedGroups = [];

    /// <summary>
    ///     Result of the filter per host (last refresh) and the hosts whose status changed since the last update: the
    ///     list is only filtered again if a status change shows or hides a host.
    /// </summary>
    private readonly Dictionary<PingMonitorViewModel, bool> _shownHosts = [];

    private readonly HashSet<PingMonitorViewModel> _statusChangedHosts = [];

    /// <summary>
    ///     Gets or sets the search text (title, IP address, hostname, group). The hosts are filtered after a short delay.
    /// </summary>
    public string HostsSearch
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;

            _hostsSearchDelay.Restart();

            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Gets or sets a value indicating whether the hosts that are up (and pending hosts) are shown (status filter). Only the display is filtered,
    ///     hidden hosts keep being pinged.
    /// </summary>
    public bool ShowUp
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();

            ApplyFilter();
        }
    } = true;

    /// <summary>
    ///     Gets or sets a value indicating whether the hosts that are down (and pending hosts) are shown (status filter). Only the display is filtered,
    ///     hidden hosts keep being pinged.
    /// </summary>
    public bool ShowDown
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();

            ApplyFilter();
        }
    } = true;

    /// <summary>
    ///     Gets or sets a value indicating whether the paused hosts are shown (status filter). Only the display is filtered,
    ///     hidden hosts keep being pinged.
    /// </summary>
    public bool ShowPaused
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();

            ApplyFilter();
        }
    } = true;

    /// <summary>
    ///     Gets a value indicating whether hosts are monitored but none matches the search / status filter.
    /// </summary>
    public bool IsNothingFound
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
    ///     Gets the number of monitored hosts (all hosts, also the ones hidden by the filter).
    /// </summary>
    public int HostsTotal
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
    ///     Gets the number of hosts that are up (all hosts, also the ones hidden by the filter).
    /// </summary>
    public int HostsUp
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
    ///     Gets the number of hosts that are down (all hosts, also the ones hidden by the filter).
    /// </summary>
    public int HostsDown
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
    ///     Gets the number of paused hosts (all hosts, also the ones hidden by the filter).
    /// </summary>
    public int HostsPaused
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
    ///     Gets the methods to check the hosts with (drop-down of the input).
    /// </summary>
    public IReadOnlyList<HostMonitorMethod> HostMonitorMethods { get; } =
        [HostMonitorMethod.ICMP, HostMonitorMethod.TCP, HostMonitorMethod.HTTP];

    private HostMonitorMethod _method = SettingsManager.Current.PingMonitor_Method;

    /// <summary>
    ///     Gets or sets the method of the checks of the hosts to add. The method used to add the hosts is remembered
    ///     (setting), it is the default of the next input. Switched by the user (drop-down), the input follows: hosts
    ///     become URLs for HTTP(S) and URLs hosts for ICMP / TCP (see <see cref="SetMethod" />).
    /// </summary>
    public HostMonitorMethod Method
    {
        get => _method;
        set => SetMethod(value, true);
    }

    /// <summary>
    ///     Sets the method of the checks.
    /// </summary>
    /// <param name="value">Method.</param>
    /// <param name="convertInput">Convert the input to the method (switched by the user), false if the input is set
    ///     with the method (profile, history, other tools).</param>
    private void SetMethod(HostMonitorMethod value, bool convertInput)
    {
        if (value == _method)
            return;

        var previous = _method;

        // The input as shown (an input that is invalid for the previous protocol never reached Host)
        var input = _hostText ?? Host;

        _method = value;
        OnPropertyChanged(nameof(Method));
        OnPropertyChanged(nameof(IsTcp));
        OnPropertyChanged(nameof(IsHttp));

        // Only if every entry converts (e.g. not a subnet), not while hosts are added
        // The input of a profile switched to HTTP(S): the URL of the profile
        if (convertInput && !IsRunning && !IsCanceling && value == HostMonitorMethod.HTTP &&
            _profileUrl is { } profileUrl && profileUrl.Host == input && !string.IsNullOrEmpty(profileUrl.Url))
        {
            if (_groupHost == input)
                _groupHost = profileUrl.Url;

            if (_profileHttpOptions is { } options && options.Host == input)
                _profileHttpOptions = (profileUrl.Url, options.Options);

            if (_profilePort is { } profilePort && profilePort.Host == input)
                _profilePort = (profileUrl.Url, profilePort.Port);

            Host = profileUrl.Url;

            return;
        }

        if (convertInput && !IsRunning && !IsCanceling &&
            PingMonitorHostHelper.TryConvertInput(input, previous, value,
                previous == HostMonitorMethod.TCP &&
                PingMonitorPortProfile.TryResolvePort(Port, SettingsManager.Current.PingMonitor_PortProfiles,
                    out var tcpPort)
                    ? tcpPort
                    : null, out var converted, out var port))
        {
            // The group, the URL and the HTTP options of a profile stay with its converted input (e.g. its URL
            // "https://pve-01:8006/health" -> ICMP "pve-01" -> HTTP(S) the URL again, not "https://pve-01")
            if (_groupHost == input)
                _groupHost = converted;

            if (_profileUrl is { } profileUrlToConvert &&
                (profileUrlToConvert.Host == input ||
                 previous == HostMonitorMethod.HTTP && profileUrlToConvert.Url == input))
                _profileUrl = (converted, profileUrlToConvert.Url);

            if (_profileHttpOptions is { } profileOptions && profileOptions.Host == input)
                _profileHttpOptions = (converted, profileOptions.Options);

            if (_profilePort is { } profilePortToConvert && profilePortToConvert.Host == input)
                _profilePort = (converted, profilePortToConvert.Port);

            if (_portWarning is { } portWarningToConvert && portWarningToConvert.Host == input)
                _portWarning = (converted, portWarningToConvert.Port, portWarningToConvert.Message);

            Host = converted;

            if (port is { } urlPort)
                Port = urlPort.ToString(CultureInfo.InvariantCulture);

            SetProfilePort(value, converted);

            return;
        }

        // Switched by the user: the input as shown is validated for the method (hosts or URLs) - not the last valid
        // input. Set by code (profile, history, other tools): the input was just set, it is only validated again.
        if (convertInput && Host != input)
            Host = input;
        else
            OnPropertyChanged(nameof(Host));

        if (convertInput && !IsRunning && !IsCanceling)
            SetProfilePort(value, input);
    }

    /// <summary>
    ///     Sets the port of the TCP options of the profile (or its group) if the protocol of its input was switched to
    ///     TCP (it wins over the port of a converted URL).
    /// </summary>
    /// <param name="method">Method the protocol was switched to.</param>
    /// <param name="host">Input after the switch.</param>
    private void SetProfilePort(HostMonitorMethod method, string host)
    {
        if (method == HostMonitorMethod.TCP && _profilePort is { } profilePort && profilePort.Host == host)
            Port = profilePort.Port;
    }

    /// <summary>
    ///     Gets whether the hosts are checked with TCP (the ports input is enabled).
    /// </summary>
    public bool IsTcp => Method == HostMonitorMethod.TCP;

    /// <summary>
    ///     Gets whether URLs are checked with HTTP(S) (the input takes URLs, a pasted URL is not converted to its host).
    /// </summary>
    public bool IsHttp => Method == HostMonitorMethod.HTTP;

    /// <summary>
    ///     Text of the host input as shown, also if it is invalid for the protocol (the binding of <see cref="Host" />
    ///     only gets valid input). Set by the view; used when the protocol is switched, so the shown text is converted
    ///     (not the last valid input, e.g. "https" while "https://example.com" is typed with ICMP).
    /// </summary>
    private string _hostText;

    /// <summary>
    ///     Sets the text of the host input as shown (see <see cref="_hostText" />).
    /// </summary>
    /// <param name="text">Text of the input.</param>
    public void SetHostText(string text)
    {
        _hostText = text;
    }

    /// <summary>
    ///     Options of the HTTP checks of the profile (or its group) for the next start, null for the settings. Only used
    ///     while the input of the profile is unchanged; cleared when another input is set.
    /// </summary>
    private (string Host, HttpCheckOptions Options)? _profileHttpOptions;

    /// <summary>
    ///     URL of the profile that was added with ICMP / TCP (its host in the input), used if the protocol is switched to
    ///     HTTP(S) (e.g. "https://{{Host}}:8006/health" -> "https://pve-01:8006/health" instead of "https://pve-01").
    /// </summary>
    private (string Host, string Url)? _profileUrl;

    /// <summary>
    ///     Port of the TCP options of the profile (or its group) for its input, used for TCP, also if the protocol is
    ///     switched to TCP after the profile was selected. Cleared when another input is set.
    /// </summary>
    private (string Host, string Port)? _profilePort;

    private readonly InputSuggestions _portSuggestions = InputSuggestions.ForPingMonitorPort();

    /// <summary>
    ///     Gets the port profiles and the port history for the port input (grouped).
    /// </summary>
    public ICollectionView PortSuggestions => _portSuggestions.View;

    /// <summary>
    ///     Gets the names of the port profiles for the Tab completion of the port input.
    /// </summary>
    public IEnumerable<string> PortProfileNames => _portSuggestions.ProfileNames;

    /// <summary>
    ///     Gets or sets the port of the TCP checks: a port ("443" or "443/tcp") or the name of a port profile (e.g.
    ///     "HTTPS"). One port per host - the Ping Monitor is not a port scanner. Starts with the last port.
    /// </summary>
    public string Port
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GetLastPort();

    /// <summary>
    ///     Gets the port the last TCP hosts were added with (also a port profile and without a history), the default
    ///     (443) if it no longer resolves (e.g. a deleted port profile).
    /// </summary>
    private static string GetLastPort()
    {
        var lastPort = SettingsManager.Current.PingMonitor_LastPort;

        return PingMonitorPortProfile.TryResolvePort(lastPort, SettingsManager.Current.PingMonitor_PortProfiles, out _)
            ? lastPort
            : GlobalStaticConfiguration.PingMonitor_Port;
    }

    /// <summary>
    ///     Warning for the next start: the port profile of the profile was not found, its saved port is used. Only shown
    ///     while the host and port of the profile are unchanged; cleared when another input is set.
    /// </summary>
    private (string Host, string Port, string Message)? _portWarning;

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
        // A renamed port profile (removed and added again with the same ID) keeps its place in the port input
        SettingsManager.Current.PingMonitor_PortProfiles.CollectionChanged += PingMonitorPortProfiles_CollectionChanged;

        // Host history
        HostHistoryView = CollectionViewSource.GetDefaultView(SettingsManager.Current.PingMonitor_HostHistory);

        // Hosts
        HostsView = CollectionViewSource.GetDefaultView(Hosts);
        HostsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(PingMonitorView.Group)));
        HostsView.SortDescriptions.Add(new SortDescription(nameof(PingMonitorView.Group), ListSortDirection.Ascending));
        HostsView.Filter = o =>
        {
            if (o is not PingMonitorView host)
                return false;

            var shown = MatchesFilter(host.ViewModel);

            // Remembered to filter again only if a status change changes it (see StatusUpdateTimer_Tick)
            _shownHosts[host.ViewModel] = shown;

            return shown;
        };
        Hosts.CollectionChanged += Hosts_CollectionChanged;

        _hostsSearchDelay = new SearchDelay(GlobalStaticConfiguration.SearchDispatcherTimerTimeSpan, ApplyFilter);

        _statusUpdateTimer = new DispatcherTimer { Interval = StatusUpdateInterval };
        _statusUpdateTimer.Tick += StatusUpdateTimer_Tick;

        _refilterTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _refilterTimer.Tick += (_, _) =>
        {
            _refilterTimer.Stop();
            ApplyFilter();
        };

        UpdateSummary();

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
        return !DialogHelper.IsAnyDialogOpen() && !IsProfileSearching && SelectedProfile != null;
    }

    private void PingProfileAction()
    {
        AddHost(SelectedProfile, StartProfile);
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
    public ICommand StartGroupCommand => new RelayCommand(StartGroupAction, _ => !DialogHelper.IsAnyDialogOpen());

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

    /// <summary>
    ///     Gets the command to filter right away (Enter in the search box).
    /// </summary>
    public ICommand ApplyHostsSearchCommand => _hostsSearchDelay.ApplyCommand;

    /// <summary>
    ///     Gets the command to clear the search and the status filter (all hosts are shown again).
    /// </summary>
    public ICommand ClearHostsFilterCommand => new RelayCommand(_ => ClearHostsFilterAction());

    private void ClearHostsFilterAction()
    {
        // Filtered once at the end, not by every setter
        _isClearingFilter = true;

        HostsSearch = string.Empty;
        ShowUp = true;
        ShowDown = true;
        ShowPaused = true;

        _isClearingFilter = false;

        // Also stops the delay of the search
        _hostsSearchDelay.Apply();
    }

    /// <summary>
    ///     Set while the filter is cleared (see <see cref="ClearHostsFilterAction" />): the setters don't filter.
    /// </summary>
    private bool _isClearingFilter;

    /// <summary>
    ///     Gets the command to resume all paused hosts.
    /// </summary>
    public ICommand ResumeAllCommand => new RelayCommand(_ => ResumeAllAction(),
        _ => !DialogHelper.IsAnyDialogOpen() && Hosts.Any(x => !x.IsRunning));

    private void ResumeAllAction()
    {
        foreach (var host in Hosts.Where(x => !x.IsRunning))
            host.Start();
    }

    /// <summary>
    ///     Gets the command to pause all running hosts.
    /// </summary>
    public ICommand PauseAllCommand => new RelayCommand(_ => PauseAllAction(), _ => Hosts.Any(x => x.IsRunning));

    private void PauseAllAction()
    {
        foreach (var host in Hosts.Where(x => x.IsRunning))
            host.Stop();
    }

    /// <summary>
    ///     Gets the command to close all hosts (with a confirmation for more than one host).
    /// </summary>
    public ICommand CloseAllCommand => new RelayCommand(_ => { _ = CloseAllAction(); },
        _ => Hosts.Count > 0 && !DialogHelper.IsAnyDialogOpen());

    private async Task CloseAllAction()
    {
        if (Hosts.Count > 1 && !await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
                Strings.CloseAll, string.Format(Strings.CloseAllHostsMessage, Hosts.Count.ToString("N0")),
                ChildWindowIcon.Question, Strings.CloseAll))
            return;

        foreach (var host in Hosts.ToList())
            RemoveHost(host);
    }

    /// <summary>
    ///     Gets the command to expand the charts of all shown hosts.
    /// </summary>
    public ICommand ExpandAllCommand => new RelayCommand(_ => SetHostViewsExpanded(null, true), _ => Hosts.Count > 0);

    /// <summary>
    ///     Gets the command to collapse the charts of all shown hosts.
    /// </summary>
    public ICommand CollapseAllCommand => new RelayCommand(_ => SetHostViewsExpanded(null, false), _ => Hosts.Count > 0);

    /// <summary>
    ///     Gets the command to expand the charts of the shown hosts of a group.
    /// </summary>
    public ICommand ExpandGroupCommand => new RelayCommand(group => SetHostViewsExpanded(group?.ToString(), true));

    /// <summary>
    ///     Gets the command to collapse the charts of the shown hosts of a group.
    /// </summary>
    public ICommand CollapseGroupCommand => new RelayCommand(group => SetHostViewsExpanded(group?.ToString(), false));

    /// <summary>
    ///     Expands / collapses the charts of the shown hosts (the setting "Expand host view" is not changed, it is the
    ///     default for new hosts).
    /// </summary>
    /// <param name="group">Group of the hosts, null for all groups.</param>
    /// <param name="expanded">Expand or collapse.</param>
    private void SetHostViewsExpanded(string group, bool expanded)
    {
        foreach (var host in HostsView.Cast<PingMonitorView>().Where(x => group == null || x.Group == group))
            host.ViewModel.ExpandHostView = expanded;
    }

    #endregion

    #region Methods

    /// <summary>
    ///     Checks whether a host is shown with the search and the status filter.
    /// </summary>
    private bool MatchesFilter(PingMonitorViewModel host)
    {
        return PingMonitorHostFilter.Matches(host, ShowUp, ShowDown, ShowPaused, HostsSearch, host.Title,
            host.ShownIPAddress?.ToString(), host.Hostname, host.Group, host.MethodText);
    }

    /// <summary>
    ///     Filters the hosts with the search and the status filter.
    /// </summary>
    private void ApplyFilter()
    {
        if (_isClearingFilter)
            return;

        _refilterTimer.Stop();

        HostsView.Refresh();

        UpdateIsNothingFound();
    }

    private void UpdateIsNothingFound()
    {
        IsNothingFound = Hosts.Count > 0 && HostsView.IsEmpty;
    }

    /// <summary>
    ///     Updates the counters of all hosts (not only the shown ones). Pending hosts are counted in the total only.
    /// </summary>
    private void UpdateSummary()
    {
        var up = 0;
        var down = 0;
        var paused = 0;

        foreach (var host in Hosts)
        {
            if (!host.IsRunning)
                paused++;
            else if (host.IsPending)
                continue;
            else if (host.IsReachable)
                up++;
            else
                down++;
        }

        HostsTotal = Hosts.Count;
        HostsUp = up;
        HostsDown = down;
        HostsPaused = paused;
    }

    /// <summary>
    ///     Gets whether a group is expanded (shown with its hosts), see <see cref="SetGroupExpanded" />.
    /// </summary>
    /// <param name="group">Name of the group.</param>
    /// <returns>False if the user collapsed the group.</returns>
    public bool IsGroupExpanded(string group)
    {
        return !_collapsedGroups.Contains(group);
    }

    /// <summary>
    ///     Keeps the state of a group expanded / collapsed by the user (the group is shown again with this state after
    ///     the hosts were filtered).
    /// </summary>
    /// <param name="group">Name of the group.</param>
    /// <param name="expanded">Expanded or collapsed.</param>
    public void SetGroupExpanded(string group, bool expanded)
    {
        if (expanded)
            _collapsedGroups.Remove(group);
        else
            _collapsedGroups.Add(group);
    }

    /// <summary>
    ///     Adds the host(s) and starts the ping monitor.
    /// </summary>
    /// <param name="host">Host(s) to ping.</param>
    /// <param name="start">Starts the ping monitor. If false, the host is only filled in.</param>
    /// <param name="port">Port or port profile of a TCP check (e.g. the run command "ping host 443"), null for ICMP
    ///     (the run command "ping host" and the other tools).</param>
    public void AddHost(string host, bool start = true, string port = null)
    {
        if (!SetHost(host))
            return;

        // A port: TCP; only http(s) URLs (e.g. "ping https://borntoberoot.net/health"): HTTP(S); otherwise ICMP
        if (!string.IsNullOrWhiteSpace(port))
        {
            SetMethod(HostMonitorMethod.TCP, false);
            Port = port;
        }
        else
        {
            SetMethod(HttpUrlHelper.TryParseList(host, out _) ? HostMonitorMethod.HTTP : HostMonitorMethod.ICMP, false);
        }

        if (start)
            _ = Start();
    }

    /// <summary>
    ///     Adds the host(s) of the profile to its group and starts the ping monitor.
    /// </summary>
    /// <param name="profile">Profile to ping.</param>
    /// <param name="start">Starts the ping monitor. If false, the host is only filled in.</param>
    public void AddHost(ProfileInfo profile, bool start = true)
    {
        // Protocol of the profile or of its group (if overridden), otherwise the input is kept (like the DNS server of
        // DNS Lookup)
        var method = NETworkManager.Profiles.Application.PingMonitor.GetMethod(profile);

        // HTTP(S): the URL of the profile ("https://" + the host if it has none)
        var isHttp = (method ?? Method) == HostMonitorMethod.HTTP;

        if (!SetHost(isHttp ? NETworkManager.Profiles.Application.PingMonitor.GetUrl(profile) : profile.PingMonitor_Host,
                profile.Group))
            return;

        if (method is { } profileMethod)
            SetMethod(profileMethod, false);

        // Its URL if the protocol is switched to HTTP(S) before the start, also back to HTTP(S) after a switch to ICMP /
        // TCP (the host of a converted URL is set in SetMethod)
        _profileUrl = (isHttp ? null : Host, NETworkManager.Profiles.Application.PingMonitor.GetUrl(profile));

        // Options of the HTTP checks of the profile or its group, otherwise the settings (also if the protocol is
        // switched to HTTP(S) before the start, see SetMethod)
        if (NETworkManager.Profiles.Application.PingMonitor.GetHttpOptionsOverride(profile) is { } httpOptions)
            _profileHttpOptions = (Host, httpOptions);

        // Port of the TCP options of the profile or its group, otherwise the port of the input is kept (also with the
        // protocol TCP). Used for TCP, also if the protocol is switched to TCP before the start (see SetMethod). A port
        // profile that can't be found and no saved port: the port has to be entered (validation)
        var port = NETworkManager.Profiles.Application.PingMonitor.GetPort(profile, out var portProfileNotFound);

        if (port != null || portProfileNotFound)
        {
            _profilePort = (Host, port ?? string.Empty);

            if (Method == HostMonitorMethod.TCP)
                Port = port ?? string.Empty;
        }

        // The saved port is used: say so
        _portWarning = portProfileNotFound && port != null
            ? (Host, port, Strings.PingMonitorPortProfileOfProfileNotFoundMessage)
            : null;

        if (start)
            _ = Start();
    }

    /// <summary>
    ///     Port profile that was removed last (a rename removes it and adds it again with the same ID).
    /// </summary>
    private PingMonitorPortProfileInfo _removedPortProfile;

    private void PingMonitorPortProfiles_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Remove && e.OldItems is [PingMonitorPortProfileInfo removed])
        {
            _removedPortProfile = removed;
            return;
        }

        if (e.Action == NotifyCollectionChangedAction.Add && e.NewItems is [PingMonitorPortProfileInfo added] &&
            _removedPortProfile is { } old && old.Id == added.Id && !IsRunning &&
            string.Equals(Port?.Trim(), old.Name?.Trim(), StringComparison.OrdinalIgnoreCase))
            Port = added.Name;

        _removedPortProfile = null;
    }

    /// <summary>
    ///     Sets the protocol and port a host of the history was last added with (the host was selected from the
    ///     history). A host without saved options keeps the current protocol and port.
    /// </summary>
    /// <param name="host">Host as in the history.</param>
    public void ApplyHostHistory(string host)
    {
        if (IsRunning || IsCanceling)
            return;

        if (HostHistoryOptions.Find(SettingsManager.Current.PingMonitor_HostHistoryOptions, host) is not { } options)
            return;

        // The picked entry (e.g. a URL picked while the protocol is ICMP): the binding doesn't set an input that is
        // invalid for the current protocol, so it is set here, then validated with its protocol
        _hostText = host;
        Host = host;

        SetMethod(options.Method, false);

        // A port profile that was renamed or deleted since keeps the current port
        if (options.Method == HostMonitorMethod.TCP &&
            PingMonitorPortProfile.TryResolvePort(options.Port, SettingsManager.Current.PingMonitor_PortProfiles, out _))
            Port = options.Port;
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

        // A warning / HTTP options of a previous profile don't apply to the new input (set again by
        // AddHost(ProfileInfo))
        _portWarning = null;
        _profileHttpOptions = null;
        _profileUrl = null;
        _profilePort = null;

        Host = host;
        _hostText = host;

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

        // The method and port when the start was requested (they can be changed while the hosts are resolved)
        var method = Method;
        var portInput = Port;

        // The warning of the profile applies to its port only
        var portWarning = _portWarning is { } warning && warning.Host == input && warning.Port == portInput
            ? warning.Message
            : null;
        _portWarning = null;

        // HTTP(S): URLs instead of hosts
        if (method == HostMonitorMethod.HTTP)
        {
            var httpOptions = _profileHttpOptions is { } profileOptions && profileOptions.Host == input
                ? profileOptions.Options
                : null;
            _profileHttpOptions = null;

            await StartHttp(input, group, httpOptions);

            return;
        }

        // TCP: one port (a port profile is replaced by its port); ICMP has no port (0). The input is validated, but a
        // port profile may have been renamed or deleted since.
        var port = 0;

        if (method == HostMonitorMethod.TCP &&
            !PingMonitorPortProfile.TryResolvePort(portInput, SettingsManager.Current.PingMonitor_PortProfiles, out port))
        {
            StatusMessage = Strings.EnterValidPortOrPortProfile;
            StatusMessageLevel = StatusLevel.Error;
            IsStatusMessageDisplayed = true;

            return;
        }

        // Refuse inputs that can't get below the limit (e.g. 10.0.0.0/8) before they are resolved (memory, time). The
        // limits of the Ping Monitor are checked after the exclusions and the already monitored hosts were removed
        // (see below), so e.g. a /16 with exclusions is still possible.
        long hostCount;

        try
        {
            hostCount = HostRangeHelper.GetHostCount(HostRangeHelper.CreateListFromInput(input));
        }
        catch (Exception ex)
        {
            Log.Error("Error while counting the hosts", ex);

            StatusMessage = Strings.EnterValidHosts;
            StatusMessageLevel = StatusLevel.Error;
            IsStatusMessageDisplayed = true;

            return;
        }

        if (hostCount > GlobalStaticConfiguration.PingMonitor_MaxInputHostCount)
        {
            // Replaces the messages of the previous start
            IsStatusMessageDisplayed = false;
            ShowTooManyHostsMessage(hostCount);

            return;
        }

        IsStatusMessageDisplayed = false;
        IsRunning = true;

        if (portWarning != null)
            AddStatusMessage(portWarning, StatusLevel.Warning);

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

        // Hosts already monitored in the group with the method and port are skipped (the same IP address in another
        // group, with another method or port is added)
        var (hostsToAdd, alreadyMonitored) = PingMonitorHostHelper.SplitAlreadyMonitored(hosts.hosts, [port],
            Hosts.Where(x => x.Group == group && x.ViewModel.Method == method)
                .Select(x => (x.ViewModel.IPAddress, x.ViewModel.Port)));

        // Every host is pinged continuously and has its own chart: refuse too many hosts (e.g. a /16) instead of
        // freezing the application and ask before adding many - counted without the exclusions and the already
        // monitored hosts. The input is kept to correct it.
        if (hostsToAdd.Count > GlobalStaticConfiguration.PingMonitor_MaxHostCount)
        {
            ShowTooManyHostsMessage(hostsToAdd.Count);

            IsCanceling = false;
            IsRunning = false;

            return;
        }

        // The ping command can't be executed while the dialog is open (Ping_CanExecute)
        if (hostsToAdd.Count > GlobalStaticConfiguration.PingMonitor_ConfirmHostCount &&
            !await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow, Strings.PingMonitor,
                string.Format(Strings.PingMonitorManyHostsMessage, hostsToAdd.Count.ToString("N0")),
                ChildWindowIcon.Warn, Strings.Add))
        {
            IsCanceling = false;
            IsRunning = false;

            return;
        }

        // Add host(s) to history, with the protocol and port (restored when the host is selected from the history)
        ListHelper.Modify(SettingsManager.Current.PingMonitor_HostHistory, input,
            SettingsManager.Current.General_HistoryListEntries);

        HostHistoryOptions.Set(SettingsManager.Current.PingMonitor_HostHistoryOptions,
            SettingsManager.Current.PingMonitor_HostHistory,
            new PingMonitorHostHistoryInfo(input, method, method == HostMonitorMethod.TCP ? portInput.Trim() : null));

        // Remember the method (default of the next input) and the port (history; a port profile is already in the list,
        // like the ports of the Port Scanner)
        SettingsManager.Current.PingMonitor_Method = method;

        if (method == HostMonitorMethod.TCP)
        {
            // A port as number ("443/tcp" -> "443", one entry per port), a port profile as entered
            var portEntry = PingMonitorPortProfile.TryParsePort(portInput, out var parsedPort)
                ? parsedPort.ToString(CultureInfo.InvariantCulture)
                : portInput.Trim();

            SettingsManager.Current.PingMonitor_LastPort = portEntry;

            if (PingMonitorPortProfile.FindByName(SettingsManager.Current.PingMonitor_PortProfiles, portEntry) == null)
                ListHelper.Modify(SettingsManager.Current.PingMonitor_PortHistory, portEntry,
                    SettingsManager.Current.General_HistoryListEntries);
        }

        if (alreadyMonitored.Count > 0)
            AddStatusMessage(
                $"{Strings.TheFollowingHostsAreAlreadyMonitoredInThisGroup} {string.Join(", ", alreadyMonitored.Select(x => NotificationLine.JoinText(NotificationLine.FormatHost(x.host.ipAddress, x.host.hostname), method == HostMonitorMethod.TCP ? PingMonitorPortProfile.Format(x.port) : null)))}",
                StatusLevel.None);

        // Add host(s) to list and start the ping
        foreach (var hostView in hostsToAdd.Select(x =>
                     new PingMonitorView(Guid.NewGuid(), RemoveHostByGuid, x.host, group, method, x.port)))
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

        // Also if every host was already monitored (nothing to correct). The URL and HTTP options of the profile are
        // used up with its input.
        Host = string.Empty;
        _group = null;
        _groupHost = null;
        _profileUrl = null;
        _profilePort = null;
        _profileHttpOptions = null;

        IsCanceling = false;
        IsRunning = false;
    }

    /// <summary>
    ///     Adds the URL(s) of the input (HTTP checks) and starts them. The names are not resolved here: the HTTP client
    ///     resolves them on every new connection, the IP address it connected to is shown by the host.
    /// </summary>
    /// <param name="input">URL(s) of the input.</param>
    /// <param name="group">Group to add the hosts to.</param>
    /// <param name="httpOptions">Options of the profile or its group, null for the settings.</param>
    private async Task StartHttp(string input, string group, HttpCheckOptions httpOptions)
    {
        if (!HttpUrlHelper.TryParseList(input, out var urls))
        {
            StatusMessage = Strings.EnterValidUrls;
            StatusMessageLevel = StatusLevel.Error;
            IsStatusMessageDisplayed = true;

            return;
        }

        IsStatusMessageDisplayed = false;
        IsRunning = true;

        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = new CancellationTokenSource();

        // URLs already monitored in the group are skipped (the same URL in another group is added)
        var (urlsToAdd, alreadyMonitored) = PingMonitorHostHelper.SplitAlreadyMonitored(urls,
            Hosts.Where(x => x.Group == group && x.ViewModel.Url != null).Select(x => x.ViewModel.Url));

        if (urlsToAdd.Count > GlobalStaticConfiguration.PingMonitor_MaxHostCount)
        {
            ShowTooManyHostsMessage(urlsToAdd.Count);

            // The input is kept to be corrected: so are the options of its profile (like on cancel below)
            if (httpOptions != null)
                _profileHttpOptions = (input, httpOptions);

            IsRunning = false;

            return;
        }

        if (alreadyMonitored.Count > 0)
            AddStatusMessage(
                $"{Strings.TheFollowingHostsAreAlreadyMonitoredInThisGroup} {string.Join(", ", alreadyMonitored)}",
                StatusLevel.None);

        // No name resolution here: the request resolves the name (also a name only the proxy can resolve), the IP
        // address it connected to is shown by the host (tooltip of the title)
        var toAdd = urlsToAdd.Select(url => (url, hostname: url.HostNameType == UriHostNameType.IPv6
            ? url.IdnHost.Trim('[', ']')
            : url.IdnHost)).ToList();

        // Every URL is already monitored: nothing to add, nothing to correct
        if (toAdd.Count == 0)
        {
            Host = string.Empty;
            _group = null;
            _groupHost = null;
            _profileUrl = null;
            _profilePort = null;

            IsCanceling = false;
            IsRunning = false;

            return;
        }

        // Ask before adding many URLs, like many hosts (the ping command can't be executed while the dialog is open)
        if (toAdd.Count > GlobalStaticConfiguration.PingMonitor_ConfirmHostCount &&
            !await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow, Strings.PingMonitor,
                string.Format(Strings.PingMonitorManyHostsMessage, toAdd.Count.ToString("N0")),
                ChildWindowIcon.Warn, Strings.Add))
        {
            if (httpOptions != null)
                _profileHttpOptions = (input, httpOptions);

            IsCanceling = false;
            IsRunning = false;

            return;
        }

        // Add the URL(s) to the history, with the protocol (restored when the entry is selected from the history)
        ListHelper.Modify(SettingsManager.Current.PingMonitor_HostHistory, input,
            SettingsManager.Current.General_HistoryListEntries);

        HostHistoryOptions.Set(SettingsManager.Current.PingMonitor_HostHistoryOptions,
            SettingsManager.Current.PingMonitor_HostHistory,
            new PingMonitorHostHistoryInfo(input, HostMonitorMethod.HTTP, null));

        SettingsManager.Current.PingMonitor_Method = HostMonitorMethod.HTTP;

        foreach (var (url, hostname) in toAdd)
        {
            if (_cancellationTokenSource.IsCancellationRequested)
            {
                // The input is kept: the rest is added with the options of its profile on the next start
                if (httpOptions != null)
                    _profileHttpOptions = (input, httpOptions);

                UserHasCanceled();

                return;
            }

            // Without an IP address (see above); the host of the URL as hostname (no PTR lookup)
            var hostView = new PingMonitorView(Guid.NewGuid(), RemoveHostByGuid, (null, hostname), group,
                HostMonitorMethod.HTTP, 0, url, httpOptions);

            Hosts.Add(hostView);
            hostView.Start();

            await Task.Delay(25);
        }

        Host = string.Empty;
        _group = null;
        _groupHost = null;
        _profileUrl = null;
        _profilePort = null;

        IsCanceling = false;
        IsRunning = false;
    }

    /// <summary>
    ///     Shows that too many hosts were entered (maximum <see cref="GlobalStaticConfiguration.PingMonitor_MaxHostCount" />).
    /// </summary>
    /// <param name="hostCount">Number of hosts of the input.</param>
    private void ShowTooManyHostsMessage(long hostCount)
    {
        AddStatusMessage(string.Format(Strings.PingMonitorTooManyHostsMessage, hostCount.ToString("N0"),
            GlobalStaticConfiguration.PingMonitor_MaxHostCount.ToString("N0")), StatusLevel.Error);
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
    ///     sync with <see cref="Hosts"/>, and schedules the update of <see cref="HostsChangeVersion"/> so the
    ///     per-group summary (<see cref="PingMonitorGroupSummaryConverter"/>) re-evaluates.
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
                _pendingStatusChanges.RemoveAll(x => x.Host == host.ViewModel);
                _shownHosts.Remove(host.ViewModel);
                _statusChangedHosts.Remove(host.ViewModel);

                // The last host of a group was closed: a group with this name added later is expanded again
                if (!Hosts.Any(x => x.Group == host.Group))
                    _collapsedGroups.Remove(host.Group);
            }

        // Many hosts are added one after the other (a range) - updated at most every StatusUpdateInterval
        ScheduleStatusUpdate();
    }

    /// <summary>
    ///     Schedules the update of the summaries when a host's reachability, pending or running state changes (and
    ///     drops a pending notification of a host that was paused / started again); filters again when a hostname
    ///     was resolved while a search is set.
    /// </summary>
    /// <remarks>
    ///     The state of a host is only changed on the UI thread (see
    ///     <see cref="PingMonitorViewModel"/>), so this handler is never called concurrently.
    /// </remarks>
    private void HostViewModel_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(PingMonitorViewModel.IsReachable) or nameof(PingMonitorViewModel.IsPending):
                if (sender is PingMonitorViewModel changedHost)
                    _statusChangedHosts.Add(changedHost);

                ScheduleStatusUpdate();
                break;
            case nameof(PingMonitorViewModel.IsRunning):
                if (sender is PingMonitorViewModel host)
                {
                    // Paused or started again: a pending notification of the old status is dropped
                    _pendingStatusChanges.RemoveAll(x => x.Host == host);
                    _statusChangedHosts.Add(host);
                }

                ScheduleStatusUpdate();
                break;
            // The PTR record was resolved after the host was added: the search may match it now
            // An HTTP host gets its IP address with the first connection
            case nameof(PingMonitorViewModel.Title) or nameof(PingMonitorViewModel.Hostname)
                or nameof(PingMonitorViewModel.ShownIPAddress):
                if (!string.IsNullOrWhiteSpace(HostsSearch) && !_refilterTimer.IsEnabled)
                    _refilterTimer.Start();
                break;
        }
    }

    /// <summary>
    ///     Updates the group summaries, the counters and (with a status filter) the filter at most every
    ///     <see cref="StatusUpdateInterval" /> - not for every status change: thousands of hosts change their status
    ///     at once after they were added or an uplink outage, and every group summary counts all hosts.
    /// </summary>
    private void ScheduleStatusUpdate()
    {
        if (!_statusUpdateTimer.IsEnabled)
            _statusUpdateTimer.Start();
    }

    private void StatusUpdateTimer_Tick(object sender, EventArgs e)
    {
        _statusUpdateTimer.Stop();

        HostsChangeVersion++;

        UpdateSummary();

        // Filter again (a rebuild of the list with the charts) only if a status change shows or hides a host
        var refilter = _statusChangedHosts.Any(x =>
            _shownHosts.TryGetValue(x, out var shown) && shown != MatchesFilter(x));

        _statusChangedHosts.Clear();

        if (refilter)
            ApplyFilter();
        else
            UpdateIsNothingFound();
    }

    /// <summary>
    ///     Collects the status change of a host for the combined notification. A host that changes back before the
    ///     notification is shown (e.g. down and up again) is removed - its status is the same as before.
    /// </summary>
    private void HostViewModel_StatusChanged(object sender, EventArgs e)
    {
        if (sender is not PingMonitorViewModel host)
            return;

        // The status at the time of the change (the host may be paused / restarted before the notification is shown)
        if (_pendingStatusChanges.RemoveAll(x => x.Host == host) == 0)
            _pendingStatusChanges.Add((host, host.IsReachable));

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
    ///     line = IP address and status), several hosts one per line, the hosts that are down first; hosts that don't
    ///     fit (more than six lines) as "(+47 more) · Down". Only up = up, only down = down, both = up and down.
    /// </summary>
    /// <param name="changes">Hosts whose status changed, with the status at the time of the change.</param>
    private static void ShowStatusNotification(List<(PingMonitorViewModel Host, bool IsUp)> changes)
    {
        var showPopup = SettingsManager.Current.PingMonitor_ShowNotificationPopup;
        var playSound = SettingsManager.Current.PingMonitor_NotificationSound;

        if (changes.Count == 0 || (!showPopup && !playSound))
            return;

        var up = changes.Count(x => x.IsUp);
        var down = changes.Count - up;

        var status = NotificationStatusHelper.FromChanges(up, down, 0);

        NotificationInfo notification;

        if (changes.Count == 1)
        {
            var (host, isUp) = changes[0];

            notification = new NotificationInfo(ApplicationName.PingMonitor, status, host.NotificationHostDisplay,
                [GetNotificationLine(JoinNotificationText(host.NotificationIPAddress, host.NotificationPort), isUp)],
                SettingsManager.Current.PingMonitor_NotificationCloseTime);
        }
        else
        {
            // The hosts that are down first (what needs attention), then by IP address
            changes.Sort((x, y) => x.IsUp != y.IsUp
                ? x.IsUp.CompareTo(y.IsUp)
                : x.Host.IPAddress != null && y.Host.IPAddress != null
                    ? IPAddressHelper.CompareIPAddresses(x.Host.IPAddress, y.Host.IPAddress)
                    // HTTP (no fixed IP address): by the URL, after the hosts
                    : (x.Host.IPAddress == null).CompareTo(y.Host.IPAddress == null) is var order and not 0
                        ? order
                        : string.Compare(x.Host.NotificationHostDisplay, y.Host.NotificationHostDisplay,
                            StringComparison.OrdinalIgnoreCase));

            // "10.0.0.5 (server) · Down", the hosts that don't fit as "(+47 more) · Down"
            var lines = changes.Select(x => GetNotificationLine(
                x.Host.Url != null
                    ? x.Host.UrlText
                    : JoinNotificationText(
                        NotificationLine.FormatHost(x.Host.IPAddress, DNSClientHelper.SanitizeHostname(x.Host.Hostname)),
                        x.Host.NotificationPort),
                x.IsUp)).ToList();

            // The group if all hosts are in the same group, otherwise the tool
            var groups = changes.Select(x => x.Host.Group).Distinct().ToList();

            notification = new NotificationInfo(ApplicationName.PingMonitor, status,
                groups.Count == 1 ? groups[0] : Strings.PingMonitor, NotificationManager.LimitLines(lines),
                SettingsManager.Current.PingMonitor_NotificationCloseTime);
        }

        NotificationManager.Show(notification, showPopup, playSound);
    }

    /// <summary>
    ///     Joins the parts of a notification line ("10.0.0.5 (server) · 443/tcp"), null if all parts are empty.
    /// </summary>
    private static string JoinNotificationText(params string[] parts)
    {
        var text = NotificationLine.JoinText(parts);

        return text.Length > 0 ? text : null;
    }

    /// <summary>
    ///     Line of a notification with the status of the change (up / down).
    /// </summary>
    private static NotificationLine GetNotificationLine(string text, bool isUp)
    {
        return isUp
            ? new NotificationLine(text, Strings.Up, NotificationStatus.Up)
            : new NotificationLine(text, Strings.Down, NotificationStatus.Down);
    }

    #endregion
}
