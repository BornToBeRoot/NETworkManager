using LiveChartsCore;
using LiveChartsCore.Drawing;
using LiveChartsCore.Kernel;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using log4net;
using MahApps.Metro.Controls;
using NETworkManager.Appearance;
using NETworkManager.Charts;
using NETworkManager.Controls;
using NETworkManager.Converters;
using NETworkManager.Dialogs;
using NETworkManager.Localization;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Export;
using NETworkManager.Models.Network;
using NETworkManager.Notifications;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;
using SkiaSharp;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using Windows.Devices.WiFi;
using Windows.Foundation.Metadata;
using Windows.Security.Credentials;
using Windows.System;

namespace NETworkManager.ViewModels;

public class WiFiViewModel : ViewModelBase
{
    #region Variables
    private static readonly ILog Log = LogManager.GetLogger(typeof(WiFiViewModel));

    private readonly bool _isLoading;

    /// <summary>
    ///     The access to the WiFi adapter is being checked again (see <see cref="CheckAccessAsync" />).
    /// </summary>
    private bool _isCheckingAccess;
    /// <summary>
    /// Refreshes the view automatically (see <see cref="AutoRefreshEnabled"/>).
    /// </summary>
    private readonly AutoRefreshTimer _autoRefreshTimer;
    private readonly DispatcherTimer _hideConnectionStatusMessageTimer = new();

    public bool SdkContractAvailable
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

    public bool WiFiAdapterAccessEnabled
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

    public bool IsAdaptersLoading
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanChangeAdapter));
        }
    }

    public List<WiFiAdapterInfo> Adapters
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

    public WiFiAdapterInfo SelectedAdapter
    {
        get;
        set
        {
            if (value == field)
                return;

            if (value != null)
            {
                if (!_isLoading)
                    SettingsManager.Current.WiFi_InterfaceId = value.NetworkInterfaceInfo.Id;

                // The same adapter after the adapters were reloaded: refresh in the background (the networks stay
                // visible), another adapter: show the loading indicator instead of the networks of the previous one.
                // Compared with the adapter of the shown networks, not the previous selection: replacing the adapters
                // clears the selection of the combo box (null) before the reloaded adapter is selected.
                var isSameAdapter = value.NetworkInterfaceInfo.Id == _previousScanAdapterId;

                _ = ScanAsync(value, isSameAdapter);
            }

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Gets whether another adapter can be selected: not while the adapters are reloaded (the reloaded adapter is
    ///     selected afterwards), the networks are scanned (the result of the previous adapter could arrive after the one
    ///     of the new adapter) or a connection is made.
    /// </summary>
    public bool CanChangeAdapter => !IsAdaptersLoading && !IsNetworksLoading && !IsBackgroundSearchRunning &&
                                    !IsConnecting;

    public bool IsNetworksLoading
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanChangeAdapter));
        }
    }

    /// <summary>
    /// Gets the time of the last scan of the networks, null before the first one (shown in the header).
    /// </summary>
    public DateTime? LastRefreshTime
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
    /// Gets the auto refresh, for the countdown in the header (see <see cref="AutoRefreshTimer.RemainingTime"/>).
    /// </summary>
    public AutoRefreshTimer AutoRefreshTimer => _autoRefreshTimer;

    public bool AutoRefreshEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.WiFi_AutoRefreshEnabled = value;

            field = value;

            _autoRefreshTimer.IsEnabled = value;

            OnPropertyChanged();
        }
    }

    public ICollectionView AutoRefreshTimes { get; }

    public AutoRefreshTimeInfo SelectedAutoRefreshTime
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.WiFi_AutoRefreshTime = value;

            field = value;

            // Not in the list (e.g. a removed interval of an old settings file): the previous interval is kept
            if (value != null)
                _autoRefreshTimer.Interval = AutoRefreshTime.CalculateTimeSpan(value);

            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Delays filtering while the user is typing (see <see cref="Search"/>), so a large list is not filtered on
    /// every key press.
    /// </summary>
    private readonly SearchDelay _searchDelay;

    public string Search
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;

            // Filter after a short delay while typing (see _searchDelay)
            _searchDelay.Restart();

            OnPropertyChanged();
        }
    }

    public bool Show2Dot4GHzNetworks
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.WiFi_Show2dot4GHzNetworks = value;

            field = value;

            NetworksView.Refresh();

            OnPropertyChanged();
        }
    }

    public bool Show5GHzNetworks
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.WiFi_Show5GHzNetworks = value;

            field = value;

            NetworksView.Refresh();

            OnPropertyChanged();
        }
    }

    public bool Show6GHzNetworks
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.WiFi_Show6GHzNetworks = value;

            field = value;

            NetworksView.Refresh();

            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Networks of the last successful scan and the id of its adapter: the next scan of the same adapter is compared
    ///     with it (see <see cref="CompareWithPreviousScan" />). Only in memory.
    /// </summary>
    private IReadOnlyList<WiFiNetworkInfo> _previousScan;

    private string _previousScanAdapterId;

    /// <summary>
    ///     Gets whether the shown networks are compared with a previous scan (shows the column and the counters).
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
    ///     Gets the number of networks that are visible now and were not in the previous scan.
    /// </summary>
    public int NetworksNew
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
    ///     Gets the number of networks that were visible in the previous scan and are not now.
    /// </summary>
    public int NetworksGone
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
    ///     Gets the number of networks whose channel, channel width or security changed since the previous scan.
    /// </summary>
    public int NetworksChanged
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

    public ObservableRangeCollection<WiFiNetworkInfo> Networks
    {
        get;
        init
        {
            if (value != null && value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = new();

    public ICollectionView NetworksView { get; }

    public WiFiNetworkInfo SelectedNetwork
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

    public IList SelectedNetworks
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

    // 6 GHz spans a very wide range (channels 1-233). It is split into a lower (1-125) and an upper
    // (129-233) chart for readability, similar to the UniFi channel view.
    public WiFiChannelChart Chart2Dot4GHz { get; private set; }
    public WiFiChannelChart Chart5GHz { get; private set; }
    public WiFiChannelChart Chart6GHzLower { get; private set; }
    public WiFiChannelChart Chart6GHzUpper { get; private set; }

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

    public bool IsBackgroundSearchRunning
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanChangeAdapter));
        }
    }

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

    public bool IsConnecting
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanChangeAdapter));
        }
    }

    public bool IsConnectionStatusMessageDisplayed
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

    public string ConnectionStatusMessage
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
    /// Level (icon and color) of the <see cref="ConnectionStatusMessage"/>, e.g. success after connecting.
    /// </summary>
    public StatusLevel ConnectionStatusMessageLevel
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

    public WiFiViewModel()
    {
        _searchDelay = new SearchDelay(GlobalStaticConfiguration.SearchDispatcherTimerTimeSpan, ApplySearch);

        _isLoading = true;

        // Set up the channel charts (axes, sections, paints), the list and the timers unconditionally, so the
        // bindings are never null - also if the WiFi API is not available or the access is denied (yet)
        InitializeCharts();

        // Colors of the charts for the new theme (the paints don't follow the theme)
        AppearanceManager.ThemeResourcesChanged += (_, _) => ApplyChartColors();

        // Result view + search
        NetworksView = CollectionViewSource.GetDefaultView(Networks);
        NetworksView.SortDescriptions.Add(new SortDescription(
            $"{nameof(WiFiNetworkInfo.AvailableNetwork)}.{nameof(WiFiNetworkInfo.AvailableNetwork.Ssid)}",
            ListSortDirection.Ascending));
        NetworksView.Filter = o =>
        {
            if (o is not WiFiNetworkInfo info)
                return false;

            // Filter by frequency
            if ((info.Radio == WiFiRadio.GHz2dot4 && !Show2Dot4GHzNetworks) ||
                (info.Radio == WiFiRadio.GHz5 && !Show5GHzNetworks) ||
                (info.Radio == WiFiRadio.GHz6 && !Show6GHzNetworks))
            {
                return false;
            }

            // Return true if no search term is set
            if (string.IsNullOrEmpty(Search))
                return true;

            // Search by SSID ("Hidden Network" as shown), authentication type, channel frequency, channel, BSSID,
            // vendor and PHY kind
            return WiFiNetworkToSsidStringConverter.GetSsid(info).IndexOf(Search, StringComparison.OrdinalIgnoreCase) > -1 ||
                   info.NetworkAuthenticationType.IndexOf(Search, StringComparison.OrdinalIgnoreCase) > -1 ||
                   $"{info.ChannelCenterFrequencyInGigahertz}".IndexOf(Search, StringComparison.OrdinalIgnoreCase) > -1 ||
                   $"{info.Channel}".IndexOf(Search, StringComparison.OrdinalIgnoreCase) > -1 ||
                   info.Bssid.IndexOf(Search, StringComparison.OrdinalIgnoreCase) > -1 ||
                   info.Vendor.IndexOf(Search, StringComparison.OrdinalIgnoreCase) > -1 ||
                   info.PhyKind.IndexOf(Search, StringComparison.OrdinalIgnoreCase) > -1 ||
                   (HasComparison && WiFiNetworkChangeToStringConverter.ToLocalizedString(info.Change)
                       .IndexOf(Search, StringComparison.OrdinalIgnoreCase) > -1);
        };

        // Auto refresh (enabled when the access is allowed, see Start)
        // Not without an adapter, while a dialog is open (e.g. connect), or while the adapters are reloaded (they select
        // the adapter again, which scans it), networks are loading or a connection is made (tried again after the
        // interval)
        _autoRefreshTimer = new AutoRefreshTimer(() => ScanAsync(SelectedAdapter, true, isAutoRefresh: true),
            () => SelectedAdapter != null && !DialogHelper.IsAnyDialogOpen() && !IsAdaptersLoading && !IsNetworksLoading &&
                  !IsBackgroundSearchRunning && !IsConnecting);

        AutoRefreshTimes = CollectionViewSource.GetDefaultView(AutoRefreshTime.GetDefaults);
        SelectedAutoRefreshTime = AutoRefreshTimes.Cast<AutoRefreshTimeInfo>().FirstOrDefault(x =>
            x.Value == SettingsManager.Current.WiFi_AutoRefreshTime.Value &&
            x.TimeUnit == SettingsManager.Current.WiFi_AutoRefreshTime.TimeUnit);

        // Hide ConnectionStatusMessage automatically
        _hideConnectionStatusMessageTimer.Interval = new TimeSpan(0, 0, 15);
        _hideConnectionStatusMessageTimer.Tick += HideConnectionStatusMessageTimer_Tick;

        // Load settings
        LoadSettings();

        // Check if Microsoft.Windows.SDK.Contracts is available
        SdkContractAvailable = ApiInformation.IsTypePresent("Windows.Devices.WiFi.WiFiAdapter");

        if (SdkContractAvailable)
        {
            // Check if the access is denied and show a message (checked again, see CheckAccessAsync)
            WiFiAdapterAccessEnabled = RequestAccess();

            if (WiFiAdapterAccessEnabled)
                Start();
        }

        _isLoading = false;
    }

    /// <summary>
    ///     Loads the adapters (scans the networks of the selected one) and enables the auto refresh. Called once the
    ///     access to the WiFi adapter is allowed.
    /// </summary>
    private void Start()
    {
        _ = LoadAdaptersAsync(SettingsManager.Current.WiFi_InterfaceId);

        AutoRefreshEnabled = SettingsManager.Current.WiFi_AutoRefreshEnabled;
    }

    /// <summary>
    ///     Checks the access to the WiFi adapter again while it is denied (e.g. it was allowed in the Windows settings
    ///     after the message was shown), and starts if it is allowed now - without a restart of the application.
    /// </summary>
    private async Task CheckAccessAsync()
    {
        if (!SdkContractAvailable || WiFiAdapterAccessEnabled || _isCheckingAccess)
            return;

        _isCheckingAccess = true;

        try
        {
            // Not on the UI thread (called on every switch to WiFi while the access is denied)
            WiFiAdapterAccessEnabled = await RequestAccessAsync();
        }
        finally
        {
            _isCheckingAccess = false;
        }

        if (WiFiAdapterAccessEnabled)
            Start();
    }

    private void LoadSettings()
    {
        Show2Dot4GHzNetworks = SettingsManager.Current.WiFi_Show2dot4GHzNetworks;
        Show5GHzNetworks = SettingsManager.Current.WiFi_Show5GHzNetworks;
        Show6GHzNetworks = SettingsManager.Current.WiFi_Show6GHzNetworks;
    }

    #endregion

    #region ICommands & Actions

    public ICommand ReloadAdaptersCommand => new RelayCommand(_ => ReloadAdapterAction(), ReloadAdapter_CanExecute);

    private bool ReloadAdapter_CanExecute(object obj)
    {
        // Not blocked by the auto refresh (it only scans the networks): without an adapter its toggle is hidden
        return !DialogHelper.IsAnyDialogOpen() && !IsAdaptersLoading && !IsNetworksLoading && !IsBackgroundSearchRunning &&
               !IsConnecting;
    }

    private void ReloadAdapterAction()
    {
        _ = LoadAdaptersAsync(SelectedAdapter?.NetworkInterfaceInfo.Id);
    }

    /// <summary>
    ///     Gets the command to open the network connections of Windows (e.g. to enable a disabled WiFi adapter), like
    ///     Network Interface.
    /// </summary>
    public ICommand OpenNetworkConnectionsCommand =>
        new RelayCommand(_ => OpenNetworkConnectionsAction(), _ => !DialogHelper.IsAnyDialogOpen());

    private void OpenNetworkConnectionsAction()
    {
        _ = OpenNetworkConnectionsAsync();
    }

    private static async Task OpenNetworkConnectionsAsync()
    {
        try
        {
            ExternalProcessStarter.RunProcess("NCPA.cpl");
        }
        catch (Exception ex)
        {
            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, ex.Message,
                ChildWindowIcon.Error);
        }
    }

    public ICommand ScanNetworksCommand =>
        new RelayCommand(parameter => { _ = ScanNetworksAction(); }, ScanNetworks_CanExecute);

    private bool ScanNetworks_CanExecute(object obj)
    {
        return SelectedAdapter != null && !DialogHelper.IsAnyDialogOpen() && !IsAdaptersLoading && !IsNetworksLoading &&
               !IsBackgroundSearchRunning && !AutoRefreshEnabled && !IsConnecting;
    }

    private async Task ScanNetworksAction()
    {
        await ScanAsync(SelectedAdapter, true);
    }

    public ICommand ConnectCommand => new RelayCommand(_ => ConnectAction(), ConnectDisconnect_CanExecute);

    /// <summary>
    ///     A network is selected that is still visible (not gone since the last scan), no connection is made, no scan is
    ///     running and the adapters are not reloaded at the moment (connecting and disconnecting scan the networks again
    ///     afterwards, the reload scans the reloaded adapter).
    /// </summary>
    private bool ConnectDisconnect_CanExecute(object obj)
    {
        return !DialogHelper.IsAnyDialogOpen() &&
               SelectedNetwork is { Change: not WiFiNetworkChange.Gone } && !IsConnecting && !IsAdaptersLoading &&
               !IsNetworksLoading && !IsBackgroundSearchRunning;
    }

    private void ConnectAction()
    {
        Connect();
    }

    public ICommand DisconnectCommand => new RelayCommand(_ => DisconnectAction(), ConnectDisconnect_CanExecute);

    private void DisconnectAction()
    {
        _ = DisconnectAsync();
    }

    /// <summary>
    ///     Gets the command to copy a value of all selected networks (one per line, in the order shown in the grid,
    ///     without duplicates). Parameter: <c>SSID</c> or <c>BSSID</c>.
    /// </summary>
    public ICommand CopySelectedNetworksCommand => new RelayCommand(CopySelectedNetworksAction);

    private void CopySelectedNetworksAction(object parameter)
    {
        Func<WiFiNetworkInfo, string> selector = parameter switch
        {
            // Hidden networks have no SSID
            "SSID" => x => x.AvailableNetwork.Ssid,
            "BSSID" => x => x.Bssid,
            _ => null
        };

        if (selector == null)
            return;

        ClipboardHelper.SetClipboard(string.Join(Environment.NewLine,
            NetworksView.GetSelectedItemsInViewOrder<WiFiNetworkInfo>(SelectedNetworks).Select(selector).Where(x => !string.IsNullOrEmpty(x)).Distinct()));
    }

    public ICommand ExportCommand => new RelayCommand(_ => ExportAction(), Export_CanExecute);

    /// <summary>
    /// Export only if there is something to export (the shown items: search and filters applied), also from the
    /// actions menu of the header, which is always visible.
    /// </summary>
    private bool Export_CanExecute(object parameter) => !DialogHelper.IsAnyDialogOpen() && !NetworksView.IsEmpty;

    private void ExportAction()
    {
        _ = Export();
    }

    public ICommand CheckAccessCommand => new RelayCommand(_ => { _ = CheckAccessAsync(); });

    public ICommand OpenSettingsCommand => new RelayCommand(_ => OpenSettingsAction());

    private static void OpenSettingsAction()
    {
        Launcher.LaunchUriAsync(new Uri("ms-settings:privacy-location"));
    }

    #endregion

    #region Methods

    /// <summary>
    ///     Request access to the Wi-Fi adapter.
    /// </summary>
    /// <returns>Fails if the access is denied.</returns>
    private static bool RequestAccess()
    {
        // Safe to block: the continuation of RequestAccessAsync doesn't need the UI thread (ConfigureAwait(false))
        return RequestAccessAsync().GetAwaiter().GetResult();
    }

    /// <summary>
    ///     Request access to the Wi-Fi adapter without blocking the calling thread.
    /// </summary>
    /// <returns>Fails if the access is denied.</returns>
    private static async Task<bool> RequestAccessAsync()
    {
        try
        {
            var accessStatus = await WiFiAdapter.RequestAccessAsync().AsTask().ConfigureAwait(false);

            return accessStatus == WiFiAccessStatus.Allowed;
        }
        catch (Exception ex)
        {
            // RequestAccessAsync() can throw instead of returning a status (e.g. on Windows ARM64
            // running the emulated x64 build, see GitHub issue #3110). Log it and treat it as denied
            // so the view shows the "access not available" message with the settings button instead
            // of silently failing (the exception would otherwise be swallowed by the WPF binding that
            // constructs this view model).
            Log.Error("Error while requesting access to the WiFi adapter.", ex);

            return false;
        }
    }

    private async Task LoadAdaptersAsync(string adapterId = null)
    {
        Log.Debug("LoadAdaptersAsync - Trying to get WiFi adapters...");

        IsAdaptersLoading = true;

        try
        {
            // Takes at least the refresh interval, so the reload animation is visible and the reload can't be spammed -
            // loading runs at the same time
            Adapters = await TaskHelper.WithMinimumDurationAsync(() => WiFi.GetAdapterAsync(),
                GlobalStaticConfiguration.ApplicationUIRefreshInterval);
        }
        catch (Exception ex)
        {
            Log.Error("Error trying to get WiFi adapters.", ex);

            // A new list (Clear() on the list doesn't update the view, it would keep showing the previous adapters)
            Adapters = [];
        }

        // Check if we found any adapters
        if (Adapters.Count > 0)
        {
            Log.Debug("LoadAdaptersAsync - Found " + Adapters.Count + " WiFi adapters.");

            // Check for previous selected adapter
            if (string.IsNullOrEmpty(adapterId))
            {
                Log.Debug("LoadAdaptersAsync - No previous adapter ID found. Selecting the first adapter.");

                SelectedAdapter = Adapters.FirstOrDefault();
            }
            else
            {
                Log.Debug("LoadAdaptersAsync - Previous adapter ID found. Trying to select the adapter with the ID: " + adapterId);

                SelectedAdapter = Adapters.FirstOrDefault(s => s.NetworkInterfaceInfo.Id.ToString() == adapterId) ??
                                  Adapters.FirstOrDefault();
            }

            Log.Debug("LoadAdaptersAsync - Selected adapter: " + SelectedAdapter?.NetworkInterfaceInfo.Name + " (" +
                      SelectedAdapter?.NetworkInterfaceInfo.Id + ")");
        }
        else
        {
            Log.Debug("LoadAdaptersAsync - No WiFi adapters found.");

            // E.g. the USB adapter was unplugged: no auto refresh of the removed adapter (its toggle is hidden now)
            SelectedAdapter = null;
        }

        IsAdaptersLoading = false;

        Log.Debug("LoadAdaptersAsync - Done.");
    }

    /// <summary>
    ///     Scans the networks of an adapter and shows them (with the changes since the previous scan).
    /// </summary>
    /// <param name="adapterInfo">Adapter to scan.</param>
    /// <param name="refreshing">
    ///     A refresh of the shown networks (in the background, they stay visible), not the first scan of the adapter.
    /// </param>
    /// <param name="delayInMs">Delay before the scan (e.g. after connecting).</param>
    /// <param name="isAutoRefresh">The scan is an automatic refresh: changes are notified (see settings).</param>
    private async Task ScanAsync(WiFiAdapterInfo adapterInfo, bool refreshing = false, int delayInMs = 0,
        bool isAutoRefresh = false)
    {
        Log.Debug($"ScanAsync - Scanning WiFi adapter \"{adapterInfo.NetworkInterfaceInfo.Name}\" with delay of {delayInMs} ms...");

        // An error of the last scan is hidden (the search icon spins while searching)
        IsStatusMessageDisplayed = false;

        if (refreshing)
            IsBackgroundSearchRunning = true;
        else
            IsNetworksLoading = true;

        if (delayInMs != 0)
            await Task.Delay(delayInMs);

        var statusMessage = string.Empty;

        try
        {
            var wiFiNetworkScanInfo = await WiFi.GetNetworksAsync(adapterInfo.WiFiAdapter);

            Log.Debug("ScanAsync - Scan completed. Found " + wiFiNetworkScanInfo.WiFiNetworkInfos.Count + " networks.");

            // Remember the selected network, because replacing the networks clears the selection
            var selectedBssid = SelectedNetwork?.Bssid;

            // Replace all networks with a single notification, so the view is filtered / sorted only once. With the
            // networks that are gone since the previous scan of this adapter.
            Networks.ReplaceAll(CompareWithPreviousScan(adapterInfo, wiFiNetworkScanInfo.WiFiNetworkInfos));

            if (isAutoRefresh && HasComparison)
                NotifyChanges(adapterInfo);

            // Select the network again (e.g. after an auto refresh), so the selection and the scroll position are kept.
            // If several networks were selected, only this one is selected again. Not if it is hidden by the filter.
            if (selectedBssid != null)
            {
                var network = Networks.FirstOrDefault(x => x.Bssid == selectedBssid);

                if (network != null && NetworksView.Contains(network))
                    SelectedNetwork = network;
            }

            // Series and legend of each chart. The color of a network depends on its position in its chart; the two 6 GHz
            // charts count together, so a network that is drawn in both has the same color in both.
            var charts = new Dictionary<WiFiChannelChart, (List<ISeries> Series, List<WiFiChannelLegendEntry> Legend)>
            {
                [Chart2Dot4GHz] = ([], []),
                [Chart5GHz] = ([], []),
                [Chart6GHzLower] = ([], []),
                [Chart6GHzUpper] = ([], [])
            };

            var sixGHzColorIndex = 0;

            void AddToChart(WiFiChannelChart chart, WiFiNetworkInfo network, int? colorIndex = null)
            {
                var (series, legend) = charts[chart];
                var (networkSeries, networkLegend) = BuildNetworkSeries(network, colorIndex ?? series.Count);

                series.Add(networkSeries);
                legend.Add(networkLegend);
            }

            foreach (var network in wiFiNetworkScanInfo.WiFiNetworkInfos)
            {
                switch (network.Radio)
                {
                    case WiFiRadio.GHz2dot4:
                        AddToChart(Chart2Dot4GHz, network);
                        break;

                    case WiFiRadio.GHz5:
                        AddToChart(Chart5GHz, network);
                        break;

                    case WiFiRadio.GHz6:
                        // Split into the lower (1-125) and upper (129-233) chart by the channels the network covers
                        // (channel-number space, 5 MHz per unit). A network that crosses the split (e.g. 320 MHz
                        // around channel 127 covers 95 - 159) is drawn in both charts.
                        var (lower, upper) = WiFiChannelAxis.GetSixGHzCharts(
                            network.ChannelBandwidthCenterFrequencyInGigahertz * 1000, network.ChannelBandwidth);

                        if (lower)
                            AddToChart(Chart6GHzLower, network, sixGHzColorIndex);

                        if (upper)
                            AddToChart(Chart6GHzUpper, network, sixGHzColorIndex);

                        sixGHzColorIndex++;

                        break;
                }
            }

            foreach (var (chart, (series, legend)) in charts)
                chart.Update(series, legend);

            LastRefreshTime = wiFiNetworkScanInfo.Timestamp;

            // Connected / disconnected (also outside of NETworkManager) - the icon of the adapter selection
            WiFi.UpdateAdapterStates(Adapters);
        }
        catch (Exception ex)
        {
            Log.Error($"Error while scanning WiFi adapter \"{adapterInfo.NetworkInterfaceInfo.Name}\".", ex);

            statusMessage = string.Format(Strings.ErrorWhileScanningWiFiAdapterXXXWithErrorXXX,
                adapterInfo.NetworkInterfaceInfo.Name, ex.Message);

            // A refresh (manual, automatic, after connecting) keeps the networks of the last scan (e.g. the adapter is
            // busy shortly after connecting); the header still shows the time of the last scan. The networks of
            // another adapter (first scan) are cleared.
            if (!refreshing)
            {
                // No time of the last scan and no changes of the previous adapter in the header, nothing to compare
                // the next scan with (the networks are cleared)
                LastRefreshTime = null;
                _previousScan = null;
                _previousScanAdapterId = null;
                HasComparison = false;
                NetworksNew = 0;
                NetworksGone = 0;
                NetworksChanged = 0;

                Networks.Clear();
                Chart2Dot4GHz.Clear();
                Chart5GHz.Clear();
                Chart6GHzLower.Clear();
                Chart6GHzUpper.Clear();
            }
        }
        finally
        {
            // Only an error, the time of the scan is shown in the header
            StatusMessage = statusMessage;
            IsStatusMessageDisplayed = !string.IsNullOrEmpty(statusMessage);

            IsBackgroundSearchRunning = false;
            IsNetworksLoading = false;

            Log.Debug("ScanAsync - Done.");
        }
    }

    // The Y axis is plotted in 0..100 space (signal strength + 100) so the area fill drops to the
    // bottom baseline; the axis labeler converts back to real dBm for display.
    private const double SignalOffset = 100;

    // 2.4 GHz operating channels are 1, 2, 3, ... 14 (every channel number), labeled with the channel
    private static readonly HashSet<int> ValidChannels2Dot4GHz = BuildChannelSet(1, 14, 1);

    // 5 GHz operating channels are 36 - 64 and 100 - 144 (every 4 in channel-number space) and 149 - 177 (UNII-3 / -4,
    // odd channel numbers), labeled with the channel
    private static readonly HashSet<int> ValidChannels5GHz =
    [
        .. BuildChannelSet(36, 64, 4),
        .. BuildChannelSet(100, 144, 4),
        .. BuildChannelSet(149, 177, 4)
    ];

    // 6 GHz operating channels are 1, 5, 9, ... 233 (every 4 in channel-number space), labeled with the channel.
    // Channel 2 (5935 MHz) is below channel 1, at -3 on the axis - not labeled (the tooltip shows it).
    private static readonly HashSet<int> ValidChannels6GHz = BuildChannelSet(1, 233, 4);

    private static HashSet<int> BuildChannelSet(int first, int last, int step)
    {
        var set = new HashSet<int>();

        for (var channel = first; channel <= last; channel += step)
            set.Add(channel);

        return set;
    }

    /// <summary>
    ///     Builds axes, signal-quality sections and paints for all channel charts. Called once from
    ///     the constructor; the per-network series are (re)built on each scan.
    /// </summary>
    private void InitializeCharts()
    {
        // (min, max) in display space. The lower bound is extended below the first channel so the
        // left flank of its trapezoid reaches the baseline instead of being clipped. The 5 GHz
        // upper bound is reduced because the 64..100 dead zone is compressed.
        Chart2Dot4GHz = new WiFiChannelChart(BuildXAxes(-2, 16, ValidChannels2Dot4GHz, WiFiRadio.GHz2dot4),
            BuildYAxes(), BuildSections());
        Chart5GHz = new WiFiChannelChart(BuildXAxes(30, 160, ValidChannels5GHz, WiFiRadio.GHz5),
            BuildYAxes(), BuildSections());
        Chart6GHzLower = new WiFiChannelChart(BuildXAxes(-6, 128, ValidChannels6GHz, WiFiRadio.GHz6),
            BuildYAxes(), BuildSections());
        Chart6GHzUpper = new WiFiChannelChart(BuildXAxes(126, 236, ValidChannels6GHz, WiFiRadio.GHz6),
            BuildYAxes(), BuildSections());
    }

    /// <summary>
    ///     Builds an X-axis in channel-number space (which is linear with the channel frequency).
    ///     Only channels contained in <paramref name="validChannels" /> are labeled; all other tick
    ///     positions stay blank (see <see cref="WiFiChannelAxis" />).
    /// </summary>
    private static Axis[] BuildXAxes(double min, double max, HashSet<int> validChannels, WiFiRadio radio)
    {
        return
        [
            new Axis
            {
                Name = Strings.Channel,
                NamePaint = ChartColors.LabelPaint(),
                NameTextSize = 11,
                MinLimit = min,
                MaxLimit = max,
                MinStep = 1,
                ForceStepToMin = true,
                Labeler = value =>
                {
                    var channel = WiFiChannelAxis.PositionToChannel((int)Math.Round(value), radio);

                    return validChannels.Contains(channel) ? channel.ToString() : string.Empty;
                },
                TextSize = 10,
                Padding = new Padding(0, 4, 0, 0),
                LabelsPaint = ChartColors.LabelPaint(),
                // No vertical grid lines (matches the legacy chart).
                SeparatorsPaint = null
            }
        ];
    }

    /// <summary>
    ///     Builds the Y-axis (signal strength in dBm, -100..0) shared by all three channel charts.
    /// </summary>
    private static Axis[] BuildYAxes()
    {
        return
        [
            new Axis
            {
                Name = Strings.SignalStrength,
                NamePaint = ChartColors.LabelPaint(),
                NameTextSize = 11,
                MinLimit = 0,
                MaxLimit = 100,
                MinStep = 10,
                ForceStepToMin = true,
                // Plotted in 0..100 space; convert back to real dBm for the label.
                Labeler = value => $"{(int)Math.Round(value) - (int)SignalOffset} dBm",
                TextSize = 11,
                Padding = new Padding(4, 0),
                LabelsPaint = ChartColors.LabelPaint(),
                SeparatorsPaint = ChartColors.SeparatorPaint()
            }
        ];
    }

    /// <summary>
    ///     Builds the colored signal-quality bands, identical for all bands: good, fair and weak with the thresholds of
    ///     <see cref="WiFi.GetSignalStrength" /> (like the status dot in the list and the WiFi widget of the dashboard)
    ///     in the status colors of the theme. Returns fresh instances so they are not shared between charts.
    /// </summary>
    private static RectangularSection[] BuildSections()
    {
        // Thresholds in 0..100 space (dBm + 100): -67 -> 33, -75 -> 25.
        RectangularSection[] sections =
        [
            new() { Yi = WiFi.SignalStrengthGoodThreshold + SignalOffset, Yj = 100 }, // Good (>= -67 dBm)
            new()
            {
                Yi = WiFi.SignalStrengthFairThreshold + SignalOffset, Yj = WiFi.SignalStrengthGoodThreshold + SignalOffset
            }, // Fair (-75…-67 dBm)
            new() { Yi = 0, Yj = WiFi.SignalStrengthFairThreshold + SignalOffset } // Weak (< -75 dBm)
        ];

        ApplySectionColors(sections);

        return sections;
    }

    /// <summary>
    ///     Sets the fill of the signal-quality bands (see <see cref="BuildSections" />) for the current theme: the status
    ///     colors success / warning / error, transparent.
    /// </summary>
    /// <param name="sections">Bands good, fair and weak.</param>
    private static void ApplySectionColors(RectangularSection[] sections)
    {
        sections[0].Fill = SectionFill(AppearanceManager.StatusSuccessBrushKey, SKColor.Parse("#badc58"));
        sections[1].Fill = SectionFill(AppearanceManager.StatusWarningBrushKey, SKColor.Parse("#f1b856"));
        sections[2].Fill = SectionFill(AppearanceManager.StatusErrorBrushKey, SKColor.Parse("#e5605a"));
    }

    private static SolidColorPaint SectionFill(string resourceKey, SKColor fallback) =>
        new(ChartColors.FromResource(resourceKey, fallback).WithAlpha(0x40));

    /// <summary>
    ///     Builds a line series and a matching legend entry for a single network, rendered as a
    ///     trapezoid centered on the center frequency of the whole channel (not of the primary channel).
    /// </summary>
    private static (LineSeries<WiFiChannelPoint> Series, WiFiChannelLegendEntry Legend) BuildNetworkSeries(WiFiNetworkInfo network, int colorIndex)
    {
        // Distinct, deterministic color per network (theme-aware, see ChartColors); assigned explicitly instead of the
        // LiveCharts2 theme so the legend, the chart and the tooltip are in sync
        var color = ChartColors.GetPaletteColor(colorIndex);

        double dbm = network.AvailableNetwork.NetworkRssiInDecibelMilliwatts;
        var center = WiFiChannelAxis.ChannelToPosition(
            WiFiChannelAxis.FrequencyToChannel(network.ChannelBandwidthCenterFrequencyInGigahertz * 1000,
                network.Radio), network.Radio);

        // Channel-number space uses 5 MHz per unit, so a bandwidth in MHz spans bandwidth/5 units.
        var bandwidth = network.ChannelBandwidth;
        var half = bandwidth / 10.0;
        var inner = half * 0.7;
        const double floor = -100; // baseline in real dBm; mapped to 0 in the chart's 0..100 space

        // Dense points at 0.5-channel steps so that CompareOnlyX always finds this series when the
        // mouse is anywhere inside the trapezoid, even when a narrower network shares the same area.
        // With only 5 corner points the nearest point of a wide network can be far from the mouse
        // while a narrower network's corner is closer, causing the wide network to be omitted from
        // the tooltip despite the mouse being visually inside it.
        const double step = 0.5;
        var rampWidth = half - inner; // > 0 always (inner = half * 0.7)
        var pointList = new List<WiFiChannelPoint>();

        for (var x = center - half; x <= center + half + step * 0.01; x += step)
        {
            double y;

            if (x <= center - inner)
                y = floor + (dbm - floor) * (x - (center - half)) / rampWidth;
            else if (x >= center + inner)
                y = dbm - (dbm - floor) * (x - (center + inner)) / rampWidth;
            else
                y = dbm;

            pointList.Add(new WiFiChannelPoint(x, y, network));
        }

        var points = pointList.ToArray();

        var ssid = WiFiNetworkToSsidStringConverter.GetSsid(network);

        var series = new LineSeries<WiFiChannelPoint>
        {
            Name = $"{ssid} ({network.Bssid})",
            Values = points,
            // Plot in 0..100 space (dBm + 100) so the area fill drops to the bottom baseline.
            Mapping = (point, _) => new Coordinate(point.ChannelAxis, point.Dbm + SignalOffset),
            GeometrySize = 0,
            LineSmoothness = 0,
            Stroke = ChartColors.LineStroke(color),
            Fill = NetworkFill(color)
        };

        var legend = new WiFiChannelLegendEntry(ToBrush(color), ssid, network.Bssid, colorIndex);

        return (series, legend);
    }

    /// <summary>
    ///     Area of a network (trapezoid).
    /// </summary>
    private static SolidColorPaint NetworkFill(SKColor color) => new(color.WithAlpha(0x33));

    /// <summary>
    ///     Color of a network in the legend.
    /// </summary>
    private static SolidColorBrush ToBrush(SKColor color) =>
        new(Color.FromArgb(color.Alpha, color.Red, color.Green, color.Blue));

    /// <summary>
    ///     Sets the colors of the channel charts (axes, signal-quality bands, networks, legend) for the current theme.
    /// </summary>
    private void ApplyChartColors()
    {
        foreach (var chart in new[] { Chart2Dot4GHz, Chart5GHz, Chart6GHzLower, Chart6GHzUpper })
        {
            foreach (var axis in chart.XAxes.Concat(chart.YAxes))
                ChartColors.ApplyAxisColors(axis);

            ApplySectionColors(chart.Sections);

            var legend = new List<WiFiChannelLegendEntry>();

            for (var i = 0; i < chart.Legend.Length; i++)
            {
                var entry = chart.Legend[i];
                var color = ChartColors.GetPaletteColor(entry.ColorIndex);

                if (i < chart.Series.Length && chart.Series[i] is LineSeries<WiFiChannelPoint> series)
                {
                    series.Stroke = ChartColors.LineStroke(color);
                    series.Fill = NetworkFill(color);
                }

                legend.Add(entry with { Color = ToBrush(color) });
            }

            chart.Update(chart.Series, legend);
        }
    }

    /// <summary>
    ///     Compares the networks of a scan with the previous scan of the same adapter: marks new and changed networks,
    ///     adds the networks that are gone (shown until the next scan). The scan becomes the one the next scan is
    ///     compared with. Another adapter (or the first scan) starts without a comparison.
    /// </summary>
    /// <param name="adapterInfo">Adapter of the scan.</param>
    /// <param name="networks">Networks of the scan.</param>
    /// <returns>The networks to show (the scanned ones and the gone ones).</returns>
    private List<WiFiNetworkInfo> CompareWithPreviousScan(WiFiAdapterInfo adapterInfo,
        IReadOnlyList<WiFiNetworkInfo> networks)
    {
        var rows = new List<WiFiNetworkInfo>(networks);
        var adapterId = adapterInfo.NetworkInterfaceInfo.Id;

        if (_previousScan != null && _previousScanAdapterId == adapterId)
        {
            // The networks of the previous scan are not shown anymore (except the gone ones): no chain of previous
            // networks over the scans
            foreach (var network in _previousScan)
                network.Previous = null;

            var comparison = WiFiScanComparer.Compare(_previousScan, networks);

            foreach (var (network, change, previous) in comparison.Changes)
            {
                network.Change = change;
                network.Previous = previous;
            }

            // Shown as they were in the previous scan (not connected, not drawn in the charts)
            foreach (var network in comparison.Gone)
            {
                network.Change = WiFiNetworkChange.Gone;
                network.IsConnected = false;

                rows.Add(network);
            }

            NetworksNew = comparison.Changes.Count(x => x.Change == WiFiNetworkChange.New);
            NetworksGone = comparison.Gone.Count;
            NetworksChanged = comparison.Changes.Count(x => x.Change == WiFiNetworkChange.Changed);
            HasComparison = true;
        }
        else
        {
            NetworksNew = 0;
            NetworksGone = 0;
            NetworksChanged = 0;
            HasComparison = false;
        }

        _previousScan = networks;
        _previousScanAdapterId = adapterId;

        return rows;
    }

    /// <summary>
    ///     Shows a notification with the changes since the previous scan (popup and / or sound, see settings), if there
    ///     are any. Like the IP Scanner, only for an automatic refresh. A click on it shows WiFi.
    /// </summary>
    /// <param name="adapterInfo">Adapter of the scan (title of the notification).</param>
    private void NotifyChanges(WiFiAdapterInfo adapterInfo)
    {
        var showPopup = SettingsManager.Current.WiFi_ShowNotificationPopup;
        var playSound = SettingsManager.Current.WiFi_NotificationSound;

        if (!showPopup && !playSound)
            return;

        var changes = Networks.Where(x => x.Change != WiFiNetworkChange.None)
            .OrderBy(WiFiNetworkToSsidStringConverter.GetSsid, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(x => x.Bssid, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (changes.Count == 0)
            return;

        // "MyNetwork (AA:BB:CC:DD:EE:FF) · New" - new = up, gone = down, changed = changed
        var lines = changes.Select(x => new NotificationLine($"{WiFiNetworkToSsidStringConverter.GetSsid(x)} ({x.Bssid})",
            WiFiNetworkChangeToStringConverter.ToLocalizedString(x.Change), GetNotificationStatus(x.Change))).ToList();

        var summary = new[]
            {
                (Count: NetworksNew, Format: Strings.XNew, Status: NotificationStatus.Up),
                (Count: NetworksGone, Format: Strings.XGone, Status: NotificationStatus.Down),
                (Count: NetworksChanged, Format: Strings.XChanged, Status: NotificationStatus.Changed)
            }
            .Where(x => x.Count > 0)
            .Select(x => new NotificationLine(null, string.Format(x.Format, x.Count), x.Status)).ToList();

        // New = up, gone = down, both = up and down, only changed = changed
        var status = NotificationStatusHelper.FromChanges(NetworksNew, NetworksGone, NetworksChanged);

        NotificationManager.Show(new NotificationInfo(ApplicationName.WiFi, status,
                adapterInfo.NetworkInterfaceInfo.Name, NotificationManager.FormatChanges(lines, summary),
                SettingsManager.Current.WiFi_NotificationCloseTime),
            showPopup, playSound);
    }

    /// <summary>
    ///     Gets the status (icon / color) of a change in the notification.
    /// </summary>
    private static NotificationStatus GetNotificationStatus(WiFiNetworkChange change)
    {
        return change switch
        {
            WiFiNetworkChange.New => NotificationStatus.Up,
            WiFiNetworkChange.Gone => NotificationStatus.Down,
            _ => NotificationStatus.Changed
        };
    }

    private void Connect()
    {
        var selectedAdapter = SelectedAdapter;
        var selectedNetwork = SelectedNetwork;

        var connectMode = WiFi.GetConnectMode(selectedNetwork.AvailableNetwork);

        var childWindow = new WiFiConnectChildWindow();

        var childWindowViewModel = new WiFiConnectViewModel(async instance =>
        {
            // Connect Open/PSK/EAP
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;

            var ssid = selectedNetwork.IsHidden ? instance.Ssid : selectedNetwork.AvailableNetwork.Ssid;

            await ConnectAsync(ssid, () =>
            {
                PasswordCredential credential = new();

                switch (instance.ConnectMode)
                {
                    case WiFiConnectMode.Psk:
                        credential.Password = SecureStringHelper.ConvertToString(instance.PreSharedKey);
                        break;
                    // Without credentials, Windows uses the logged-on user or a certificate (like an open network,
                    // an empty credential is passed)
                    case WiFiConnectMode.Eap when instance.UseCredentials:
                        credential.UserName = instance.Username;

                        if (!string.IsNullOrEmpty(instance.Domain))
                            credential.Resource = instance.Domain;

                        credential.Password = SecureStringHelper.ConvertToString(instance.Password);
                        break;
                }

                // The SSID only for a hidden network
                return WiFi.ConnectAsync(instance.Options.AdapterInfo.WiFiAdapter,
                    instance.Options.NetworkInfo.AvailableNetwork, GetReconnectionKind(instance), credential,
                    selectedNetwork.IsHidden ? instance.Ssid : null);
            });
        }, async instance =>
        {
            // Connect WPS
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;

            var ssid = selectedNetwork.IsHidden ? instance.Ssid : selectedNetwork.AvailableNetwork.Ssid;

            await ConnectAsync(ssid, () => WiFi.ConnectWpsAsync(instance.Options.AdapterInfo.WiFiAdapter,
                instance.Options.NetworkInfo.AvailableNetwork, GetReconnectionKind(instance)));
        },
            _ =>
            {
                childWindow.IsOpen = false;
                ConfigurationManager.Current.IsChildWindowOpen = false;
            }, (selectedAdapter, selectedNetwork),
            connectMode);


        childWindow.Title = selectedNetwork.IsHidden
                ? Strings.HiddenNetwork
                : string.Format(Strings.ConnectToXXX, selectedNetwork.AvailableNetwork.Ssid);

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.Current.IsChildWindowOpen = true;

        _ = Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    /// <summary>
    ///     Gets the reconnection kind of the connect dialog ("Connect automatically").
    /// </summary>
    private static WiFiReconnectionKind GetReconnectionKind(WiFiConnectViewModel instance)
    {
        return instance.ConnectAutomatically ? WiFiReconnectionKind.Automatic : WiFiReconnectionKind.Manual;
    }

    /// <summary>
    ///     Connects to a network and shows the status (connecting, result) below the networks. The networks are
    ///     scanned again afterwards.
    /// </summary>
    /// <param name="ssid">SSID of the network, shown in the status message.</param>
    /// <param name="connect">Connects to the network (Open / PSK / EAP or WPS) and returns the result.</param>
    private async Task ConnectAsync(string ssid, Func<Task<WiFiConnectionStatus>> connect)
    {
        // Show status message (not hidden by the timer of a previous message)
        _hideConnectionStatusMessageTimer.Stop();
        IsConnecting = true;
        ConnectionStatusMessage = string.Format(Strings.ConnectingToXXX, ssid);
        ConnectionStatusMessageLevel = StatusLevel.None;
        IsConnectionStatusMessageDisplayed = true;

        try
        {
            // Connect to the network
            var connectionResult = await connect();

            // Get result
            var success = connectionResult == WiFiConnectionStatus.Success;

            ConnectionStatusMessage = success
                ? string.Format(Strings.SuccessfullyConnectedToXXX, ssid)
                : string.Format(Strings.CouldNotConnectToXXXReasonXXX, ssid,
                    ResourceTranslator.Translate(ResourceIdentifier.WiFiConnectionStatus, connectionResult));
            ConnectionStatusMessageLevel = success ? StatusLevel.Success : StatusLevel.Error;
        }
        catch (Exception ex)
        {
            // E.g. the adapter was disabled while connecting
            Log.Error($"Error while connecting to the WiFi network \"{ssid}\".", ex);

            ConnectionStatusMessage = string.Format(Strings.CouldNotConnectToXXXReasonXXX, ssid, ex.Message);
            ConnectionStatusMessageLevel = StatusLevel.Error;
        }
        finally
        {
            // Done connecting
            IsConnecting = false;
        }

        // Hide message automatically
        _hideConnectionStatusMessageTimer.Stop();
        _hideConnectionStatusMessageTimer.Start();

        // Update the Wi-Fi networks.
        // Wait because an error may occur if a refresh is done directly after connecting.
        await ScanAsync(SelectedAdapter, true, 5000);
    }

    private async Task DisconnectAsync()
    {
        // The menu item is only shown for the connected network (the selected one if no network is marked anymore)
        var connectedNetwork = Networks.FirstOrDefault(x => x.IsConnected) ?? SelectedNetwork;

        try
        {
            WiFi.Disconnect(SelectedAdapter.WiFiAdapter);

            if (connectedNetwork != null)
            {
                ConnectionStatusMessage = string.Format(Strings.XXXDisconnected, WiFiNetworkToSsidStringConverter.GetSsid(connectedNetwork));
                ConnectionStatusMessageLevel = StatusLevel.None;
                IsConnectionStatusMessageDisplayed = true;
            }
        }
        catch (Exception ex)
        {
            Log.Error("Error while disconnecting the WiFi adapter.", ex);

            ConnectionStatusMessage = string.Format(Strings.CouldNotDisconnectFromXXXReasonXXX,
                WiFiNetworkToSsidStringConverter.GetSsid(connectedNetwork), ex.Message);
            ConnectionStatusMessageLevel = StatusLevel.Error;
            IsConnectionStatusMessageDisplayed = true;
        }

        // Hide message automatically
        _hideConnectionStatusMessageTimer.Stop();
        _hideConnectionStatusMessageTimer.Start();

        // Refresh
        await ScanAsync(SelectedAdapter, true, GlobalStaticConfiguration.ApplicationUIRefreshInterval);
    }

    private Task Export()
    {
        var childWindow = new ExportChildWindow();

        var childWindowViewModel = new ExportViewModel(async instance =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;

            try
            {
                // The networks shown in the grid (band filter, search) in their order. Copied on the UI thread, exported
                // in the background
                var networks = NetworksView.GetItemsInViewOrder<WiFiNetworkInfo>(instance.ExportAll, SelectedNetworks);

                await Task.Run(() => ExportManager.Export(instance.FilePath, instance.FileType, networks));
            }
            catch (Exception ex)
            {
                Log.Error("Error while exporting data as " + instance.FileType, ex);

                await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error,
                   Strings.AnErrorOccurredWhileExportingTheData + Environment.NewLine +
                   Environment.NewLine + ex.Message, ChildWindowIcon.Error);
            }

            SettingsManager.Current.WiFi_ExportFileType = instance.FileType;
            SettingsManager.Current.WiFi_ExportFilePath = instance.FilePath;
        }, _ =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;
        }, [
            ExportFileType.Csv, ExportFileType.Xml, ExportFileType.Json
        ], true, SettingsManager.Current.WiFi_ExportFileType,
        SettingsManager.Current.WiFi_ExportFilePath);

        childWindow.Title = Strings.Export;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.Current.IsChildWindowOpen = true;

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    public void OnViewVisible()
    {
        // The access may have been allowed in the Windows settings in the meantime
        _ = CheckAccessAsync();

        _autoRefreshTimer.Resume();
    }

    public void OnViewHide()
    {
        _autoRefreshTimer.Pause();
    }

    #endregion

    #region Events

    private void HideConnectionStatusMessageTimer_Tick(object sender, EventArgs e)
    {
        _hideConnectionStatusMessageTimer.Stop();
        IsConnectionStatusMessageDisplayed = false;
    }

    /// <summary>
    /// Gets the command to filter right away (Enter in the search box, see
    /// <see cref="NETworkManager.Utilities.WPF.SearchTextBoxHelper"/>).
    /// </summary>
    public ICommand ApplySearchCommand => _searchDelay.ApplyCommand;

    /// <summary>
    /// Filters with the current <see cref="Search"/> right away.
    /// </summary>
    private void ApplySearch()
    {
        NetworksView.Refresh();
    }

    #endregion
}