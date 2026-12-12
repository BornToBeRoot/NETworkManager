using log4net;
using MahApps.Metro.Controls;
using MahApps.Metro.SimpleChildWindow;
using NETworkManager.Controls;
using NETworkManager.Localization;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Export;
using NETworkManager.Models.IPApi;
using NETworkManager.Models.Network;
using NETworkManager.Models.RDAP;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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
/// ViewModel for the Traceroute feature.
/// </summary>
public class TracerouteViewModel : ViewModelBase
{
    #region Variables
    private static readonly ILog Log = LogManager.GetLogger(typeof(TracerouteViewModel));

    private CancellationTokenSource _cancellationTokenSource;

    // Continuous mode: pings of the hops (thread pool), shown by the timer once per interval (not per ping)
    private readonly ConcurrentQueue<TracerouteSampleReceivedArgs> _samples = new();
    private DispatcherTimer _flushTimer;

    // Hops of the continuous mode by hop number - 1 (the route is fixed after the discovery)
    private TracerouteHopViewModel[] _monitoredHops = [];

    // Continuous mode: hostname and IP geolocation of every address looked up in this run (also of another address of
    // a hop), for a hop that answers with it later
    private readonly Dictionary<IPAddress, TracerouteAddressResolvedArgs> _resolvedAddresses = [];

    // The error of a failed ping was shown (once per run, e.g. not every second while the network is gone)
    private bool _sampleErrorIsShown;

    private readonly Guid _tabId;
    private bool _firstLoad = true;
    private bool _closed;
    private bool _isLoading;

    /// <summary>
    /// Gets or sets the host address or hostname to trace.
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
    /// Gets the collection view for the host history.
    /// </summary>
    public ICollectionView HostHistoryView { get; }

    // Mode of the profile, group or run command (see LoadSettings)
    private readonly TracerouteMode? _initialMode;

    /// <summary>
    ///     Modes of the drop-down.
    /// </summary>
    public IReadOnlyList<TracerouteMode> Modes { get; } = [TracerouteMode.Trace, TracerouteMode.Continuous];

    /// <summary>
    ///     Mode of the tab: trace once or continuously (read-only while running). A mode selected by the user is the
    ///     default of new tabs (last used).
    /// </summary>
    public TracerouteMode Mode
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Traceroute_Mode = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether a traceroute is currently running.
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
    /// Gets or sets a value indicating whether the trace is being canceled (until it has ended).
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
    /// Gets or sets the collection of traceroute hop results.
    /// </summary>
    public ObservableRangeCollection<TracerouteHopViewModel> Results
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    } = [];

    /// <summary>
    /// Gets the collection view for the traceroute results.
    /// </summary>
    public ICollectionView ResultsView { get; }

    /// <summary>
    /// Gets or sets the currently selected traceroute result hop.
    /// </summary>
    public TracerouteHopViewModel SelectedResult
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
    /// Gets or sets the list of currently selected traceroute result hops (for multi-selection). Observable: the map
    /// highlights the selected hops (the data grid changes the list in place).
    /// </summary>
    public IList SelectedResults
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    } = new ObservableRangeCollection<TracerouteHopViewModel>();

    private bool _ipGeolocationRateLimitIsReached;

    /// <summary>
    ///     The error of the IP geolocation was shown (once per trace, e.g. not for every hop while ip-api.com is down).
    /// </summary>
    private bool _ipGeolocationErrorIsShown;

    /// <summary>
    /// Gets or sets a value indicating whether the status message is displayed.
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
    /// Gets the status message to display.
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
    /// Gets the level of the status message (icon and color, the most severe of the appended messages).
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
 
    public bool ExpandMapView
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Traceroute_ExpandMapView = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets whether the map row (see TracerouteView's MapRow) should be shown at all. Requires
    /// both IP geolocation lookups and the map itself to be enabled in the settings - without
    /// geolocation, no hop ever has a resolved Lat/Lon to plot (see TracerouteMapControl.RedrawHops),
    /// so an always-empty map would just be confusing rather than useful. Computed rather than a
    /// regular settings-backed property like ExpandMapView above, since it only ever changes in
    /// response to a global settings change made elsewhere (the settings flyout) - see
    /// SettingsManager_PropertyChanged.
    /// </summary>
    public bool ShowMap =>
        SettingsManager.Current.Traceroute_CheckIPApiIPGeolocation && SettingsManager.Current.Traceroute_ShowMap;

    /// <summary>
    ///     Gets the time shown in the header of the route (see <see cref="StatusTimeFormat" />), null while a trace runs
    ///     or the route is discovered.
    /// </summary>
    public DateTime? StatusTime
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
    ///     Gets the text of <see cref="StatusTime" />: "Last trace at", "Running since" (continuous mode) or "Stopped at".
    /// </summary>
    public string StatusTimeFormat
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = Strings.LastTraceAtX;

    /// <summary>
    ///     Gets whether the continuous mode monitors the discovered hops (no progress bar: the hops show it is running).
    /// </summary>
    public bool IsMonitoring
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
    ///     Gets whether the hops in the list are from the continuous mode (statistics instead of the times of a trace).
    ///     Set when a run starts, so the columns don't change when the mode is changed afterwards.
    /// </summary>
    public bool IsContinuousResult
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
    ///     Path of the value the hop list is sorted by (a column, e.g. <c>Info.Statistics.PacketLoss</c>), per tab, not
    ///     saved. Default: the hop.
    /// </summary>
    public string SortPath
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = HopSortPath;

    /// <summary>
    ///     Gets whether the hop list is sorted descending (arrow of the sorted column).
    /// </summary>
    public bool SortDescending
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

    private const string HopSortPath = "Info.Hop";

    // Sort paths of the statistics of the continuous mode (e.g. Info.Statistics.PacketLoss)
    private const string StatisticsSortPathPrefix = "Info.Statistics.";

    // Columns of the hop (e.g. Info.Time1)
    private const string InfoSortPathPrefix = "Info.";

    // Order of the statistic the hop list is sorted by, null for another column (see ApplySortOrder)
    private IComparer _statisticsComparer;

    #endregion

    #region Constructor, load settings

    /// <summary>
    /// Initializes a new instance of the <see cref="TracerouteViewModel"/> class.
    /// </summary>
    /// <param name="tabId">The unique identifier for the tab.</param>
    /// <param name="host">The initial host to trace.</param>
    /// <param name="start">Starts it on the first load. If false, the input is only filled in.</param>
    /// <param name="mode">Mode of the tab (profile, group or run command), null for the last used mode.</param>
    public TracerouteViewModel(Guid tabId, string host, bool start = true, TracerouteMode? mode = null)
    {
        _firstLoad = start;
        _initialMode = mode;

        ConfigurationManager.Current.TracerouteTabCount++;

        _tabId = tabId;
        Host = host;

        // Set collection view
        HostHistoryView = CollectionViewSource.GetDefaultView(SettingsManager.Current.Traceroute_HostHistory);

        // Result view
        ResultsView = CollectionViewSource.GetDefaultView(Results);
        ApplySortOrder();

        _isLoading = true;

        LoadSettings();

        _isLoading = false;

        // ShowMap has no backing field of its own (see its getter) - it's recomputed from these
        // two settings whenever either changes, e.g. via the settings flyout while this tab stays open.
        SettingsManager.Current.PropertyChanged += SettingsManager_PropertyChanged;
    }

    private void SettingsManager_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsInfo.Traceroute_CheckIPApiIPGeolocation)
            or nameof(SettingsInfo.Traceroute_ShowMap))
            OnPropertyChanged(nameof(ShowMap));

        // The details of a hop show the IP geolocation: hops without other details can't be expanded without it
        if (e.PropertyName == nameof(SettingsInfo.Traceroute_CheckIPApiIPGeolocation))
            foreach (var hop in Results)
                hop.NotifyHasDetailsChanged();
    }

    /// <summary>
    /// Called when the view is loaded. Starts the trace if it's the first load and a host is specified.
    /// </summary>
    public void OnLoaded()
    {
        if (!_firstLoad)
            return;

        if (!string.IsNullOrEmpty(Host))
            _ = StartTrace();

        _firstLoad = false;
    }

    private void LoadSettings()
    {
        ExpandMapView = SettingsManager.Current.Traceroute_ExpandMapView;
        Mode = _initialMode ?? SettingsManager.Current.Traceroute_Mode;
    }

    #endregion

    #region ICommands & Actions

    /// <summary>
    /// Gets the command to start or stop the traceroute.
    /// </summary>
    public ICommand TraceCommand => new RelayCommand(_ => TraceAction(), Trace_CanExecute);

    private bool Trace_CanExecute(object parameter)
    {
        return !DialogHelper.IsAnyDialogOpen();
    }

    private void TraceAction()
    {
        if (IsRunning)
            StopTrace();
        else
            _ = StartTrace();
    }

    /// <summary>
    /// Gets the command to redirect the selected result's data to another application.
    /// </summary>
    public ICommand RedirectDataToApplicationCommand => new RelayCommand(RedirectDataToApplicationAction);

    private void RedirectDataToApplicationAction(object name)
    {
        // Timed out hops have no IP address (the menu items are disabled)
        if (name is not ApplicationName applicationName || SelectedResult?.Info.IPAddress == null)
            return;

        var host = !string.IsNullOrEmpty(SelectedResult.Info.Hostname)
            ? SelectedResult.Info.Hostname
            : SelectedResult.Info.IPAddress.ToString();

        NavigationManager.Open(new ApplicationRequest(applicationName) { Target = host });
    }

    /// <summary>
    /// Gets the command to perform a DNS lookup for the selected hop.
    /// </summary>
    public ICommand PerformDNSLookupCommand => new RelayCommand(PerformDNSLookupAction);

    private void PerformDNSLookupAction(object data)
    {
        // E.g. the IP address of a timed out hop (the menu item is disabled)
        if (data == null)
            return;

        NavigationManager.Open(new DNSLookupRequest { Target = data.ToString() });
    }

    /// <summary>
    /// Gets the command to query the registration data of the selected hop's IP address or hostname (its registered
    /// domain) via RDAP.
    /// </summary>
    public ICommand PerformRDAPQueryCommand => new RelayCommand(PerformRDAPQueryAction);

    private void PerformRDAPQueryAction(object data)
    {
        if (data == null)
            return;

        NavigationManager.Open(new RDAPRequest { Target = data.ToString() });
    }

    /// <summary>
    /// Gets the command to query the registration data of the selected hop's AS number via RDAP.
    /// </summary>
    public ICommand PerformRDAPQueryASNCommand =>
        new RelayCommand(PerformRDAPQueryASNAction, data => TracerouteHop.GetASN(data as string) != null);

    private void PerformRDAPQueryASNAction(object data)
    {
        // The AS of the IP geolocation contains the name as well (e.g. "AS15169 Google LLC").
        if (TracerouteHop.GetASN(data as string) is not { } asn)
            return;

        NavigationManager.Open(new RDAPRequest { Target = asn, QueryType = RDAPQueryType.ASN });
    }

    /// <summary>
    /// Gets the command to copy the round-trip time to the clipboard.
    /// </summary>
    public ICommand CopyTimeToClipboardCommand => new RelayCommand(CopyTimeToClipboardAction);

    private void CopyTimeToClipboardAction(object timeIdentifier)
    {
        var hop = SelectedResult?.Info;

        if (hop == null)
            return;

        var time = timeIdentifier switch
        {
            "1" => Ping.TimeToString(hop.Status1, hop.Time1),
            "2" => Ping.TimeToString(hop.Status2, hop.Time2),
            "3" => Ping.TimeToString(hop.Status3, hop.Time3),
            _ => "-/-"
        };

        ClipboardHelper.SetClipboard(time);
    }

    /// <summary>
    ///     Sorts the hop list by a column (click on its header). A second click sorts the other way around. The statistics are sorted descending first (the worst hop first),
    ///     the other columns ascending.
    /// </summary>
    /// <param name="path">Path of the value (sort member path of the column).</param>
    public void SortBy(string path)
    {
        if (string.IsNullOrEmpty(path))
            return;

        if (path == SortPath)
        {
            SortDescending = !SortDescending;
        }
        else
        {
            SortPath = path;
            SortDescending = path.StartsWith(StatisticsSortPathPrefix, StringComparison.Ordinal);
        }

        ApplySortOrder();
    }

    /// <summary>
    ///     Gets the command to copy the selected hops (Ctrl+C, context menu): one line per hop in the order shown, the
    ///     values separated by tabs (like the data grids).
    /// </summary>
    public ICommand CopySelectedCommand => new RelayCommand(_ => CopySelectedAction(), _ => SelectedResults.Count > 0);

    private void CopySelectedAction()
    {
        var hops = ResultsView.GetItemsInViewOrder<TracerouteHopViewModel>(false, SelectedResults);

        if (hops.Count > 0)
            ClipboardHelper.SetClipboard(string.Join(Environment.NewLine, hops.Select(x => x.ToCopyText())));
    }

    /// <summary>
    ///     Gets the command to expand all hops.
    /// </summary>
    public ICommand ExpandAllCommand => new RelayCommand(_ => SetIsExpanded(true));

    /// <summary>
    ///     Gets the command to collapse all hops.
    /// </summary>
    public ICommand CollapseAllCommand => new RelayCommand(_ => SetIsExpanded(false));

    private void SetIsExpanded(bool isExpanded)
    {
        foreach (var hop in Results)
            hop.IsExpanded = isExpanded;
    }

    /// <summary>
    /// Gets the command to export the traceroute results.
    /// </summary>
    public ICommand ExportCommand => new RelayCommand(_ => ExportAction());

    private void ExportAction()
    {
        _ = Export();
    }

    #endregion

    #region Methods

    private void StopTrace()
    {
        IsCanceling = true;
        _cancellationTokenSource.Cancel();
    }

    private async Task StartTrace()
    {
        _ipGeolocationRateLimitIsReached = false;
        _ipGeolocationErrorIsShown = false;
        StatusMessage = string.Empty;
        StatusMessageLevel = StatusLevel.None;
        IsStatusMessageDisplayed = false;
        IsRunning = true;

        _sampleErrorIsShown = false;
        IsMonitoring = false;
        StatusTime = null;
        ClearResults();

        // The other mode has other columns: sorted by a column of this one, the hops are sorted by hop again
        if (IsContinuousResult != (Mode == TracerouteMode.Continuous) && SortPath != HopSortPath)
        {
            SortPath = HopSortPath;
            SortDescending = false;
            ApplySortOrder();
        }

        IsContinuousResult = Mode == TracerouteMode.Continuous;

        DragablzTabItem.SetTabHeader(_tabId, Host);

        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = new CancellationTokenSource();

        // Try to parse the string into an IP-Address
        if (!IPAddress.TryParse(Host, out var ipAddress))
        {
            var dnsTask = DNSClientHelper.ResolveAorAaaaAsync(Host,
                SettingsManager.Current.Network_ResolveHostnamePreferIPv4);

            try
            {
                // Cancel doesn't wait for the DNS timeout (the lookup itself can't be canceled)
                await dnsTask.WaitAsync(_cancellationTokenSource.Token);
            }
            catch (Exception ex)
            {
                // Canceled, or the lookup failed instead of returning an error (e.g. a broken resolver): the trace
                // must not stay running
                if (_cancellationTokenSource.IsCancellationRequested)
                {
                    DisplayStatusMessage(Strings.CanceledByUserMessage, StatusLevel.None);
                }
                else
                {
                    Log.Error("Error while resolving the host of the trace", ex);
                    DisplayStatusMessage(ex.GetBaseException().Message);
                }

                IsCanceling = false;
                IsRunning = false;

                return;
            }

            var dnsResult = dnsTask.Result;

            if (dnsResult.HasError)
            {
                DisplayStatusMessage(DNSClientHelper.FormatDNSClientResultError(Host, dnsResult));

                IsCanceling = false;
                IsRunning = false;

                return;
            }

            ipAddress = dnsResult.Value;
        }

        try
        {
            // Add the host to history (before the start: an error here must not end a running trace in the UI)
            ListHelper.Modify(SettingsManager.Current.Traceroute_HostHistory, Host,
                SettingsManager.Current.General_HistoryListEntries);

            HostHistoryOptions.Set(SettingsManager.Current.Traceroute_HostHistoryOptions,
                SettingsManager.Current.Traceroute_HostHistory, new TracerouteHostHistoryInfo(Host, Mode));

            // Canceled while the host name was resolved: the trace / monitor ends right away (TraceComplete /
            // MonitorComplete)
            if (IsContinuousResult)
            {
                StartMonitor(ipAddress);
            }
            else
            {
                var traceroute = new Traceroute(CreateOptions());

                traceroute.HopReceived += Traceroute_HopReceived;
                traceroute.AddressResolved += Traceroute_AddressResolved;
                traceroute.TraceComplete += Traceroute_TraceComplete;

                traceroute.TraceAsync(ipAddress, _cancellationTokenSource.Token);
            }
        }
        catch (Exception ex) // This will catch any exception
        {
            Log.Error("Error while starting the trace", ex);

            IsCanceling = false;
            IsRunning = false;

            DisplayStatusMessage(ex.GetBaseException().Message);
        }
    }

    /// <summary>
    ///     Sets the mode a host of the history was last traced with (the host was selected from the history). A host
    ///     without a saved mode keeps the current mode.
    /// </summary>
    /// <param name="host">Host as in the history.</param>
    public void ApplyHostHistory(string host)
    {
        if (IsRunning)
            return;

        if (HostHistoryOptions.Find(SettingsManager.Current.Traceroute_HostHistoryOptions, host) is { } options)
        {
            // Not selected by the user: not the default of new tabs (see Mode)
            _isLoading = true;
            Mode = options.Mode;
            _isLoading = false;
        }
    }

    private static TracerouteOptions CreateOptions()
    {
        return new TracerouteOptions(
            SettingsManager.Current.Traceroute_Timeout,
            GlobalStaticConfiguration.LimitICMPBuffer(SettingsManager.Current.Traceroute_Buffer),
            SettingsManager.Current.Traceroute_MaximumHops,
            SettingsManager.Current.Traceroute_DontFragment,
            SettingsManager.Current.Traceroute_ResolveHostname,
            SettingsManager.Current.Traceroute_CheckIPApiIPGeolocation
        );
    }

    /// <summary>
    ///     Starts the continuous mode: discovers the route, then pings every hop until it is stopped. The pings are shown
    ///     by a timer once per interval.
    /// </summary>
    /// <param name="ipAddress">IP address of the destination.</param>
    private void StartMonitor(IPAddress ipAddress)
    {
        var waitTime = SettingsManager.Current.Traceroute_WaitTime;

        var monitor = new TracerouteMonitor(CreateOptions()) { WaitTime = waitTime };

        monitor.HopsDiscovered += Monitor_HopsDiscovered;
        monitor.SampleReceived += Monitor_SampleReceived;
        monitor.AddressResolved += Monitor_AddressResolved;
        monitor.RouteShortened += Monitor_RouteShortened;
        monitor.MonitorComplete += Monitor_MonitorComplete;

        _samples.Clear();
        _resolvedAddresses.Clear();

        _flushTimer?.Stop();
        _flushTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(Math.Clamp(waitTime, 250, 1000)),
            DispatcherPriority.Background, (_, _) => FlushSamples(), Application.Current.Dispatcher);

        monitor.Start(ipAddress, _cancellationTokenSource.Token);
    }

    /// <summary>
    ///     Shows the pings received since the last update: statistics, chart, state of the hops and the sort order.
    /// </summary>
    private void FlushSamples()
    {
        // The hops are not shown yet (the samples of the discovery follow it)
        if (_monitoredHops.Length == 0)
            return;

        var isChanged = false;
        var isHopInfoChanged = false;

        while (_samples.TryDequeue(out var sample))
        {
            if (sample.Hop < 1 || sample.Hop > _monitoredHops.Length)
                continue;

            var hop = _monitoredHops[sample.Hop - 1];

            // A hop that didn't answer the discovery gets the first address that answers (hostname and IP geolocation
            // follow with AddressResolved, or are known already: the address was looked up for another hop)
            if (hop.AddSample(sample.Probe, sample.Timestamp) && hop.Info.IPAddress == null)
            {
                var address = TracerouteMonitorHelper.GetAddress(sample.Probe);

                hop.Info.IPAddress = address;
                isHopInfoChanged = true;

                if (_resolvedAddresses.TryGetValue(address, out var resolved))
                {
                    hop.Info.Hostname = resolved.Hostname;
                    hop.Info.IPGeolocationResult = resolved.IPGeolocationResult;
                }
            }

            isChanged = true;

            if (sample.Error == null || _sampleErrorIsShown)
                continue;

            // Counted as lost, the hops are pinged further. Shown once per run.
            _sampleErrorIsShown = true;

            Log.Error("Error while pinging a hop", sample.Error);
            DisplayStatusMessage(sample.Error.GetBaseException().Message);
        }

        if (!isChanged)
            return;

        UpdateHopStates();

        // Sorted by a statistic: re-sorted once per update (not live, rows would jump with every ping), only if the order
        // changed - a refresh creates all rows again (charts, tooltips, context menu, focus). Sorted by the hostname / IP
        // geolocation: re-sorted when a hop got its address (with the values of an address looked up before).
        if (_statisticsComparer != null ? !IsInStatisticsOrder() : isHopInfoChanged && IsSortedByHopInfo())
            ResultsView.Refresh();
    }

    /// <summary>
    ///     Updates the statistics and the state of the hops (the state depends on the following hops).
    /// </summary>
    private void UpdateHopStates()
    {
        var statistics = _monitoredHops.Select(x => x.Info.Statistics).ToArray();

        for (var i = 0; i < _monitoredHops.Length; i++)
            _monitoredHops[i].NotifyChanged(TracerouteMonitorHelper.GetHopState(statistics, i));
    }

    /// <summary>
    ///     Gets whether the hop list is sorted by a value that arrives after the hop is shown: the hostname or the IP
    ///     geolocation (the list is not sorted live).
    /// </summary>
    private bool IsSortedByHopInfo()
    {
        return SortPath is "Info.Hostname" or nameof(TracerouteHopViewModel.LocationText)
            or "Info.IPGeolocationResult.Info.Isp" or nameof(TracerouteHopViewModel.ASN);
    }

    /// <summary>
    ///     Sorts the hop list by <see cref="SortPath" />, then by hop. A statistic of the continuous mode with its own
    ///     order (no reply is the worst, see <see cref="TracerouteHopStatisticsComparer" />).
    /// </summary>
    private void ApplySortOrder()
    {
        var direction = SortDescending ? ListSortDirection.Descending : ListSortDirection.Ascending;

        // A statistic, or a time of a trace (a ping without reply is the worst, not 0 ms)
        IComparer<TracerouteHopInfo> comparer = SortPath.StartsWith(StatisticsSortPathPrefix, StringComparison.Ordinal)
            ? TracerouteHopStatisticsComparer.Create(SortPath[StatisticsSortPathPrefix.Length..], SortDescending)
            : SortPath.StartsWith(InfoSortPathPrefix, StringComparison.Ordinal)
                ? TracerouteHopTimeComparer.Create(SortPath[InfoSortPathPrefix.Length..], SortDescending)
                : null;

        _statisticsComparer = comparer == null
            ? null
            : Comparer<object>.Create((x, y) =>
                comparer.Compare((x as TracerouteHopViewModel)?.Info, (y as TracerouteHopViewModel)?.Info));

        using (ResultsView.DeferRefresh())
        {
            ResultsView.SortDescriptions.Clear();

            if (ResultsView is ListCollectionView listView)
                listView.CustomSort = _statisticsComparer;

            if (_statisticsComparer != null)
                return;

            ResultsView.SortDescriptions.Add(new SortDescription(SortPath, direction));

            if (SortPath != HopSortPath)
                ResultsView.SortDescriptions.Add(new SortDescription(HopSortPath, ListSortDirection.Ascending));
        }
    }

    /// <summary>
    ///     Checks if the hops are still in the order of the statistic they are sorted by (the values change with every
    ///     update).
    /// </summary>
    private bool IsInStatisticsOrder()
    {
        object previous = null;

        foreach (var item in ResultsView)
        {
            if (previous != null && _statisticsComparer.Compare(previous, item) > 0)
                return false;

            previous = item;
        }

        return true;
    }

    /// <summary>
    ///     Removes all hops (detaches their charts).
    /// </summary>
    private void ClearResults()
    {
        foreach (var hop in Results)
            hop.Close();

        Results.Clear();
        _monitoredHops = [];
    }

    private Task Export()
    {
        var window = Application.Current.Windows.OfType<Window>().FirstOrDefault(x => x.IsActive);

        var childWindow = new ExportChildWindow();

        var childWindowViewModel = new ExportViewModel(async instance =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;

            try
            {
                // The rows shown in the grid (search / filter) in the order shown (sorting). Copied on the UI thread
                // (the continuous mode updates them there), exported in the background
                var results = ResultsView.GetItemsInViewOrder<TracerouteHopViewModel>(instance.ExportAll, SelectedResults);
                var isContinuous = results.Count > 0 && results[0].IsContinuous;
                var hops = results.Select(x => x.Info.Clone()).ToList();

                await Task.Run(() =>
                    ExportManager.Export(instance.FilePath, instance.FileType, hops, isContinuous));
            }
            catch (Exception ex)
            {
                Log.Error("Error while exporting data as " + instance.FileType, ex);

                await DialogHelper.ShowMessageAsync(window, Strings.Error,
                   Strings.AnErrorOccurredWhileExportingTheData + Environment.NewLine +
                   Environment.NewLine + ex.Message, ChildWindowIcon.Error);
            }

            SettingsManager.Current.Traceroute_ExportFileType = instance.FileType;
            SettingsManager.Current.Traceroute_ExportFilePath = instance.FilePath;
        }, _ =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;
        }, [
            ExportFileType.Csv, ExportFileType.Xml, ExportFileType.Json
        ], true, SettingsManager.Current.Traceroute_ExportFileType,
        SettingsManager.Current.Traceroute_ExportFilePath);

        childWindow.Title = Strings.Export;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.Current.IsChildWindowOpen = true;

        return window.ShowChildWindowAsync(childWindow);
    }

    public void OnClose()
    {
        // Prevent multiple calls
        if (_closed)
            return;

        _closed = true;

        SettingsManager.Current.PropertyChanged -= SettingsManager_PropertyChanged;

        // Stop trace
        if (IsRunning)
            StopTrace();

        _flushTimer?.Stop();

        foreach (var hop in Results)
            hop.Close();

        ConfigurationManager.Current.TracerouteTabCount--;
    }

    #endregion

    #region Events

    private void Traceroute_HopReceived(object sender, TracerouteHopReceivedArgs e)
    {
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(delegate
        {
            // Queued before the tab was closed (see Monitor_HopsDiscovered)
            if (_closed)
                return;

            // At its place: a router on the way is shown before the hops before it are done (see
            // TracerouteHop.IsRouterOnTheWay). The map and the export use the order of the list.
            var index = Results.Count;

            while (index > 0 && Results[index - 1].Info.Hop > e.Args.Hop)
                index--;

            Results.Insert(index, new TracerouteHopViewModel(e.Args));
        }));
    }

    /// <summary>
    ///     Shows the hostname and IP geolocation of a hop of the trace (the hop is shown as soon as its pings are back).
    /// </summary>
    private void Traceroute_AddressResolved(object sender, TracerouteAddressResolvedArgs e)
    {
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(delegate
        {
            // Queued before the tab was closed (see Monitor_HopsDiscovered)
            if (_closed)
                return;

            CheckIPGeolocationResult(e.IPGeolocationResult);

            // Queued after HopReceived of the hop
            if (Results.FirstOrDefault(x => x.Info.Hop == e.Hop)?.Info is not { } hop)
                return;

            hop.Hostname = e.Hostname;
            hop.IPGeolocationResult = e.IPGeolocationResult;

            // Not sorted live (see FlushSamples)
            if (IsSortedByHopInfo())
                ResultsView.Refresh();
        }));
    }

    /// <summary>
    ///     Shows an error or the rate limit of the IP geolocation (once per run).
    /// </summary>
    /// <param name="ipGeolocationResult">Result of the IP geolocation of a hop.</param>
    private void CheckIPGeolocationResult(IPGeolocationResult ipGeolocationResult)
    {
        if (ipGeolocationResult == null)
            return;

        // Check error
        if (ipGeolocationResult.HasError)
        {
            Log.Error(
                $"ip-api.com error: {ipGeolocationResult.ErrorMessage}, error code: {ipGeolocationResult.ErrorCode}");

            // Translated (the exception text of .NET is logged), like the IP geolocation widget of the dashboard
            if (!_ipGeolocationErrorIsShown)
            {
                _ipGeolocationErrorIsShown = true;

                DisplayStatusMessage(WebRequestErrorMessage.Get(IPGeolocationService.Host,
                    IPGeolocationService.RequestTimeout, ipGeolocationResult.Error));
            }
        }

        // Check rate limit
        if (!_ipGeolocationRateLimitIsReached && ipGeolocationResult.RateLimitIsReached)
        {
            _ipGeolocationRateLimitIsReached = true;

            Log.Warn(
                $"ip-api.com rate limit reached. Try again in {ipGeolocationResult.RateLimitRemainingTime} seconds.");

            DisplayStatusMessage(
                $"ip-api.com {string.Format(Strings.RateLimitReachedTryAgainInXSeconds, ipGeolocationResult.RateLimitRemainingTime)}",
                StatusLevel.Warning);
        }
    }

    /// <summary>
    ///     Shows the hops of the continuous mode after the discovery.
    /// </summary>
    private void Monitor_HopsDiscovered(object sender, TracerouteHopsDiscoveredArgs e)
    {
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(delegate
        {
            // Queued before the tab was closed: no hops that are never closed (they follow the theme)
            if (_closed)
                return;

            var hops = e.Hops.Select(x => new TracerouteHopViewModel(x)).ToArray();

            foreach (var hop in hops)
                CheckIPGeolocationResult(hop.Info.IPGeolocationResult);

            // At once (one Reset): the map is redrawn once, not per hop
            Results.ReplaceAll(hops);

            _monitoredHops = hops;
            IsMonitoring = true;

            StatusTimeFormat = Strings.RunningSinceX;
            StatusTime = DateTime.Now;

            // The path ends with an "unreachable" reply, or the destination didn't answer (the hops up to the last one
            // that answered are monitored)
            if (e.DiscoveryResult.UnreachableStatus is { } unreachableStatus)
                DisplayStatusMessage(ResourceTranslator.Translate(ResourceIdentifier.IPStatus, unreachableStatus),
                    StatusLevel.Warning);
            else if (!e.DiscoveryResult.IsDestinationReached)
                DisplayStatusMessage(Strings.TracerouteDestinationDidNotReplyMessage, StatusLevel.Warning);
        }));
    }

    private void Monitor_SampleReceived(object sender, TracerouteSampleReceivedArgs e)
    {
        // Shown by the timer (FlushSamples)
        _samples.Enqueue(e);
    }

    /// <summary>
    ///     Shows the hostname and IP geolocation of an address that answered for the first time (a hop that didn't answer
    ///     the discovery). Another address of a hop (changed path, load balancing) is only listed in its details.
    /// </summary>
    private void Monitor_AddressResolved(object sender, TracerouteAddressResolvedArgs e)
    {
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(delegate
        {
            // Queued before the tab was closed (see Monitor_HopsDiscovered)
            if (_closed)
                return;

            CheckIPGeolocationResult(e.IPGeolocationResult);

            // Also another address of a hop: a hop that answers with it later takes it (FlushSamples). A retry of the IP
            // geolocation keeps the hostname, and the earlier result if it failed again.
            if (e.Hostname == null && _resolvedAddresses.TryGetValue(e.IPAddress, out var previous))
                _resolvedAddresses[e.IPAddress] = new TracerouteAddressResolvedArgs(e.Hop, e.IPAddress, previous.Hostname,
                    e.IPGeolocationResult.Info != null ? e.IPGeolocationResult : previous.IPGeolocationResult);
            else
                _resolvedAddresses[e.IPAddress] = e;

            // Every hop with the address (e.g. a router that answers for two hops) and the hop where it was seen first
            // (its address is set by FlushSamples, which may run before or after this)
            foreach (var hop in _monitoredHops.Select(x => x.Info).Where(x =>
                         e.IPAddress.Equals(x.IPAddress) || (x.IPAddress == null && x.Hop == e.Hop)))
            {
                hop.IPAddress = e.IPAddress;

                // Null: a retry of the IP geolocation, the hostname stays
                if (e.Hostname != null)
                    hop.Hostname = e.Hostname;

                // A retry that failed again doesn't replace the result (no update of the row / map)
                if (e.Hostname != null || e.IPGeolocationResult.Info != null)
                    hop.IPGeolocationResult = e.IPGeolocationResult;
            }

            // Not sorted live (see FlushSamples)
            if (IsSortedByHopInfo())
                ResultsView.Refresh();
        }));
    }

    /// <summary>
    ///     Removes the hops after a hop that replied from the destination (e.g. its ping of the discovery was lost): they
    ///     are the destination too and no longer pinged.
    /// </summary>
    private void Monitor_RouteShortened(object sender, TracerouteRouteShortenedArgs e)
    {
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(delegate
        {
            // Queued before the tab was closed (see Monitor_HopsDiscovered)
            if (_closed || e.HopCount >= _monitoredHops.Length)
                return;

            // The pings of the removed hops since the last update are dropped by FlushSamples (hop out of range)
            foreach (var hop in _monitoredHops[e.HopCount..])
            {
                hop.Close();
                Results.Remove(hop);
            }

            _monitoredHops = _monitoredHops[..e.HopCount];

            UpdateHopStates();
        }));
    }

    /// <summary>
    ///     Handles the end of the continuous mode (stopped, failed or no hop answered the discovery).
    /// </summary>
    private void Monitor_MonitorComplete(object sender, TracerouteCompleteArgs e)
    {
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(delegate
        {
            if (sender is TracerouteMonitor monitor)
            {
                monitor.HopsDiscovered -= Monitor_HopsDiscovered;
                monitor.SampleReceived -= Monitor_SampleReceived;
                monitor.AddressResolved -= Monitor_AddressResolved;
                monitor.RouteShortened -= Monitor_RouteShortened;
                monitor.MonitorComplete -= Monitor_MonitorComplete;
            }

            _flushTimer?.Stop();
            _flushTimer = null;

            // The tab was closed (the close stopped the monitor): its hops are closed, nothing to show
            if (_closed)
                return;

            // The pings since the last update
            FlushSamples();

            // Stopped by the user: no message (the continuous mode runs until it is stopped)
            if (e.Exception != null)
            {
                Log.Error("Error while monitoring the route", e.Exception);

                DisplayStatusMessage(e.Exception.GetBaseException().Message);
            }
            else if (e.MaximumHopsReached > 0)
            {
                // No hop answered the discovery: nothing is monitored
                DisplayStatusMessage(string.Format(Strings.TracerouteNoHopRepliedMessage, e.MaximumHopsReached),
                    StatusLevel.Warning);
            }

            IsCanceling = false;
            IsRunning = false;
            IsMonitoring = false;

            // Not if it was stopped before the hops were discovered
            if (StatusTime != null)
            {
                StatusTimeFormat = Strings.StoppedAtX;
                StatusTime = DateTime.Now;
            }
        }));
    }

    /// <summary>
    /// Handles the end of the trace (completed, destination unreachable, canceled, failed or maximum hops reached). This
    /// is the only place where a trace ends.
    /// </summary>
    private void Traceroute_TraceComplete(object sender, TracerouteCompleteArgs e)
    {
        // Raised on the thread of the trace: on the UI thread, after the hops (queued with the same priority)
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(delegate
        {
            if (sender is Traceroute traceroute)
            {
                traceroute.HopReceived -= Traceroute_HopReceived;
                traceroute.AddressResolved -= Traceroute_AddressResolved;
                traceroute.TraceComplete -= Traceroute_TraceComplete;
            }

            // Queued before the tab was closed (see Monitor_HopsDiscovered)
            if (_closed)
                return;

            // Hops after the end of the route, shown before the end was known (e.g. the path changed)
            if (e.LastHop is { } lastHop)
            {
                for (var i = Results.Count - 1; i >= 0 && Results[i].Info.Hop > lastHop; i--)
                {
                    Results[i].Close();
                    Results.RemoveAt(i);
                }
            }

            if (e.IsCanceled)
                DisplayStatusMessage(Strings.CanceledByUserMessage, StatusLevel.None);
            else if (e.Exception != null)
            {
                Log.Error("Error while tracing the route", e.Exception);

                // E.g. a PingException ("An exception occurred during a Ping request."): the error of Windows below
                // it (e.g. "General failure.") is the one that helps
                DisplayStatusMessage(e.Exception.GetBaseException().Message);
            }
            else if (e.UnreachableStatus is { } unreachableStatus)
                DisplayStatusMessage(ResourceTranslator.Translate(ResourceIdentifier.IPStatus, unreachableStatus),
                    StatusLevel.Warning);
            else if (e.MaximumHopsReached > 0)
                DisplayStatusMessage(string.Format(Strings.MaximumNumberOfHopsReached, e.MaximumHopsReached),
                    StatusLevel.Warning);

            IsCanceling = false;
            IsRunning = false;

            StatusTimeFormat = Strings.LastTraceAtX;
            StatusTime = DateTime.Now;
        }));
    }

    /// <summary>
    /// Appends a message to the status message; the level is the most severe of the appended messages.
    /// </summary>
    /// <param name="message">Message to append.</param>
    /// <param name="level">Level of the message.</param>
    private void DisplayStatusMessage(string message, StatusLevel level = StatusLevel.Error)
    {
        if (!string.IsNullOrEmpty(StatusMessage))
            StatusMessage += Environment.NewLine;

        StatusMessage += message;
        StatusMessageLevel = StatusMessageLevel.MostSevere(level);
        IsStatusMessageDisplayed = true;
    }

    #endregion
}