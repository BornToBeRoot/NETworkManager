using DnsClient;
using log4net;
using MahApps.Metro.Controls;
using NETworkManager.Controls;
using NETworkManager.Converters;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Export;
using NETworkManager.Models.Network;
using NETworkManager.Navigation;
using NETworkManager.Notifications;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;
using System;
using System.Collections;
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
/// View model for the DNS lookup view.
/// </summary>
public class DNSLookupViewModel : ViewModelBase
{
    #region Variables
    private static readonly ILog Log = LogManager.GetLogger(typeof(DNSLookupViewModel));

    private readonly Guid _tabId;
    private bool _firstLoad = true;
    private bool _closed;

    private CancellationTokenSource _cancellationTokenSource;

    // DNS server removed from the settings, a rename adds it again with the same ID (see DNSServers_CollectionChanged)
    private DNSServerConnectionInfoProfile _removedDNSServer;

    // Last known hostname of a DNS server (IP address and port): its PTR query may time out in a later lookup
    private readonly Dictionary<string, string> _dnsServerHostNames = [];

    // DNS servers entered as hostname (IP address and port -> hostname and port) of the running lookup
    private Dictionary<string, string> _dnsServerInputs = [];

    /// <summary>
    /// Indicates whether the view model is loading.
    /// </summary>
    private bool _isLoading;

    // Message of the tab, shown until the first lookup has started (see constructor)
    private string _message;

    // Repeated lookup: the rows of the last lookup stay until it is completed, the new rows are collected here
    private List<DNSLookupRecordInfo> _repeatRows;

    // Input of the running lookup and of the baseline (the last completed lookup): only the same input is compared
    private string _lookupInput;
    private string _baselineInput;
    private bool _isRenamingDNSServer;
    private Dictionary<string, List<DNSLookupRecordInfo>> _baseline;

    /// <summary>
    /// Gets or sets the host to lookup.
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

            Repeat?.OnInputChanged();
        }
    }

    /// <summary>
    /// Gets the collection view of host history.
    /// </summary>
    public ICollectionView HostHistoryView { get; }

    private readonly InputSuggestions _dnsServerSuggestions = InputSuggestions.ForDNSLookupDNSServers();

    /// <summary>
    /// Gets the DNS servers and the DNS server history for the DNS server input (grouped).
    /// </summary>
    public ICollectionView DNSServers => _dnsServerSuggestions.View;

    /// <summary>
    /// Gets the names of the DNS servers for the Tab completion of the DNS server input.
    /// </summary>
    public IEnumerable<string> DNSServerNames => _dnsServerSuggestions.ProfileNames;

    /// <summary>
    /// Gets or sets the DNS server input: names of DNS servers (profiles) and / or DNS servers (ip/host:port),
    /// separated by ";" (see <see cref="Models.Network.DNSServer.ResolveServers"/>).
    /// </summary>
    public string DNSServer
    {
        get;
        set
        {
            if (field == value)
                return;

            if (!_isLoading)
                SettingsManager.Current.DNSLookup_SelectedDNSServer_v2 = value;

            field = value;
            OnPropertyChanged();

            // A renamed DNS server is the same input (see DNSServers_CollectionChanged)
            if (!_isRenamingDNSServer)
                Repeat?.OnInputChanged();
        }
    }

    /// <summary>
    /// Gets the list of available query types.
    /// </summary>
    public List<QueryType> QueryTypes
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = [];

    /// <summary>
    /// Gets or sets the selected query type.
    /// </summary>
    public QueryType QueryType
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.DNSLookup_QueryType = value;

            field = value;
            OnPropertyChanged();

            Repeat?.OnInputChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the lookup is running.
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
    /// Gets or sets a value indicating whether the lookup is being canceled.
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
    /// Gets or sets the collection of lookup results.
    /// </summary>
    public ObservableRangeCollection<DNSLookupRecordInfo> Results { get; } = [];

    /// <summary>
    /// Gets the collection view for lookup results.
    /// </summary>
    public ICollectionView ResultsView { get; }

    /// <summary>
    /// Expanded / collapsed state of the DNS servers and queries (groups), kept while the results are rebuilt.
    /// </summary>
    public GroupExpanderStateStore GroupExpanderStateStore { get; } = new();

    /// <summary>
    /// Repeat of the lookup ("Query every"): the checkbox is per tab, the interval is saved.
    /// </summary>
    public ScanRepeater Repeat { get; }

    /// <summary>
    /// The result was compared with the previous lookup of the same input (change column and counters).
    /// </summary>
    public bool HasComparison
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
    /// Number of records that are new since the previous lookup.
    /// </summary>
    public int RecordsNew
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
    /// Number of records that are gone since the previous lookup.
    /// </summary>
    public int RecordsGone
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
    /// Number of queries without records whose status changed since the previous lookup.
    /// </summary>
    public int QueriesChanged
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
    /// Time of the last completed lookup.
    /// </summary>
    public DateTime? LastQueryTime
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
    /// Delays filtering the results while the user is typing (see <see cref="Search"/>).
    /// </summary>
    private readonly SearchDelay _searchDelay;

    /// <summary>
    /// Gets or sets the search text for filtering the results (domain name, type, result, query, DNS server).
    /// </summary>
    public string Search
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;

            _searchDelay.Restart();

            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets the command to filter the results right away (Enter in the search box).
    /// </summary>
    public ICommand ApplySearchCommand => _searchDelay.ApplyCommand;

    /// <summary>
    /// A lookup was started in this tab (the counters are shown).
    /// </summary>
    public bool HasLookup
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
    /// Number of records of the lookup.
    /// </summary>
    public int RecordCount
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
    /// Number of queries without records (error, timeout, no records) of the lookup.
    /// </summary>
    public int ErrorCount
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
    /// Summary of the responses per DNS server (key: name of the group, see
    /// <see cref="DNSLookupRecordInfo.NameServerAsString"/>), shown in the header of the DNS server. A new dictionary
    /// with every lookup.
    /// </summary>
    public Dictionary<string, DNSLookupServerSummary> ServerSummaries
    {
        get;
        private set
        {
            field = value;
            OnPropertyChanged();
        }
    } = [];

    /// <summary>
    /// Gets or sets the selected lookup result.
    /// </summary>
    public DNSLookupRecordInfo SelectedResult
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
    /// Gets or sets the list of selected lookup results.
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
    } = new ArrayList();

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
    /// Gets the status message.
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
    ///     Level of the status message (icon and color, see <see cref="StatusMessageText" />).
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

    #endregion

    #region Contructor, load settings

    /// <summary>
    /// Initializes a new instance of the <see cref="DNSLookupViewModel"/> class.
    /// </summary>
    /// <param name="tabId">The ID of the tab.</param>
    /// <param name="host">The host to lookup.</param>
    /// <param name="dnsServer">DNS server(s) to use (not saved as default). If null, the last selected one is used.</param>
    /// <param name="queryType">Query type (not saved as default). If null, the last selected one is used.</param>
    /// <param name="start">Starts it on the first load. If false, the input is only filled in.</param>
    /// <param name="message">
    ///     Message shown below the input, also with the first lookup (e.g. a DNS server of the profile was not found).
    /// </param>
    public DNSLookupViewModel(Guid tabId, string host, string dnsServer = null, QueryType? queryType = null,
        bool start = true, string message = null)
    {
        // Repeat of the lookup (before the input is set, see its setter): not while a lookup is running
        Repeat = new ScanRepeater(() => QueryAsync(isRepeat: true), () => IsRunning,
            SettingsManager.Current.DNSLookup_AutoRefreshTime, x => SettingsManager.Current.DNSLookup_AutoRefreshTime = x,
            AutoRefreshTime.GetDNSLookupDefaults);

        _firstLoad = start;

        if (!string.IsNullOrEmpty(message))
        {
            _message = message;

            AppendStatusMessage(message, StatusLevel.None);
        }

        _isLoading = true;

        ConfigurationManager.Current.DNSLookupTabCount++;

        _tabId = tabId;
        Host = host;

        HostHistoryView = CollectionViewSource.GetDefaultView(SettingsManager.Current.DNSLookup_HostHistory);

        // The last used DNS server input, the first DNS server if it is no longer valid (e.g. a DNS server was deleted)
        var selectedDNSServer = SettingsManager.Current.DNSLookup_SelectedDNSServer_v2;

        DNSServer = string.IsNullOrWhiteSpace(selectedDNSServer) || Models.Network.DNSServer
            .GetInvalidEntries(selectedDNSServer, SettingsManager.Current.DNSLookup_DNSServers).Count > 0
            ? SettingsManager.Current.DNSLookup_DNSServers.FirstOrDefault()?.Name
            : selectedDNSServer;

        // Follow a rename of a DNS server in the settings
        SettingsManager.Current.DNSLookup_DNSServers.CollectionChanged += DNSServers_CollectionChanged;

        ResultsView = CollectionViewSource.GetDefaultView(Results);
        // Two levels: DNS server -> query -> records
        ResultsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(DNSLookupRecordInfo.NameServerAsString)));
        ResultsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(DNSLookupRecordInfo.QueryGroup)));

        // DNS servers and queries in the order of the input, records in the order of the answer - results are added
        // in the order the queries finish (a column sorts the records of each query, see DNSLookupView.DataGrid_OnSorting)
        ((ListCollectionView)ResultsView).CustomSort = DNSLookupResultSort.Create();

        // Records don't change after they were added, no live filtering needed
        ResultsView.Filter = o =>
        {
            if (string.IsNullOrEmpty(Search))
                return true;

            return o is DNSLookupRecordInfo info && DNSLookupResultFilter.Matches(info, Search);
        };

        _searchDelay = new SearchDelay(GlobalStaticConfiguration.SearchDispatcherTimerTimeSpan, () => ResultsView.Refresh());

        LoadSettings();

        // Options of a request (e.g. run command), which are not saved as default.
        if (!string.IsNullOrEmpty(dnsServer))
            DNSServer = dnsServer;

        if (queryType != null && QueryTypes.Contains(queryType.Value))
            QueryType = queryType.Value;

        _isLoading = false;
    }

    /// <summary>
    /// Called when the view is loaded.
    /// </summary>
    public void OnLoaded()
    {
        if (!_firstLoad)
            return;

        if (!string.IsNullOrEmpty(Host))
            _ = QueryAsync();

        _firstLoad = false;
    }

    /// <summary>
    /// Loads the settings.
    /// </summary>
    private void LoadSettings()
    {
        LoadTypes();
    }

    /// <summary>
    /// Loads the query types.
    /// </summary>
    private void LoadTypes()
    {
        var queryTypes = (QueryType[])Enum.GetValues(typeof(QueryType));

        QueryTypes = [.. queryTypes.Where(DNSLookup.QueryTypes.Contains).OrderBy(x => x.ToString())];
        QueryType = QueryTypes.FirstOrDefault(x => x == SettingsManager.Current.DNSLookup_QueryType);

        // Fallback
        if (QueryType == 0)
            QueryType = GlobalStaticConfiguration.DNSLookup_QueryType;
    }

    #endregion

    #region ICommands & Actions

    /// <summary>
    /// Gets the command to start the query, or to cancel it while it is running.
    /// </summary>
    public ICommand QueryCommand => new RelayCommand(_ => QueryAction(), Query_CanExecute);

    /// <summary>
    /// Checks if the query command can be executed.
    /// </summary>
    /// <param name="parameter">The command parameter.</param>
    /// <returns><c>true</c> if the command can be executed; otherwise, <c>false</c>.</returns>
    private bool Query_CanExecute(object parameter)
    {
        return !DialogHelper.IsAnyDialogOpen();
    }

    /// <summary>
    /// Action to start the query, or to cancel it while it is running.
    /// </summary>
    private void QueryAction()
    {
        if (IsRunning)
            Cancel();
        else
            _ = QueryAsync();
    }

    /// <summary>
    /// Gets the command to copy a value of the selected records (one line per value, in the order shown).
    /// Parameter: <c>DomainName</c>, <c>Result</c> or <c>Query</c>.
    /// </summary>
    public ICommand CopySelectedResultsCommand => new RelayCommand(CopySelectedResultsAction);

    private void CopySelectedResultsAction(object parameter)
    {
        Func<DNSLookupRecordInfo, string> selector = parameter switch
        {
            "DomainName" => x => x.DomainName,
            "Result" => x => x.Result,
            "Query" => x => x.Query,
            _ => null
        };

        if (selector == null)
            return;

        ClipboardHelper.SetClipboard(string.Join(Environment.NewLine,
            ResultsView.GetSelectedItemsInViewOrder<DNSLookupRecordInfo>(SelectedResults).Select(selector)
                .Where(x => !string.IsNullOrEmpty(x)).Distinct()));
    }

    /// <summary>
    /// Gets the command to export the results.
    /// </summary>
    public ICommand ExportCommand => new RelayCommand(_ => ExportAction(), Export_CanExecute);

    /// <summary>
    /// Export only if there is something to export (the shown items: search and filters applied), also from the
    /// actions menu of the header, which is always visible.
    /// </summary>
    private bool Export_CanExecute(object parameter) => !DialogHelper.IsAnyDialogOpen() && !ResultsView.IsEmpty;

    /// <summary>
    /// Action to export the results.
    /// </summary>
    private void ExportAction()
    {
        _ = Export();
    }

    #endregion

    #region Methods
    /// <summary>
    /// Performs the DNS query.
    /// </summary>
    /// <param name="isRepeat">
    /// Repeated automatically (see <see cref="Repeat"/>): the rows of the last lookup stay until this one is completed
    /// and the groups keep their state; the history isn't changed.
    /// </param>
    private async Task QueryAsync(bool isRepeat = false)
    {
        IsStatusMessageDisplayed = false;
        StatusMessage = string.Empty;
        StatusMessageLevel = StatusLevel.None;

        // Message of the tab (see constructor): still shown with the first lookup
        if (_message != null)
        {
            AppendStatusMessage(_message, StatusLevel.None);

            _message = null;
        }

        IsRunning = true;

        // Created before the DNS servers are resolved, so the lookup can also be canceled (or the tab closed) then
        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = new CancellationTokenSource();
        var cancellationToken = _cancellationTokenSource.Token;

        // The lookup sets IsRunning = false when it is complete. An error before it was started (e.g. the DNS servers
        // of Windows can't be read) is shown, otherwise the tab would stay running (no Query button, read-only input).
        try
        {
            // Compared with the previous lookup of the same input when this one is completed (see LookupComplete)
            _lookupInput = GetLookupInput(DNSServer);

            if (isRepeat)
            {
                _repeatRows = [];
            }
            else
            {
                _repeatRows = null;

                Results.Clear();

                RecordCount = 0;
                ErrorCount = 0;
                ServerSummaries = [];

                // A new lookup starts with all groups expanded
                GroupExpanderStateStore.LoadState(null);

                // Repeated from the end of this lookup (see LookupComplete)
                Repeat.Disarm();

                HasComparison = false;
                RecordsNew = 0;
                RecordsGone = 0;
                QueriesChanged = 0;
            }

            HasLookup = true;

            DragablzTabItem.SetTabHeader(_tabId, Host);

            var hosts = DNSLookup.GetHosts(Host);

            // PTR needs IP addresses (e.g. from a profile or the run command): hostnames are skipped with a message
            // instead of the error of the lookup ("An invalid IP address was specified"). Checked before the DNS servers
            // are resolved and the history is changed, so nothing is done if no host is left. Every address the lookup
            // can parse is valid (also shortened IPv4 forms like "127.1").
            if (QueryType == QueryType.PTR)
            {
                foreach (var host in hosts.Where(x => !IPAddress.TryParse(x, out _)))
                    AppendStatusMessage(string.Format(Strings.PTRRequiresIPAddressX, host));

                hosts = [.. hosts.Where(x => IPAddress.TryParse(x, out _))];
            }

            // Nothing to look up (e.g. only ";" or only hostnames with PTR)
            if (hosts.Count == 0)
            {
                EndQueryBeforeStart();

                return;
            }

            if (!isRepeat)
            {
                ListHelper.Modify(SettingsManager.Current.DNSLookup_HostHistory, Host,
                    SettingsManager.Current.General_HistoryListEntries);

                HostHistoryOptions.Set(SettingsManager.Current.DNSLookup_HostHistoryOptions,
                    SettingsManager.Current.DNSLookup_HostHistory,
                    new DNSLookupHostHistoryInfo(Host, DNSServer?.Trim(), QueryType));

                // A single DNS server name is already in the list, only other inputs are added to the history (none if
                // the input is empty, e.g. no DNS server configured and a lookup started from another tool)
                if (!string.IsNullOrWhiteSpace(DNSServer) &&
                    Models.Network.DNSServer.FindByName(SettingsManager.Current.DNSLookup_DNSServers, DNSServer) == null)
                    ListHelper.Modify(SettingsManager.Current.DNSLookup_DNSServerHistory, DNSServer.Trim(),
                        SettingsManager.Current.General_HistoryListEntries);
            }

            DNSLookupSettings dnsSettings = new()
            {
                AddDNSSuffix = SettingsManager.Current.DNSLookup_AddDNSSuffix,
                QueryClass = SettingsManager.Current.DNSLookup_QueryClass,
                QueryType = QueryType,
                Recursion = SettingsManager.Current.DNSLookup_Recursion,
                UseTCPOnly = SettingsManager.Current.DNSLookup_UseTCPOnly,
                Retries = SettingsManager.Current.DNSLookup_Retries,
                Timeout = TimeSpan.FromSeconds(SettingsManager.Current.DNSLookup_Timeout)
            };

            if (SettingsManager.Current.DNSLookup_UseCustomDNSSuffix)
            {
                dnsSettings.UseCustomDNSSuffix = true;
                dnsSettings.CustomDNSSuffix = SettingsManager.Current.DNSLookup_CustomDNSSuffix?.TrimStart('.');
            }

            // DNS server profiles (by name, case-insensitive) and DNS servers, also several (e.g. "Google Public DNS;
            // 9.9.9.9")
            var dnsServersToResolve = Models.Network.DNSServer.ResolveServers(DNSServer,
                SettingsManager.Current.DNSLookup_DNSServers, out var useWindowsDNSServer, out var invalidEntries);

            foreach (var invalidEntry in invalidEntries)
                AppendStatusMessage(Strings.DNSServer + ": " + string.Format(Strings.CouldNotParseX, invalidEntry));

            var dnsLookup = useWindowsDNSServer ? new DNSLookup(dnsSettings) : null;

            _dnsServerInputs = [];

            // Resolve DNS server hostnames (if any) - not required when using Windows DNS servers
            if (dnsLookup == null)
            {
                List<ServerConnectionInfo> resolvedDNSServers = [];

                foreach (var dnsServerToResolve in dnsServersToResolve)
                {
                    // Canceled (or the tab was closed): the other hostnames aren't resolved
                    if (cancellationToken.IsCancellationRequested)
                        break;

                    // Check if already an IP address
                    if (IPAddress.TryParse(dnsServerToResolve.Server, out _))
                    {
                        resolvedDNSServers.Add(dnsServerToResolve);

                        continue;
                    }

                    // Resolve hostname to IP address
                    var dnsResult = await DNSClientHelper.ResolveAorAaaaAsync(dnsServerToResolve.Server,
                        SettingsManager.Current.Network_ResolveHostnamePreferIPv4);

                    if (dnsResult.HasError)
                    {
                        var dnsErrorMessage = DNSClientHelper.FormatDNSClientResultError(dnsServerToResolve.Server, dnsResult);

                        AppendStatusMessage($"{Strings.DNSServer}: {dnsErrorMessage}");

                        continue;
                    }

                    resolvedDNSServers.Add(new ServerConnectionInfo(
                        dnsResult.Value.ToString(),
                        dnsServerToResolve.Port,
                        dnsServerToResolve.TransportProtocol)
                    );

                    // The lookups are compared by the hostname, it may resolve to another IP address the next time
                    _dnsServerInputs.TryAdd($"{dnsResult.Value}:{dnsServerToResolve.Port}",
                        $"{dnsServerToResolve.Server}:{dnsServerToResolve.Port}");
                }

                // Canceled (or the tab was closed) while the DNS servers were resolved
                if (cancellationToken.IsCancellationRequested)
                {
                    AppendStatusMessage(Strings.CanceledByUserMessage, StatusLevel.None);

                    Repeat.OnScanEnded(false, true);

                    EndQueryBeforeStart();

                    return;
                }

                // The same DNS server only once (e.g. "dns.google; 8.8.8.8"), otherwise its rows and summary are counted
                // twice
                resolvedDNSServers = [.. resolvedDNSServers.DistinctBy(x => (x.Server, x.Port, x.TransportProtocol))];

                // Create DNS lookup instance
                if (resolvedDNSServers.Count > 0)
                {
                    dnsLookup = new DNSLookup(dnsSettings, resolvedDNSServers);
                }
                else
                {
                    AppendStatusMessage(Strings.CouldNotParseOrResolveDNSServers);

                    EndQueryBeforeStart();

                    return;
                }
            }

            // No DNS server configured in Windows (e.g. no network connection)
            if (!dnsLookup.HasServers)
            {
                AppendStatusMessage(Strings.CouldNotParseOrResolveDNSServers);

                EndQueryBeforeStart();

                return;
            }

            dnsLookup.ResponseReceived += DNSLookup_ResponseReceived;
            dnsLookup.LookupError += DNSLookup_LookupError;
            dnsLookup.LookupComplete += DNSLookup_LookupComplete;

            dnsLookup.ResolveAsync(hosts, cancellationToken);
        }
        catch (Exception ex)
        {
            Log.Error("Error while starting the DNS lookup", ex);

            AppendStatusMessage(ex.Message);

            EndQueryBeforeStart();
        }
    }

    /// <summary>
    /// Gets the input of a lookup, a lookup is only compared with the previous lookup of the same input: host, DNS
    /// server, type and the settings that change the answer (e.g. recursion, query class).
    /// </summary>
    /// <param name="dnsServer">DNS server input.</param>
    private string GetLookupInput(string dnsServer)
    {
        var settings = SettingsManager.Current;

        return string.Join("|", Host, dnsServer, QueryType, settings.DNSLookup_QueryClass,
            settings.DNSLookup_Recursion, settings.DNSLookup_UseTCPOnly, settings.DNSLookup_AddDNSSuffix,
            settings.DNSLookup_UseCustomDNSSuffix, settings.DNSLookup_CustomDNSSuffix);
    }

    /// <summary>
    /// Ends a lookup that was not started (nothing to look up, no DNS server, an error or canceled before it started):
    /// also resets a cancel, otherwise the Query button stays disabled.
    /// </summary>
    private void EndQueryBeforeStart()
    {
        IsCanceling = false;
        IsRunning = false;
    }

    /// <summary>
    /// Applies the DNS server and type a host of the history was last looked up with (a host picked from the history,
    /// not a typed host). A renamed DNS server has its new name (see DNSLookupSettingsViewModel), if the DNS servers are
    /// no longer valid (e.g. deleted) the current DNS server is kept.
    /// </summary>
    /// <param name="host">Host as in the history.</param>
    public void ApplyHostHistory(string host)
    {
        if (IsRunning || IsCanceling)
            return;

        if (HostHistoryOptions.Find(SettingsManager.Current.DNSLookup_HostHistoryOptions, host) is not { } options)
            return;

        // Not selected by the user: not the default of new tabs (see DNSServer, QueryType)
        _isLoading = true;

        if (!string.IsNullOrWhiteSpace(options.DNSServer) && Models.Network.DNSServer
                .GetInvalidEntries(options.DNSServer, SettingsManager.Current.DNSLookup_DNSServers).Count == 0)
            DNSServer = options.DNSServer;

        if (QueryTypes.Contains(options.QueryType))
            QueryType = options.QueryType;

        _isLoading = false;
    }

    /// <summary>
    /// Cancels the running lookup.
    /// </summary>
    private void Cancel()
    {
        if (IsCanceling)
            return;

        IsCanceling = true;
        _cancellationTokenSource?.Cancel();
    }

    /// <summary>
    /// Called when the view is closed.
    /// </summary>
    public void OnClose()
    {
        // Prevent multiple calls
        if (_closed)
            return;

        _closed = true;

        // No repeated lookup in the background
        Repeat.Close();

        // Stop a running lookup
        if (IsRunning)
            Cancel();

        SettingsManager.Current.DNSLookup_DNSServers.CollectionChanged -= DNSServers_CollectionChanged;

        ConfigurationManager.Current.DNSLookupTabCount--;
    }

    /// <summary>
    /// Appends the specified message to the current status message, adding a new line if a message already exists.
    /// </summary>
    /// <param name="message">The status message text to append. Cannot be null.</param>
    private void AppendStatusMessage(string message, StatusLevel level = StatusLevel.Error)
    {
        if (!string.IsNullOrEmpty(StatusMessage))
            StatusMessage += Environment.NewLine;

        StatusMessage += message;

        StatusMessageLevel = StatusMessageLevel.MostSevere(level);
        IsStatusMessageDisplayed = true;
    }

    // Modify history list

    /// <summary>
    /// Exports the results.
    /// </summary>
    private Task Export()
    {
        var window = Application.Current.Windows.OfType<Window>().FirstOrDefault(x => x.IsActive) ??
                     Application.Current.MainWindow;

        var childWindow = new ExportChildWindow();

        var childWindowViewModel = new ExportViewModel(async instance =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;

            try
            {
                // The rows shown in the grid (search / filter) in the order shown (sorting). Copied on the UI thread,
                // exported in the background
                var results = ResultsView.GetItemsInViewOrder<DNSLookupRecordInfo>(instance.ExportAll, SelectedResults);

                await Task.Run(() => ExportManager.Export(instance.FilePath, instance.FileType, results));
            }
            catch (Exception ex)
            {
                Log.Error("Error while exporting data as " + instance.FileType, ex);

                await DialogHelper.ShowMessageAsync(window, Strings.Error,
                   Strings.AnErrorOccurredWhileExportingTheData + Environment.NewLine +
                   Environment.NewLine + ex.Message, ChildWindowIcon.Error);
            }

            SettingsManager.Current.DNSLookup_ExportFileType = instance.FileType;
            SettingsManager.Current.DNSLookup_ExportFilePath = instance.FilePath;
        }, _ =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;
        },
            [
                ExportFileType.Csv, ExportFileType.Xml, ExportFileType.Json
            ], true,
            SettingsManager.Current.DNSLookup_ExportFileType, SettingsManager.Current.DNSLookup_ExportFilePath);

        childWindow.Title = Strings.Export;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.Current.IsChildWindowOpen = true;

        return window.ShowChildWindowAsync(childWindow);
    }

    #endregion

    #region Events

    /// <summary>
    /// A DNS server was edited in the settings (removed and added again with the same ID): a new name is replaced in
    /// the DNS server input, so the input stays valid. A deleted DNS server is removed from the input (otherwise its
    /// name would be looked up as a hostname).
    /// </summary>
    private void DNSServers_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        switch (e.Action)
        {
            case NotifyCollectionChangedAction.Remove:
                var removed = e.OldItems?.OfType<DNSServerConnectionInfoProfile>().FirstOrDefault();
                _removedDNSServer = removed;

                // Not added again right after (edit, see DNSLookupSettingsViewModel): deleted
                if (removed != null)
                    Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
                    {
                        if (!ReferenceEquals(_removedDNSServer, removed))
                            return;

                        _removedDNSServer = null;
                        RemoveDNSServer(removed.Name);
                    }));
                break;
            case NotifyCollectionChangedAction.Add:
                var added = e.NewItems?.OfType<DNSServerConnectionInfoProfile>().FirstOrDefault();

                if (_removedDNSServer != null && added != null && added.Id != Guid.Empty &&
                    added.Id == _removedDNSServer.Id && added.Name != _removedDNSServer.Name)
                    RenameDNSServer(_removedDNSServer.Name, added.Name);

                _removedDNSServer = null;
                break;
        }
    }

    /// <summary>
    /// Replaces the name of a renamed DNS server in the input. Not a change of the input: the last used input (new tabs,
    /// see DNSLookupSettingsViewModel) isn't changed, the repetition goes on and the lookup is still compared with the
    /// previous one.
    /// </summary>
    private void RenameDNSServer(string oldName, string newName)
    {
        var oldInput = DNSServer;
        var newInput = NamedReferenceInput.ReplaceName(oldInput, oldName, newName);

        if (newInput == oldInput)
            return;

        var isLoading = _isLoading;

        _isLoading = true;
        _isRenamingDNSServer = true;

        DNSServer = newInput;

        _isRenamingDNSServer = false;
        _isLoading = isLoading;

        var oldLookupInput = GetLookupInput(oldInput);
        var newLookupInput = GetLookupInput(newInput);

        if (_lookupInput == oldLookupInput)
            _lookupInput = newLookupInput;

        if (_baselineInput == oldLookupInput)
            _baselineInput = newLookupInput;
    }

    /// <summary>
    /// Removes the name of a deleted DNS server from the input, the first DNS server if no other one is left (like a new
    /// tab). The last used input of new tabs is changed by DNSLookupSettingsViewModel.
    /// </summary>
    private void RemoveDNSServer(string name)
    {
        var newInput = NamedReferenceInput.ReplaceName(DNSServer, name, null);

        if (newInput == DNSServer)
            return;

        var isLoading = _isLoading;

        _isLoading = true;

        DNSServer = string.IsNullOrWhiteSpace(newInput)
            ? SettingsManager.Current.DNSLookup_DNSServers.FirstOrDefault()?.Name
            : newInput;

        _isLoading = isLoading;
    }

    /// <summary>
    /// Handles the ResponseReceived event of the DNS lookup: adds the rows of the query (records, or one row with the
    /// status) and counts the response for the summary of the DNS server.
    /// </summary>
    private void DNSLookup_ResponseReceived(object sender, DNSLookupResponseReceivedArgs e)
    {
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal,
            new Action(delegate
            {
                // The same group (name, collapsed state) if the PTR query of the DNS server timed out this time
                var server = $"{e.Rows[0].NameServerIPAddress}:{e.Rows[0].NameServerPort}";

                if (_dnsServerInputs.TryGetValue(server, out var input))
                    foreach (var row in e.Rows)
                        row.NameServerInput = input;

                if (!string.IsNullOrEmpty(e.Rows[0].NameServerHostName))
                    _dnsServerHostNames[server] = e.Rows[0].NameServerHostName;
                else if (_dnsServerHostNames.TryGetValue(server, out var hostName))
                    foreach (var row in e.Rows)
                        row.NameServerHostName = hostName;

                // Repeated lookup: shown when it is completed (see LookupComplete)
                if (_repeatRows != null)
                {
                    _repeatRows.AddRange(e.Rows);
                    return;
                }

                // Before the rows: the header of the DNS server is updated when a row is added
                AddToCounters(ServerSummaries, e.Rows[0]);

                foreach (var row in e.Rows)
                    Results.Add(row);
            }));
    }

    /// <summary>
    /// Counts the response of the row of a query: summary of the DNS server, records and errors.
    /// </summary>
    private void AddToCounters(Dictionary<string, DNSLookupServerSummary> summaries, DNSLookupRecordInfo row)
    {
        var server = row.NameServerAsString;

        if (!summaries.TryGetValue(server, out var summary))
        {
            summary = new DNSLookupServerSummary();
            summaries[server] = summary;
        }

        summary.Add(row.Response);

        RecordCount += row.Response.RecordCount;

        if (row.Response.Status != DNSLookupStatus.Answered)
            ErrorCount++;
    }

    /// <summary>
    /// Handles the LookupError event of the DNS lookup (unexpected error that ends the lookup of a DNS server).
    /// </summary>
    private void DNSLookup_LookupError(object sender, DNSLookupErrorArgs e)
    {
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal,
            new Action(() =>
            {
                AppendStatusMessage(string.IsNullOrEmpty(e.IPEndPoint)
                    ? $"{e.Query} ==> {e.ErrorMessage}"
                    : $"{e.Query} @ {e.IPEndPoint} ==> {e.ErrorMessage}");
            }));
    }

    /// <summary>
    /// Handles the LookupComplete event of the DNS lookup.
    /// </summary>
    private void DNSLookup_LookupComplete(object sender, EventArgs e)
    {
        // Queued like the records and errors of the lookup (same priority), so they are all shown before the lookup
        // ends - otherwise a new lookup started right away would clear the results first and get the old ones after.
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal,
            new Action(() =>
            {
                var isCanceled = IsCanceling;
                var isRepeat = _repeatRows != null;

                if (isCanceled)
                    AppendStatusMessage(Strings.CanceledByUserMessage, StatusLevel.None);

                // Repeated lookup: the new rows replace the rows of the last lookup (a canceled one keeps them)
                if (isRepeat && !isCanceled)
                {
                    RecordCount = 0;
                    ErrorCount = 0;

                    Dictionary<string, DNSLookupServerSummary> summaries = [];

                    foreach (var row in _repeatRows.DistinctBy(x => x.Response))
                        AddToCounters(summaries, row);

                    ServerSummaries = summaries;
                    Results.ReplaceAll(_repeatRows);
                }

                _repeatRows = null;

                if (!isCanceled)
                    CompareWithPreviousLookup(isRepeat);

                Repeat.OnScanEnded(!isCanceled, isCanceled);

                IsCanceling = false;
                IsRunning = false;
            }));
    }

    /// <summary>
    /// Compares the completed lookup with the previous completed lookup of the same input in this tab: marks the new
    /// records and the queries whose status changed, adds a row for a gone record. The lookup becomes the baseline of
    /// the next one. Called on the UI thread.
    /// </summary>
    /// <param name="isRepeat">The lookup was repeated automatically: changes are notified (see settings).</param>
    private void CompareWithPreviousLookup(bool isRepeat)
    {
        // The changes of the last comparison (manual lookup: rows of the last lookup were cleared)
        foreach (var row in Results)
            row.Change = DNSLookupRecordChange.None;

        var isSameInput = _baseline != null &&
                          string.Equals(_baselineInput, _lookupInput, StringComparison.OrdinalIgnoreCase);

        if (isSameInput)
        {
            var comparison = DNSLookupResultComparer.Compare(_baseline, Results);

            foreach (var row in comparison.New)
                row.Change = DNSLookupRecordChange.New;

            foreach (var row in comparison.Changed)
                row.Change = DNSLookupRecordChange.Changed;

            foreach (var row in comparison.Gone)
                Results.Add(row);

            RecordsNew = comparison.New.Count;
            RecordsGone = comparison.Gone.Count;
            QueriesChanged = comparison.Changed.Count;
            HasComparison = true;

            if (isRepeat)
                NotifyChanges(comparison);
        }
        else
        {
            HasComparison = false;
            RecordsNew = 0;
            RecordsGone = 0;
            QueriesChanged = 0;
        }

        // The changes are set after the rows were added (no live sorting / filtering)
        ResultsView.Refresh();

        // Records of a query that timed out are kept from the previous baseline (same input only)
        _baseline = DNSLookupResultComparer.CreateBaseline(Results, isSameInput ? _baseline : null);
        _baselineInput = _lookupInput;
        LastQueryTime = DateTime.Now;
    }

    /// <summary>
    /// Shows a notification / plays a sound (see settings) with the changes of a repeated lookup: one notification per
    /// lookup, up to three changes one per line, otherwise the counters. New records = up, gone records = down.
    /// </summary>
    private void NotifyChanges(DNSLookupComparison comparison)
    {
        var showPopup = SettingsManager.Current.DNSLookup_ShowNotificationPopup;
        var playSound = SettingsManager.Current.DNSLookup_NotificationSound;

        if (!showPopup && !playSound)
            return;

        // The same change at several DNS servers is one line (e.g. a record that was propagated)
        var lines = comparison.New.Select(x => (Row: x, Change: DNSLookupRecordChange.New))
            .Concat(comparison.Gone.Select(x => (Row: x, Change: DNSLookupRecordChange.Gone)))
            .Concat(comparison.Changed.Select(x => (Row: x, Change: DNSLookupRecordChange.Changed)))
            .Select(x => new NotificationLine(
                NotificationLine.JoinText(x.Row.Query,
                    x.Row.IsRecord
                        ? $"{x.Row.RecordType} {x.Row.Result}"
                        : DNSLookupResponseToStringConverter.ToLocalizedString(x.Row.Response)),
                DNSLookupRecordChangeToStringConverter.ToLocalizedString(x.Change),
                x.Change switch
                {
                    DNSLookupRecordChange.New => NotificationStatus.Up,
                    DNSLookupRecordChange.Gone => NotificationStatus.Down,
                    _ => NotificationStatus.Changed
                }))
            .Distinct()
            .ToList();

        if (lines.Count == 0)
            return;

        var summary = new[]
            {
                (Count: RecordsNew, Format: Strings.XNew, Status: NotificationStatus.Up),
                (Count: RecordsGone, Format: Strings.XGone, Status: NotificationStatus.Down),
                (Count: QueriesChanged, Format: Strings.XChanged, Status: NotificationStatus.Changed)
            }
            .Where(x => x.Count > 0)
            .Select(x => new NotificationLine(null, string.Format(x.Format, x.Count), x.Status)).ToList();

        var status = NotificationStatusHelper.FromChanges(RecordsNew, RecordsGone, QueriesChanged);

        NotificationManager.Show(new NotificationInfo(ApplicationName.DNSLookup, status, Host,
                NotificationManager.FormatChanges(lines, summary),
                SettingsManager.Current.DNSLookup_NotificationCloseTime)
            {
                Request = new ShowTabRequest(ApplicationName.DNSLookup, _tabId)
            },
            showPopup, playSound);
    }

    #endregion
}