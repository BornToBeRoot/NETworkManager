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
    public ObservableCollection<TracerouteHopInfo> Results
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
    public TracerouteHopInfo SelectedResult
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
    /// Gets or sets the list of currently selected traceroute result hops (for multi-selection).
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
        ResultsView.SortDescriptions.Add(new SortDescription(nameof(TracerouteHopInfo.Hop),
            ListSortDirection.Ascending));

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
        if (name is not ApplicationName applicationName || SelectedResult?.IPAddress == null)
            return;

        var host = !string.IsNullOrEmpty(SelectedResult.Hostname)
            ? SelectedResult.Hostname
            : SelectedResult.IPAddress.ToString();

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
        var time = timeIdentifier switch
        {
            "1" => Ping.TimeToString(SelectedResult.Status1, SelectedResult.Time1),
            "2" => Ping.TimeToString(SelectedResult.Status2, SelectedResult.Time2),
            "3" => Ping.TimeToString(SelectedResult.Status3, SelectedResult.Time3),
            _ => "-/-"
        };

        ClipboardHelper.SetClipboard(time);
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

        Results.Clear();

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
            var traceroute = new Traceroute(new TracerouteOptions(
                SettingsManager.Current.Traceroute_Timeout,
                GlobalStaticConfiguration.LimitICMPBuffer(SettingsManager.Current.Traceroute_Buffer),
                SettingsManager.Current.Traceroute_MaximumHops,
                SettingsManager.Current.Traceroute_DontFragment,
                SettingsManager.Current.Traceroute_ResolveHostname,
                SettingsManager.Current.Traceroute_CheckIPApiIPGeolocation
            ));

            traceroute.HopReceived += Traceroute_HopReceived;
            traceroute.TraceComplete += Traceroute_TraceComplete;

            // Add the host to history (before the start: an error here must not end a running trace in the UI)
            ListHelper.Modify(SettingsManager.Current.Traceroute_HostHistory, Host,
                SettingsManager.Current.General_HistoryListEntries);

            // Canceled while the host name was resolved: the trace ends right away (TraceComplete)
            traceroute.TraceAsync(ipAddress, _cancellationTokenSource.Token);
        }
        catch (Exception ex) // This will catch any exception
        {
            Log.Error("Error while starting the trace", ex);

            IsCanceling = false;
            IsRunning = false;

            DisplayStatusMessage(ex.GetBaseException().Message);
        }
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
                // The rows shown in the grid (search / filter) in the order shown (sorting). Copied on the UI thread,
                // exported in the background
                var results = ResultsView.GetItemsInViewOrder<TracerouteHopInfo>(instance.ExportAll, SelectedResults);

                await Task.Run(() => ExportManager.Export(instance.FilePath, instance.FileType, results));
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

        ConfigurationManager.Current.TracerouteTabCount--;
    }

    #endregion

    #region Events

    private void Traceroute_HopReceived(object sender, TracerouteHopReceivedArgs e)
    {
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(delegate
        {
            // Check error
            if (e.Args.IPGeolocationResult.HasError)
            {
                Log.Error(
                    $"ip-api.com error: {e.Args.IPGeolocationResult.ErrorMessage}, error code: {e.Args.IPGeolocationResult.ErrorCode}");

                // Translated (the exception text of .NET is logged), like the IP geolocation widget of the dashboard
                if (!_ipGeolocationErrorIsShown)
                {
                    _ipGeolocationErrorIsShown = true;

                    DisplayStatusMessage(WebRequestErrorMessage.Get(IPGeolocationService.Host,
                        IPGeolocationService.RequestTimeout, e.Args.IPGeolocationResult.Error));
                }
            }

            // Check rate limit 
            if (!_ipGeolocationRateLimitIsReached && e.Args.IPGeolocationResult.RateLimitIsReached)
            {
                _ipGeolocationRateLimitIsReached = true;

                Log.Warn(
                    $"ip-api.com rate limit reached. Try again in {e.Args.IPGeolocationResult.RateLimitRemainingTime} seconds.");

                DisplayStatusMessage(
                    $"ip-api.com {string.Format(Strings.RateLimitReachedTryAgainInXSeconds, e.Args.IPGeolocationResult.RateLimitRemainingTime)}",
                    StatusLevel.Warning);
            }

            Results.Add(e.Args);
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
                traceroute.TraceComplete -= Traceroute_TraceComplete;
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