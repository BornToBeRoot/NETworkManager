using log4net;
using MahApps.Metro.Controls;
using NETworkManager.Controls;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Export;
using NETworkManager.Models.Network;
using NETworkManager.Navigation;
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
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;

namespace NETworkManager.ViewModels;

/// <summary>
///     View model of the mDNS Discovery tool: browses the services advertised on the selected network interface
///     (see <see cref="MDNSBrowser" />) and shows them (Services) and the received DNS records (Records).
/// </summary>
public sealed class MDNSDiscoveryViewModel : ViewModelBase
{
    #region Variables

    private static readonly ILog Log = LogManager.GetLogger(typeof(MDNSDiscoveryViewModel));

    /// <summary>
    ///     Maximum effort (changed rows x all rows) to add / remove rows one by one, like the Port Scanner: WPF inserts
    ///     every row into the sorted view with a linear search. Above, the rows are replaced with one reset.
    /// </summary>
    private const long MaxRowChangesOneByOne = 10_000_000;

    private CancellationTokenSource _cancellationTokenSource;
    private Task _browseTask = Task.CompletedTask;

    // Running reload of the interfaces (refresh button or view shown again): a run command waits for it (see OpenAsync)
    private Task _interfacesTask = Task.CompletedTask;

    // A browse until stopped is paused while the view is hidden (like the auto refresh of other tools) and resumed
    // with the same interface, service type and cache when it is shown again
    private MDNSInterfaceInfo _browseInterface;
    private IReadOnlyList<string> _browseServiceTypes;
    private MDNSServiceCache _browseCache;
    private bool _isPaused;

    // The view is shown (OnViewVisible / OnViewHide): a pending resume is only done while it is shown
    private bool _isViewVisible = true;

    // Request to fill in only (run command) that arrived while browsing: filled in when the browse has ended, so a
    // running browse is not stopped and its input not changed (see OpenAsync)
    private ApplicationRequest _pendingFillIn;

    // Number of the last request of OpenAsync (run command), see there
    private int _openRequestId;

    // The browser reports detached snapshots from a worker thread; the latest one is merged into the rows by the
    // flush timer (like the results buffer of the scanners), so the dispatcher isn't called per snapshot.
    private MDNSDiscoverySnapshot _pendingSnapshot;
    private readonly DispatcherTimer _flushTimer;
    private readonly Stopwatch _browseStopwatch = new();

    // Rows by key (service: full name, record: id), so a new snapshot updates the existing rows
    private readonly Dictionary<string, MDNSServiceInfo> _serviceRows = new(DNSNameComparer.Instance);
    private readonly Dictionary<string, MDNSRecordInfo> _recordRows = new(StringComparer.Ordinal);

    /// <summary>
    ///     Gets the network interfaces with multicast support.
    /// </summary>
    public ObservableCollection<MDNSInterfaceInfo> Interfaces { get; } = [];

    /// <summary>
    ///     Gets or sets the network interface to browse on.
    /// </summary>
    public MDNSInterfaceInfo SelectedInterface
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;

            // Another interface was selected: the message that the last used one is not available no longer applies
            // (set again after the selection by SetInterfaces)
            _showInterfaceNotAvailableOnBrowse = false;

            if (IsStatusMessageDisplayed && StatusMessage == _interfaceNotAvailableMessage)
                IsStatusMessageDisplayed = false;

            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     History and service type profiles of the service type input (like the ports of the Port Scanner).
    /// </summary>
    private readonly InputSuggestions _serviceTypeSuggestions = InputSuggestions.ForMDNSDiscoveryServiceTypes();

    /// <summary>
    ///     Gets the history and the service type profiles (grouped) of the service type input.
    /// </summary>
    public ICollectionView ServiceTypeSuggestions => _serviceTypeSuggestions.View;

    /// <summary>
    ///     Gets the names of the service type profiles, for the Tab completion of the service type input.
    /// </summary>
    public IEnumerable<string> ServiceTypeProfileNames => _serviceTypeSuggestions.ProfileNames;

    /// <summary>
    ///     Gets or sets the service types to browse: <c>*</c>, service types (e.g. <c>_ipp._tcp</c>) and / or names
    ///     of service type profiles, separated by ";" (e.g. <c>Printers; _ssh._tcp</c>).
    /// </summary>
    public string ServiceType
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
    ///     Gets the durations of a browse in seconds (0 = until stopped).
    /// </summary>
    public IReadOnlyList<int> Durations => MDNSBrowser.Durations;

    /// <summary>
    ///     Gets or sets the duration of a browse in seconds (0 = until stopped).
    /// </summary>
    public int SelectedDuration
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
    ///     Gets a value indicating whether a browse is running.
    /// </summary>
    public bool IsRunning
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
    ///     Gets a value indicating whether the interfaces are reloaded (refresh button, reload animation).
    /// </summary>
    public bool IsInterfacesLoading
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
    ///     Gets a value indicating whether a running browse is being stopped.
    /// </summary>
    public bool IsCanceling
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
    ///     Gets a value indicating whether a browse was started (counters, empty state).
    /// </summary>
    public bool IsBrowsed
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
    ///     Gets the seconds since the browse was started (progress bar).
    /// </summary>
    public double SecondsElapsed
    {
        get;
        private set
        {
            if (Math.Abs(value - field) < 0.01)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Gets the duration of the running browse in seconds (0 = until stopped, progress bar).
    /// </summary>
    public int BrowseDuration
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
    ///     Gets the time when the last browse ended.
    /// </summary>
    public DateTime? LastScanTime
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
    ///     Gets the status message to display.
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

    /// <summary>
    ///     Delays filtering the results while the user is typing (see <see cref="Search" />).
    /// </summary>
    private readonly SearchDelay _searchDelay;

    /// <summary>
    ///     Gets or sets the search text for filtering the services (name, type, hostname, port, addresses, TXT
    ///     records) and the records (name, type, value).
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
    ///     Gets the discovered services.
    /// </summary>
    public ObservableRangeCollection<MDNSServiceInfo> Results { get; } = [];

    /// <summary>
    ///     Gets the filtered and sorted view of the services.
    /// </summary>
    public ICollectionView ResultsView { get; }

    /// <summary>
    ///     Gets or sets the selected service.
    /// </summary>
    public MDNSServiceInfo SelectedResult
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
    ///     Gets or sets the selected services.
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
    ///     Gets the received DNS records.
    /// </summary>
    public ObservableRangeCollection<MDNSRecordInfo> Records { get; } = [];

    /// <summary>
    ///     Gets the filtered and sorted view of the records.
    /// </summary>
    public ICollectionView RecordsView { get; }

    /// <summary>
    ///     Gets or sets the selected record.
    /// </summary>
    public MDNSRecordInfo SelectedRecord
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
    ///     Gets or sets the selected records.
    /// </summary>
    public IList SelectedRecords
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
    ///     Gets or sets a value indicating whether the raw DNS records are shown instead of the services (like the raw
    ///     JSON of the RDAP). <see cref="ExportCommand" /> exports what is shown.
    /// </summary>
    public bool ShowRecords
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

    #endregion

    #region Constructor, load settings

    /// <summary>
    ///     Initializes a new instance of the <see cref="MDNSDiscoveryViewModel" /> class.
    /// </summary>
    public MDNSDiscoveryViewModel()
    {
        // Services sorted by type and name, filtered by the search
        ResultsView = CollectionViewSource.GetDefaultView(Results);
        ResultsView.SortDescriptions.Add(new SortDescription(nameof(MDNSServiceInfo.ServiceType), ListSortDirection.Ascending));
        ResultsView.SortDescriptions.Add(new SortDescription(nameof(MDNSServiceInfo.Name), ListSortDirection.Ascending));
        ResultsView.Filter = o =>
        {
            if (string.IsNullOrEmpty(Search))
                return true;

            if (o is not MDNSServiceInfo info)
                return false;

            bool Matches(string value) => value?.Contains(Search, StringComparison.OrdinalIgnoreCase) == true;

            return Matches(info.Name) ||
                   Matches(info.ServiceType) ||
                   Matches(info.Hostname) ||
                   Matches(info.Port?.ToString()) ||
                   Matches(info.Addresses) ||
                   Matches(info.TXTRecords);
        };

        // Hostname, port, addresses and TXT records can arrive after the service was added - filter it again when
        // they change. Only enabled while searching, see ApplySearch.
        var liveShaping = (ICollectionViewLiveShaping)ResultsView;
        liveShaping.LiveFilteringProperties.Add(nameof(MDNSServiceInfo.Hostname));
        liveShaping.LiveFilteringProperties.Add(nameof(MDNSServiceInfo.Port));
        liveShaping.LiveFilteringProperties.Add(nameof(MDNSServiceInfo.Addresses));
        liveShaping.LiveFilteringProperties.Add(nameof(MDNSServiceInfo.TXTRecords));

        // Records sorted by name and type, their values don't change (only the TTL)
        RecordsView = CollectionViewSource.GetDefaultView(Records);
        RecordsView.SortDescriptions.Add(new SortDescription(nameof(MDNSRecordInfo.Name), ListSortDirection.Ascending));
        RecordsView.SortDescriptions.Add(new SortDescription(nameof(MDNSRecordInfo.Type), ListSortDirection.Ascending));
        RecordsView.Filter = o =>
        {
            if (string.IsNullOrEmpty(Search))
                return true;

            if (o is not MDNSRecordInfo info)
                return false;

            return info.Name.Contains(Search, StringComparison.OrdinalIgnoreCase) ||
                   info.Type.Contains(Search, StringComparison.OrdinalIgnoreCase) ||
                   info.Value.Contains(Search, StringComparison.OrdinalIgnoreCase);
        };

        _searchDelay = new SearchDelay(GlobalStaticConfiguration.SearchDispatcherTimerTimeSpan, ApplySearch);

        _flushTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };

        _flushTimer.Tick += (_, _) => FlushSnapshot();

        LoadSettings();

        SettingsManager.Current.MDNSDiscovery_ServiceTypeProfiles.CollectionChanged +=
            ServiceTypeProfiles_CollectionChanged;

        LoadInterfaces();

        // Screenshot mode: results right away (like the dashboard)
        if (ScreenshotData.IsEnabled)
            ShowScreenshotData();
    }

    private void LoadSettings()
    {
        ServiceType = MDNSServiceTypeProfile.TryResolve(SettingsManager.Current.MDNSDiscovery_ServiceType,
            SettingsManager.Current.MDNSDiscovery_ServiceTypeProfiles, out _)
            ? SettingsManager.Current.MDNSDiscovery_ServiceType
            : GlobalStaticConfiguration.MDNSDiscovery_ServiceType;

        SelectedDuration = Durations.Contains(SettingsManager.Current.MDNSDiscovery_Duration)
            ? SettingsManager.Current.MDNSDiscovery_Duration
            : GlobalStaticConfiguration.MDNSDiscovery_Duration;
    }

    #endregion

    #region ICommands & Actions

    /// <summary>
    ///     Gets the command to start or stop the browse.
    /// </summary>
    public ICommand BrowseCommand => new RelayCommand(_ => BrowseAction(), Browse_CanExecute);

    private bool Browse_CanExecute(object parameter)
    {
        return !DialogHelper.IsAnyDialogOpen() && !IsInterfacesLoading && (IsRunning || SelectedInterface != null);
    }

    private void BrowseAction()
    {
        if (IsRunning)
            Stop();
        else
            _browseTask = Browse();
    }

    /// <summary>
    ///     Gets the command to reload the network interfaces.
    /// </summary>
    public ICommand RefreshInterfacesCommand => new RelayCommand(_ => RefreshInterfacesAction(), RefreshInterfaces_CanExecute);

    private bool RefreshInterfaces_CanExecute(object parameter)
    {
        return !IsRunning && !IsInterfacesLoading && !DialogHelper.IsAnyDialogOpen();
    }

    private void RefreshInterfacesAction()
    {
        _interfacesTask = RefreshInterfaces();
    }

    /// <summary>
    ///     Gets the command to filter the results right away (Enter in the search box, see
    ///     <see cref="SearchTextBoxHelper" />).
    /// </summary>
    public ICommand ApplySearchCommand => _searchDelay.ApplyCommand;

    /// <summary>
    ///     Gets the command to show the details of all services.
    /// </summary>
    public ICommand ExpandAllCommand => new RelayCommand(_ => SetIsExpanded(true));

    /// <summary>
    ///     Gets the command to hide the details of all services.
    /// </summary>
    public ICommand CollapseAllCommand => new RelayCommand(_ => SetIsExpanded(false));

    private void SetIsExpanded(bool isExpanded)
    {
        foreach (var service in Results)
            service.IsExpanded = isExpanded;
    }

    /// <summary>
    ///     Gets the command to copy a value of all selected services (one per line, in the order shown in the grid).
    ///     Parameter: <c>Name</c>, <c>FullName</c>, <c>ServiceType</c>, <c>Hostname</c>, <c>Port</c>, <c>Addresses</c>,
    ///     <c>TXTRecords</c> or <c>Details</c> (all values of a service).
    /// </summary>
    public ICommand CopySelectedResultsCommand => new RelayCommand(CopySelectedResultsAction);

    private void CopySelectedResultsAction(object parameter)
    {
        Func<MDNSServiceInfo, string> selector = parameter switch
        {
            "Name" => x => x.Name,
            "FullName" => x => x.FullName,
            "ServiceType" => x => x.ServiceType,
            "Hostname" => x => x.Hostname,
            "Port" => x => x.Port?.ToString(CultureInfo.InvariantCulture),
            "Addresses" => x => x.Addresses,
            "TXTRecords" => x => x.TXTRecords,
            "Details" => x => string.Join(Environment.NewLine,
                new[] { x.FullName, $"{x.Hostname}\t{x.Port}\t{x.Addresses}", x.TXTRecords }
                    .Where(value => !string.IsNullOrEmpty(value?.Trim()))),
            _ => null
        };

        if (selector == null)
            return;

        var separator = parameter is "Details" or "TXTRecords" ? Environment.NewLine + Environment.NewLine : Environment.NewLine;

        ClipboardHelper.SetClipboard(string.Join(separator,
            ResultsView.GetSelectedItemsInViewOrder<MDNSServiceInfo>(SelectedResults).Select(selector)
                .Where(x => !string.IsNullOrEmpty(x)).Distinct()));
    }

    /// <summary>
    ///     Gets the command to copy a value of all selected records (one per line, in the order shown in the grid).
    ///     Parameter: <c>Name</c>, <c>Value</c> or <c>Details</c> (name, type, class, TTL and value).
    /// </summary>
    public ICommand CopySelectedRecordsCommand => new RelayCommand(CopySelectedRecordsAction);

    private void CopySelectedRecordsAction(object parameter)
    {
        Func<MDNSRecordInfo, string> selector = parameter switch
        {
            "Name" => x => x.Name,
            "Value" => x => x.Value,
            "Details" => x => $"{x.Name}\t{x.Type}\t{x.Class}\t{x.TTL}\t{x.Value}",
            _ => null
        };

        if (selector == null)
            return;

        var values = RecordsView.GetSelectedItemsInViewOrder<MDNSRecordInfo>(SelectedRecords).Select(selector);

        // Every record is one line; names are listed once
        ClipboardHelper.SetClipboard(string.Join(Environment.NewLine,
            parameter is "Name" ? values.Distinct() : values));
    }

    /// <summary>
    ///     Gets the command to export the services or the records (what is shown, see <see cref="ShowRecords" />).
    /// </summary>
    public ICommand ExportCommand => new RelayCommand(_ => ExportAction(), Export_CanExecute);

    /// <summary>
    ///     Checks if the export command can be executed (only with services / records in the list shown).
    /// </summary>
    private bool Export_CanExecute(object parameter) =>
        !DialogHelper.IsAnyDialogOpen() && !(ShowRecords ? RecordsView : ResultsView).IsEmpty;

    private void ExportAction()
    {
        _ = Export();
    }

    #endregion

    #region Methods

    /// <summary>
    ///     Loads the network interfaces right away (constructor: a run command may browse right after the view was
    ///     created). Shown again: see <see cref="ReloadInterfacesInBackground" />.
    /// </summary>
    private void LoadInterfaces()
    {
        try
        {
            SetInterfaces(GetInterfaces());
        }
        catch (Exception ex)
        {
            LoadInterfacesFailed(ex);
        }
    }

    /// <summary>
    ///     Reloads the network interfaces with the refresh button: takes at least the refresh interval, so the reload
    ///     animation is visible and the reload can't be spammed (like the other refresh buttons).
    /// </summary>
    private async Task RefreshInterfaces()
    {
        IsInterfacesLoading = true;

        try
        {
            var interfaces = await TaskHelper.WithMinimumDurationAsync(() => Task.Run(GetInterfaces),
                GlobalStaticConfiguration.ApplicationUIRefreshInterval);

            SetInterfaces(interfaces);
        }
        catch (Exception ex)
        {
            LoadInterfacesFailed(ex);
        }
        finally
        {
            IsInterfacesLoading = false;
        }
    }

    /// <summary>
    ///     Gets the interfaces with multicast support (screenshot mode: a sample interface instead of the real ones).
    /// </summary>
    private static IReadOnlyList<MDNSInterfaceInfo> GetInterfaces()
    {
        return ScreenshotData.IsEnabled ? ScreenshotData.CreateMDNSInterfaces() : MDNSBrowser.GetInterfaces();
    }

    /// <summary>
    ///     Screenshot mode (<c>--screenshot</c>): shows sample services and records instead of a browse (no sockets,
    ///     settings or history are changed).
    /// </summary>
    private void ShowScreenshotData()
    {
        IsStatusMessageDisplayed = false;

        var snapshot = ScreenshotData.CreateMDNSDiscoverySnapshot(SelectedInterface?.Name ?? string.Empty);

        _serviceRows.Clear();
        _recordRows.Clear();
        Results.Clear();
        Records.Clear();
        Merge(Results, _serviceRows, snapshot.Services, x => x.FullName, (row, value) => row.UpdateFrom(value));
        Merge(Records, _recordRows, snapshot.Records, x => x.Id, (row, value) => row.UpdateFrom(value));

        IsBrowsed = true;
        LastScanTime = DateTime.Now;
    }

    /// <summary>
    ///     Shows the interfaces and selects the previous (or last used) one.
    /// </summary>
    private void SetInterfaces(IReadOnlyList<MDNSInterfaceInfo> interfaces)
    {
        var id = SelectedInterface?.Id ?? SettingsManager.Current.MDNSDiscovery_InterfaceId;

        Interfaces.Clear();

        foreach (var networkInterface in interfaces)
            Interfaces.Add(networkInterface);

        var previousInterface = Interfaces.FirstOrDefault(x => x.Id == id);

        SelectedInterface = previousInterface ?? Interfaces.FirstOrDefault();

        Log.Debug($"Found {Interfaces.Count} network interfaces with multicast support, selected: \"{SelectedInterface?.Name}\".");

        if (SelectedInterface == null)
        {
            SetStatusMessage(Strings.MDNSDiscovery_NoInterface, StatusLevel.Warning);
        }
        // The last used interface is gone (e.g. a USB adapter or VPN): say which one is used instead, also a run
        // command browses on it right away
        // (not the sample interface of the screenshot mode)
        else if (previousInterface == null && !string.IsNullOrEmpty(id) && !ScreenshotData.IsEnabled)
        {
            Log.Info($"Network interface \"{id}\" is not available, \"{SelectedInterface.Name}\" is used.");

            _interfaceNotAvailableMessage = string.Format(Strings.MDNSDiscovery_InterfaceNotAvailable, SelectedInterface.Name);
            _showInterfaceNotAvailableOnBrowse = true;

            SetStatusMessage(_interfaceNotAvailableMessage, StatusLevel.Warning);
        }
        // Messages of an earlier load that no longer apply (not the error of a browse, it starts like the load error)
        else if (StatusMessage is not null &&
                 (StatusMessage == Strings.MDNSDiscovery_NoInterface || StatusMessage == _interfaceNotAvailableMessage ||
                  StatusMessage == _loadInterfacesErrorMessage))
        {
            IsStatusMessageDisplayed = false;
        }
    }

    // Message of the last load if the last used interface was not available (removed when it applies no longer). Shown
    // again by the next browse (which clears the messages), e.g. a run command right after the view was created.
    private string _interfaceNotAvailableMessage;
    private bool _showInterfaceNotAvailableOnBrowse;

    // Message of the last failed load of the interfaces (removed by the next successful load)
    private string _loadInterfacesErrorMessage;

    private void LoadInterfacesFailed(Exception ex)
    {
        Log.Error("Cannot load the network interfaces with multicast support.", ex);

        _loadInterfacesErrorMessage = Strings.MDNSDiscovery_Failed + Environment.NewLine + ex.Message;

        SetStatusMessage(_loadInterfacesErrorMessage, StatusLevel.Error);
    }

    /// <summary>
    ///     Shows a message below the input (replaces the previous one).
    /// </summary>
    private void SetStatusMessage(string message, StatusLevel level)
    {
        StatusMessage = message;
        StatusMessageLevel = level;
        IsStatusMessageDisplayed = true;
    }

    /// <summary>
    ///     Browses on the selected interface until the duration expires or <see cref="Stop" /> is called. The results
    ///     are updated while browsing and kept afterward.
    /// </summary>
    private async Task Browse()
    {
        if (IsRunning || SelectedInterface == null)
            return;

        // Service type profiles in the input (e.g. "Printers; _ssh._tcp") are replaced by their service types. The
        // input is validated, but a profile may have been renamed or deleted since.
        if (!MDNSServiceTypeProfile.TryResolve(ServiceType, SettingsManager.Current.MDNSDiscovery_ServiceTypeProfiles,
                out var serviceTypes))
        {
            SetStatusMessage(Strings.MDNSDiscovery_InvalidServiceType, StatusLevel.Error);

            return;
        }

        if (ScreenshotData.IsEnabled)
        {
            ShowScreenshotData();

            return;
        }

        _isPaused = false;

        _browseInterface = SelectedInterface;
        _browseServiceTypes = serviceTypes;
        _browseCache = new MDNSServiceCache(_browseServiceTypes, _browseInterface.Name);

        // * and a single profile name are already in the list, only other inputs are added to the history
        if (ServiceType.Trim() != "*" &&
            MDNSServiceTypeProfile.FindByName(SettingsManager.Current.MDNSDiscovery_ServiceTypeProfiles, ServiceType) == null)
            ListHelper.Modify(SettingsManager.Current.MDNSDiscovery_ServiceTypeHistory, ServiceType.Trim(),
                SettingsManager.Current.General_HistoryListEntries);

        SettingsManager.Current.MDNSDiscovery_ServiceType = ServiceType;
        SettingsManager.Current.MDNSDiscovery_Duration = SelectedDuration;
        SettingsManager.Current.MDNSDiscovery_InterfaceId = _browseInterface.Id;

        IsStatusMessageDisplayed = false;
        StatusMessage = string.Empty;
        StatusMessageLevel = StatusLevel.None;

        // Browses on another interface than the last used one (not available)
        if (_showInterfaceNotAvailableOnBrowse)
        {
            _showInterfaceNotAvailableOnBrowse = false;

            SetStatusMessage(_interfaceNotAvailableMessage, StatusLevel.Warning);
        }

        ClearResults();

        await Run(SelectedDuration);
    }

    private void ClearResults()
    {
        Results.Clear();
        Records.Clear();
        _serviceRows.Clear();
        _recordRows.Clear();
        Interlocked.Exchange(ref _pendingSnapshot, null);
    }

    /// <summary>
    ///     Runs the browse of <see cref="_browseInterface" /> / <see cref="_browseServiceTypes" /> with
    ///     <see cref="_browseCache" /> (new browse or resumed after a pause, the rows are kept).
    /// </summary>
    /// <param name="duration">Duration in seconds, 0 = until stopped.</param>
    /// <param name="isResumed">Continues a paused browse.</param>
    private async Task Run(int duration, bool isResumed = false)
    {
        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = new CancellationTokenSource();

        using var timeout = new CancellationTokenSource();

        using var linked =
            CancellationTokenSource.CreateLinkedTokenSource(_cancellationTokenSource.Token, timeout.Token);

        BrowseDuration = duration;
        SecondsElapsed = 0;
        IsBrowsed = true;
        IsCanceling = false;
        IsRunning = true;

        _browseStopwatch.Reset();
        _flushTimer.Start();

        try
        {
            // The IP address can have changed since the interfaces were loaded or the browse was paused (e.g. another
            // WLAN): the services of the previous network are dropped
            var currentInterface = await GetCurrentInterface(_browseInterface, isResumed, linked.Token);

            if (currentInterface != _browseInterface)
            {
                Log.Info($"Network interface \"{currentInterface.Name}\" has changed, a new browse is started.");

                _browseInterface = currentInterface;
                _browseCache = new MDNSServiceCache(_browseServiceTypes, currentInterface.Name);

                ClearResults();
            }

            var networkInterface = _browseInterface;
            var serviceTypes = _browseServiceTypes;
            var cache = _browseCache;

            // The time starts right before the browse, reading the interfaces can take a while
            if (isResumed)
                cache.Restart(DateTimeOffset.UtcNow);

            if (duration > 0)
                timeout.CancelAfter(TimeSpan.FromSeconds(duration));

            _browseStopwatch.Start();

            await Task.Run(() => MDNSBrowser.BrowseAsync(networkInterface, serviceTypes,
                snapshot => Interlocked.Exchange(ref _pendingSnapshot, snapshot), linked.Token, cache));
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested)
        {
            // Stopped before the duration expired (until stopped / paused: the normal end)
            if (_cancellationTokenSource.IsCancellationRequested && duration > 0)
                SetStatusMessage(Strings.CanceledByUserMessage, StatusLevel.None);
        }
        catch (Exception ex)
        {
            Log.Error("mDNS Discovery service discovery failed.", ex);

            SetStatusMessage(Strings.MDNSDiscovery_Failed + Environment.NewLine + ex.Message, StatusLevel.Error);
        }
        finally
        {
            _flushTimer.Stop();
            _browseStopwatch.Stop();

            FlushSnapshot();

            LastScanTime = DateTime.Now;

            IsCanceling = false;
            IsRunning = false;

            // Not if paused: the browse continues when the view is shown
            if (!_isPaused)
                FillInPendingRequest();
        }
    }

    /// <summary>
    ///     Gets the current data (e.g. IP address) of an interface. The known data is used if the interfaces can't be
    ///     read or the interface is not found.
    /// </summary>
    /// <param name="networkInterface">Known data of the interface.</param>
    /// <param name="waitForAddresses">
    ///     Waits up to 10 seconds if the interface or its IPv4 / IPv6 address is missing (paused browse: e.g. DHCP after
    ///     a reconnect). A new browse starts right away.
    /// </param>
    /// <param name="cancellationToken">Ends the wait.</param>
    private static async Task<MDNSInterfaceInfo> GetCurrentInterface(MDNSInterfaceInfo networkInterface,
        bool waitForAddresses, CancellationToken cancellationToken)
    {
        try
        {
            for (var retry = 0;; retry++)
            {
                var currentInterface =
                    (await Task.Run(GetInterfaces)).FirstOrDefault(x => x.Id == networkInterface.Id);

                if (!waitForAddresses || retry == 10 ||
                    currentInterface?.HasAddressFamiliesOf(networkInterface) == true)
                    return currentInterface ?? networkInterface;

                await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Warn($"Cannot read the current IP address of the network interface \"{networkInterface.Name}\".", ex);

            return networkInterface;
        }
    }

    /// <summary>
    ///     Stops the running browse (the results are kept).
    /// </summary>
    private void Stop()
    {
        if (!IsRunning)
            return;

        IsCanceling = true;
        _cancellationTokenSource?.Cancel();
    }

    /// <summary>
    ///     Opens the tool with service types / profiles (run command). <see cref="ApplicationRequest.Start" /> = false
    ///     only fills in the input: a running (or paused) browse is not stopped, the input is filled in when it has
    ///     ended (see <see cref="_pendingFillIn" />).
    /// </summary>
    /// <param name="request">Request with the service types / profiles as target.</param>
    public async Task OpenAsync(ApplicationRequest request)
    {
        if (!MDNSServiceTypeProfile.TryResolve(request.Target, SettingsManager.Current.MDNSDiscovery_ServiceTypeProfiles,
                out _))
            return;

        // The last request wins: an earlier one that is still waiting for the browse to end gives up (see below)
        var requestId = ++_openRequestId;

        if (!request.Start)
        {
            _pendingFillIn = request;

            if (!IsRunning && !_isPaused)
                FillInPendingRequest();

            return;
        }

        // A newer request than a pending fill in
        _pendingFillIn = null;

        // A paused browse is not resumed: the view was just shown (OnViewVisible) and a resume may wait for the same
        // browse to end - it would win and this request would be ignored (IsRunning)
        _isPaused = false;

        // Browse on the current interfaces (e.g. the network was connected since the view was last shown)
        await _interfacesTask;

        Stop();

        await _browseTask;

        // A newer request arrived while the interfaces were loaded or the browse was ending (e.g. two run commands right
        // after each other): it is used instead - otherwise this one would change the input of the newer browse and
        // lose track of it
        if (requestId != _openRequestId)
            return;

        FillIn(request);

        _browseTask = Browse();

        // Another tool was selected while the interfaces were loaded: a browse until stopped is paused right away
        if (!_isViewVisible)
            OnViewHide();

        await _browseTask;
    }

    /// <summary>
    ///     Fills in the request to fill in only that arrived while browsing (see <see cref="OpenAsync" />).
    /// </summary>
    private void FillInPendingRequest()
    {
        var request = _pendingFillIn;

        _pendingFillIn = null;

        if (request != null)
            FillIn(request);
    }

    /// <summary>
    ///     Fills in the service types / profiles and the duration of a request (e.g. "mdns printers 30", otherwise the
    ///     selected duration is kept).
    /// </summary>
    private void FillIn(ApplicationRequest request)
    {
        ServiceType = request.Target;

        // Also replaces an invalid text in the input (not set in ServiceType) if the value is the same as before
        OnPropertyChanged(nameof(ServiceType));

        if (request is MDNSDiscoveryRequest { Duration: { } duration } && Durations.Contains(duration))
            SelectedDuration = duration;
    }

    /// <summary>
    ///     Called when the view is shown: resumes a paused browse (see <see cref="OnViewHide" />), otherwise reloads
    ///     the interfaces in the background (not while browsing).
    /// </summary>
    public void OnViewVisible()
    {
        _isViewVisible = true;

        if (_isPaused)
        {
            _ = Resume();

            return;
        }

        if (!IsRunning && !IsInterfacesLoading)
            _interfacesTask = ReloadInterfacesInBackground();
    }

    /// <summary>
    ///     Reloads the interfaces when the view is shown again, in the background: reading the IP properties of every
    ///     adapter can take a while (many virtual adapters). No reload animation (not requested by the user). If a
    ///     browse was started meanwhile (e.g. run command), the result is dropped - the browse keeps its interface.
    /// </summary>
    private async Task ReloadInterfacesInBackground()
    {
        try
        {
            var interfaces = await Task.Run(GetInterfaces);

            if (!IsRunning && !IsInterfacesLoading)
                SetInterfaces(interfaces);
        }
        catch (Exception ex)
        {
            LoadInterfacesFailed(ex);
        }
    }

    /// <summary>
    ///     Called when the view is hidden. A browse with a duration continues in the background like the scanners, a
    ///     browse until stopped is paused (like the auto refresh of other tools) and resumed when the view is shown.
    /// </summary>
    public void OnViewHide()
    {
        _isViewVisible = false;

        // Not a browse that is being stopped (Stop pressed, then another tool selected): it would be resumed
        if (!IsRunning || IsCanceling || BrowseDuration != 0)
            return;

        _isPaused = true;

        Stop();
    }

    /// <summary>
    ///     Resumes a paused browse with the same cache: the rows are kept, the questions are asked again and services
    ///     that don't answer (e.g. switched off during the pause) are removed.
    /// </summary>
    private async Task Resume()
    {
        // The pause may still be ending (shown again right away)
        await _browseTask;

        // Not if a new browse was started meanwhile (e.g. run command), or the view was hidden again while the pause
        // was ending (it stays paused and is resumed when the view is shown)
        if (!_isPaused || IsRunning || !_isViewVisible)
            return;

        _isPaused = false;

        await (_browseTask = Run(0, true));
    }

    private Task Export()
    {
        var window = DialogHelper.GetActiveWindow();

        var exportRecords = ShowRecords;

        // The rows selected now: a browse goes on while the dialog is open and removes expired rows (also from the
        // selection)
        var selectedRecords = CopyRecords(RecordsView.GetSelectedItemsInViewOrder<MDNSRecordInfo>(SelectedRecords));
        var selectedServices = CopyServices(ResultsView.GetSelectedItemsInViewOrder<MDNSServiceInfo>(SelectedResults));

        var childWindow = new ExportChildWindow();

        var childWindowViewModel = new ExportViewModel(async instance =>
        {
            childWindow.IsOpen = false;

            try
            {
                // Copy the rows on the UI thread (they are updated while browsing) and export them in the
                // background. In the order shown in the grid.
                if (exportRecords)
                {
                    var records = instance.ExportAll
                        ? CopyRecords(RecordsView.GetItemsInViewOrder<MDNSRecordInfo>())
                        : selectedRecords;

                    await Task.Run(() => ExportManager.Export(instance.FilePath, instance.FileType, records));
                }
                else
                {
                    var services = instance.ExportAll
                        ? CopyServices(ResultsView.GetItemsInViewOrder<MDNSServiceInfo>())
                        : selectedServices;

                    await Task.Run(() => ExportManager.Export(instance.FilePath, instance.FileType, services));
                }
            }
            catch (Exception ex)
            {
                Log.Error("Error while exporting data as " + instance.FileType, ex);

                await DialogHelper.ShowMessageAsync(window, Strings.Error,
                    Strings.AnErrorOccurredWhileExportingTheData + Environment.NewLine +
                    Environment.NewLine + ex.Message, ChildWindowIcon.Error);
            }

            SettingsManager.Current.MDNSDiscovery_ExportFileType = instance.FileType;
            SettingsManager.Current.MDNSDiscovery_ExportFilePath = instance.FilePath;
        }, _ =>
        {
            childWindow.IsOpen = false;
        }, [
            ExportFileType.Csv, ExportFileType.Xml, ExportFileType.Json
        ], (exportRecords ? selectedRecords.Length : selectedServices.Length) > 0,
        SettingsManager.Current.MDNSDiscovery_ExportFileType,
        SettingsManager.Current.MDNSDiscovery_ExportFilePath);

        childWindow.Title = Strings.Export;

        childWindow.DataContext = childWindowViewModel;

        return window.ShowChildWindowAsync(childWindow);
    }

    private static MDNSRecordInfo[] CopyRecords(IEnumerable<MDNSRecordInfo> records) =>
        records.Select(x => new MDNSRecordInfo(x.Id, x.Name, x.Type, x.Value, x.NetworkInterface, x.CacheFlush,
            x.TTL)).ToArray();

    private static MDNSServiceInfo[] CopyServices(IEnumerable<MDNSServiceInfo> services) =>
        services.Select(x => new MDNSServiceInfo(x.FullName, x.Name, x.ServiceType, x.NetworkInterface, x.Hostname,
            x.Port, x.Priority, x.Weight, x.Addresses, x.TXTRecords, x.TTL)).ToArray();

    #endregion

    #region Events

    /// <summary>
    ///     A service type profile was renamed or deleted in the settings: its name is replaced in (or removed from) the
    ///     input, otherwise it would not be valid anymore.
    /// </summary>
    private void ServiceTypeProfiles_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action is not (NotifyCollectionChangedAction.Replace or NotifyCollectionChangedAction.Remove))
            return;

        var oldName = ((MDNSServiceTypeProfileInfo)e.OldItems![0])!.Name;
        var newName = (e.NewItems?[0] as MDNSServiceTypeProfileInfo)?.Name;

        if (oldName == newName)
            return;

        var serviceType = NamedReferenceInput.ReplaceName(ServiceType, oldName, newName);

        ServiceType = string.IsNullOrWhiteSpace(serviceType)
            ? GlobalStaticConfiguration.MDNSDiscovery_ServiceType
            : serviceType;
    }

    /// <summary>
    ///     Filters the results with the current <see cref="Search" /> right away (e.g. Enter in the search box).
    /// </summary>
    private void ApplySearch()
    {
        // Live filtering only while searching - without a search every service is shown anyway, but it would still
        // listen to the filtered properties of every row (see the constructor)
        var liveShaping = (ICollectionViewLiveShaping)ResultsView;
        var isSearching = !string.IsNullOrEmpty(Search);

        if (liveShaping.IsLiveFiltering != isSearching)
            liveShaping.IsLiveFiltering = isSearching;

        ResultsView.Refresh();
        RecordsView.Refresh();
    }

    /// <summary>
    ///     Merges the latest snapshot of the browser into the rows (UI thread, flush timer and end of the browse).
    /// </summary>
    private void FlushSnapshot()
    {
        SecondsElapsed = _browseStopwatch.Elapsed.TotalSeconds;

        var snapshot = Interlocked.Exchange(ref _pendingSnapshot, null);

        if (snapshot == null)
            return;

        Merge(Results, _serviceRows, snapshot.Services, x => x.FullName, (row, value) => row.UpdateFrom(value));
        Merge(Records, _recordRows, snapshot.Records, x => x.Id, (row, value) => row.UpdateFrom(value));
    }

    /// <summary>
    ///     Merges a snapshot into the rows: existing rows are updated (selection and expanded details are kept), rows
    ///     that are no longer in the snapshot are removed and new ones added - one by one, or with one reset if there
    ///     are many changes (see <see cref="MaxRowChangesOneByOne" />).
    /// </summary>
    private static void Merge<T>(ObservableRangeCollection<T> rows, Dictionary<string, T> index,
        IReadOnlyList<T> values, Func<T, string> getKey, Action<T, T> update)
    {
        var keys = values.Select(getKey).ToHashSet(index.Comparer);
        var removed = index.Where(x => !keys.Contains(x.Key)).ToArray();
        var added = new List<T>();

        foreach (var value in values)
        {
            if (index.TryGetValue(getKey(value), out var row))
                update(row, value);
            else if (index.TryAdd(getKey(value), value))
                added.Add(value);
        }

        foreach (var row in removed)
            index.Remove(row.Key);

        if (removed.Length == 0 && added.Count == 0)
            return;

        if ((long)(removed.Length + added.Count) * (rows.Count + added.Count) > MaxRowChangesOneByOne)
        {
            var removedRows = removed.Select(x => x.Value).ToHashSet();

            rows.ReplaceAll(rows.Where(x => !removedRows.Contains(x)).Concat(added));

            return;
        }

        foreach (var row in removed)
            rows.Remove(row.Value);

        foreach (var row in added)
            rows.Add(row);
    }

    #endregion
}
