using log4net;
using MahApps.Metro.Controls;
using NETworkManager.Controls;
using NETworkManager.Converters;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Export;
using NETworkManager.Models.Network;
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
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;

namespace NETworkManager.ViewModels;

public class SNTPLookupViewModel : ViewModelBase
{
    #region Variables
    private static readonly ILog Log = LogManager.GetLogger(typeof(SNTPLookupViewModel));

    private readonly Guid _tabId;
    private bool _isLoading;
    private bool _firstLoad = true;

    // Opened with a server (e.g. run command): queried when the tab is shown
    private readonly bool _startQuery;
    private bool _closed;
    private CancellationTokenSource _cancellationTokenSource;

    // SNTP server removed from the settings, an edit adds it again (see SNTPServers_CollectionChanged)
    private ServerConnectionInfoProfile _removedSNTPServer;

    private readonly InputSuggestions _sntpServerSuggestions = InputSuggestions.ForSNTPLookupSNTPServers();

    /// <summary>
    /// Gets the SNTP servers and the SNTP server history for the SNTP server input (grouped).
    /// </summary>
    public ICollectionView SNTPServers => _sntpServerSuggestions.View;

    /// <summary>
    /// Gets the names of the SNTP servers for the Tab completion of the SNTP server input.
    /// </summary>
    public IEnumerable<string> SNTPServerNames => _sntpServerSuggestions.ProfileNames;

    /// <summary>
    /// Gets or sets the SNTP server input: names of SNTP servers (profiles) and / or SNTP servers (ip/host:port),
    /// separated by ";" (see <see cref="Models.Network.SNTPServer.TryResolveServers"/>).
    /// </summary>
    public string SNTPServer
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.SNTPLookup_SelectedSNTPServer_v2 = value;

            field = value;
            OnPropertyChanged();
        }
    }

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
    /// Gets if the times are shown in local time instead of UTC (setting).
    /// </summary>
    public bool ShowLocalTime => SettingsManager.Current.SNTPLookup_ShowLocalTime;

    /// <summary>
    /// Gets the format of the headers of the time columns, e.g. "{0} (UTC)" or "{0} (UTC+01:00)".
    /// </summary>
    public string TimeHeaderFormat => "{0} (" + DateTimeHelper.GetUtcOffsetLabel(
        ShowLocalTime ? TimeZoneInfo.Local.GetUtcOffset(DateTime.UtcNow) : TimeSpan.Zero) + ")";

    /// <summary>
    /// Gets if a query was started in this tab (the counters are shown).
    /// </summary>
    public bool HasQuery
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
    /// Gets the number of servers of the query.
    /// </summary>
    public int ServerCount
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
    /// Gets the number of servers with an error.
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
    /// Gets the time of the last query.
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

    public ObservableCollection<SNTPLookupInfo> Results
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
        }
    } = [];

    public ICollectionView ResultsView { get; }

    public SNTPLookupInfo SelectedResult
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
    /// Gets the level of the status message (icon and color).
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
    /// Initializes a new instance of the <see cref="SNTPLookupViewModel"/> class.
    /// </summary>
    /// <param name="tabId">Id of the tab.</param>
    /// <param name="sntpServer">SNTP server input, null for the last used one.</param>
    /// <param name="start">Queries the server on the first load. If false, the input is only filled in.</param>
    public SNTPLookupViewModel(Guid tabId, string sntpServer, bool start)
    {
        _isLoading = true;

        ConfigurationManager.Current.SNTPLookupTabCount++;

        _tabId = tabId;
        _startQuery = start && !string.IsNullOrWhiteSpace(sntpServer);

        if (string.IsNullOrWhiteSpace(sntpServer))
            sntpServer = SettingsManager.Current.SNTPLookup_SelectedSNTPServer_v2;

        // The first SNTP server if the last used input is no longer valid
        SNTPServer = Models.Network.SNTPServer.TryResolveServers(sntpServer,
            SettingsManager.Current.SNTPLookup_SNTPServers, out _, out _)
            ? sntpServer
            : SettingsManager.Current.SNTPLookup_SNTPServers.FirstOrDefault()?.Name;

        // Follow a rename of an SNTP server in the settings
        SettingsManager.Current.SNTPLookup_SNTPServers.CollectionChanged += SNTPServers_CollectionChanged;

        // Show the times in local time / UTC
        SettingsManager.Current.PropertyChanged += SettingsManager_PropertyChanged;

        ResultsView = CollectionViewSource.GetDefaultView(Results);
        ResultsView.SortDescriptions.Add(
            new SortDescription(nameof(SNTPLookupInfo.Server), ListSortDirection.Ascending));

        _isLoading = false;
    }

    /// <summary>
    /// Called when the view is loaded.
    /// </summary>
    public void OnLoaded()
    {
        if (!_firstLoad)
            return;

        _firstLoad = false;

        if (_startQuery)
            _ = QueryAsync();
    }

    #endregion

    #region ICommands & Actions

    public ICommand QueryCommand => new RelayCommand(_ => QueryAction(), Query_CanExecute);

    private bool Query_CanExecute(object parameter)
    {
        return !DialogHelper.IsAnyDialogOpen();
    }

    private void QueryAction()
    {
        if (IsRunning)
            Cancel();
        else
            _ = QueryAsync();
    }

    /// <summary>
    /// Gets the command to copy a column of the selected results, one line per result (parameter: name of the column).
    /// </summary>
    public ICommand CopySelectedResultsCommand => new RelayCommand(CopySelectedResultsAction);

    private void CopySelectedResultsAction(object parameter)
    {
        // Like in the grid (times in UTC or local time, numbers with unit)
        Func<SNTPLookupInfo, string> selector = parameter switch
        {
            "Server" => x => x.Server,
            "IPEndPoint" => x => x.IPEndPoint,
            "NetworkTime" => x => FormatTime(x.DateTime.NetworkTime),
            "LocalStartTime" => x => FormatTime(x.DateTime.LocalStartTime),
            "LocalEndTime" => x => FormatTime(x.DateTime.LocalEndTime),
            "Offset" => x => Convert(new DoubleToSecondsStringConverter(), x.DateTime.Offset),
            "RoundTripDelay" => x => Convert(new DoubleToMillisecondsStringConverter(), x.DateTime.RoundTripDelay),
            _ => null
        };

        if (selector == null)
            return;

        ClipboardHelper.SetClipboard(string.Join(Environment.NewLine,
            ResultsView.GetSelectedItemsInViewOrder<SNTPLookupInfo>(SelectedResults).Select(selector)));

        string FormatTime(DateTime time) =>
            DateTimeHelper.DateTimeToFullDateTimeString(ShowLocalTime ? time.ToLocalTime() : time);

        static string Convert(IValueConverter converter, double value) =>
            (string)converter.Convert(value, typeof(string), null, CultureInfo.CurrentCulture);
    }

    public ICommand ExportCommand => new RelayCommand(_ => ExportAction(), Export_CanExecute);

    private bool Export_CanExecute(object parameter) => !DialogHelper.IsAnyDialogOpen() && !ResultsView.IsEmpty;

    private void ExportAction()
    {
        _ = Export();
    }

    #endregion

    #region Methods

    private async Task QueryAsync()
    {
        if (!Models.Network.SNTPServer.TryResolveServers(SNTPServer, SettingsManager.Current.SNTPLookup_SNTPServers,
                out var servers, out var useWindowsNTPServer))
            return;

        // A single SNTP server name is already in the list
        if (!Models.Network.SNTPServer.IsSingleName(SNTPServer, SettingsManager.Current.SNTPLookup_SNTPServers))
            ListHelper.Modify(SettingsManager.Current.SNTPLookup_SNTPServerHistory, SNTPServer.Trim(),
                SettingsManager.Current.General_HistoryListEntries);

        IsStatusMessageDisplayed = false;
        StatusMessage = string.Empty;
        StatusMessageLevel = StatusLevel.None;

        IsRunning = true;

        // Reset the latest results
        Results.Clear();
        ErrorCount = 0;
        ServerCount = servers.Count;
        HasQuery = true;

        // The offset to UTC may have changed (daylight saving time)
        OnPropertyChanged(nameof(TimeHeaderFormat));

        DragablzTabItem.SetTabHeader(_tabId, SNTPServer);

        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = new CancellationTokenSource();
        var cancellationToken = _cancellationTokenSource.Token;

        if (useWindowsNTPServer)
        {
            try
            {
                // In the background, finding a domain controller can take some seconds
                var windowsServers = await Task.Run(WindowsNTPServer.GetServers, cancellationToken)
                    .WaitAsync(cancellationToken);

                if (windowsServers.Count == 0)
                    AppendStatusMessage(Strings.NoWindowsNTPServerFoundMessage);

                servers = Models.Network.SNTPServer.RemoveDuplicates([.. windowsServers, .. servers]);
            }
            catch (OperationCanceledException)
            {
                EndQuery();
                return;
            }
            catch (Exception ex)
            {
                Log.Error("Could not get the NTP servers of Windows", ex);

                AppendStatusMessage(Strings.NoWindowsNTPServerFoundMessage);
            }

            ServerCount = servers.Count;
        }

        SNTPLookupSettings settings = new(
            SettingsManager.Current.SNTPLookup_Timeout
        );

        SNTPLookup lookup = new(settings);

        lookup.ResultReceived += Lookup_ResultReceived;
        lookup.LookupError += Lookup_LookupError;
        lookup.LookupComplete += Lookup_LookupComplete;

        // The lookup reports its errors and always completes (IsRunning = false)
        _ = lookup.QueryAsync(servers, SettingsManager.Current.Network_ResolveHostnamePreferIPv4,
            cancellationToken);
    }

    private void EndQuery()
    {
        if (IsCanceling)
            AppendStatusMessage(Strings.CanceledByUserMessage, StatusLevel.None);

        LastQueryTime = DateTime.Now;
        IsCanceling = false;
        IsRunning = false;
    }

    private void Cancel()
    {
        if (IsCanceling)
            return;

        IsCanceling = true;
        _cancellationTokenSource?.Cancel();
    }

    private void AppendStatusMessage(string message, StatusLevel level = StatusLevel.Error)
    {
        if (!string.IsNullOrEmpty(StatusMessage))
            StatusMessage += Environment.NewLine;

        StatusMessage += message;

        StatusMessageLevel = StatusMessageLevel.MostSevere(level);
        IsStatusMessageDisplayed = true;
    }

    private Task Export()
    {
        var window = DialogHelper.GetActiveWindow();

        var childWindow = new ExportChildWindow();

        var childWindowViewModel = new ExportViewModel(async instance =>
        {
            childWindow.IsOpen = false;

            try
            {
                // The rows shown in the grid (search / filter) in the order shown (sorting). Copied on the UI thread,
                // exported in the background
                var results = ResultsView.GetItemsInViewOrder<SNTPLookupInfo>(instance.ExportAll, SelectedResults);

                await Task.Run(() => ExportManager.Export(instance.FilePath, instance.FileType, results));
            }
            catch (Exception ex)
            {
                Log.Error("Error while exporting data as " + instance.FileType, ex);

                await DialogHelper.ShowMessageAsync(window, Strings.Error,
                      Strings.AnErrorOccurredWhileExportingTheData + Environment.NewLine +
                       Environment.NewLine + ex.Message, ChildWindowIcon.Error);
            }

            SettingsManager.Current.SNTPLookup_ExportFileType = instance.FileType;
            SettingsManager.Current.SNTPLookup_ExportFilePath = instance.FilePath;
        }, _ =>
        {
            childWindow.IsOpen = false;
        }, [
            ExportFileType.Csv, ExportFileType.Xml, ExportFileType.Json
        ], SelectedResults is { Count: > 0 }, SettingsManager.Current.SNTPLookup_ExportFileType, SettingsManager.Current.SNTPLookup_ExportFilePath);

        childWindow.Title = Strings.Export;

        childWindow.DataContext = childWindowViewModel;

        return window.ShowChildWindowAsync(childWindow);
    }

    public void OnClose()
    {
        // Prevent multiple calls
        if (_closed)
            return;

        _closed = true;

        if (IsRunning)
            Cancel();

        SettingsManager.Current.SNTPLookup_SNTPServers.CollectionChanged -= SNTPServers_CollectionChanged;
        SettingsManager.Current.PropertyChanged -= SettingsManager_PropertyChanged;

        ConfigurationManager.Current.SNTPLookupTabCount--;
    }

    #endregion

    #region Events

    private void SettingsManager_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SettingsInfo.SNTPLookup_ShowLocalTime))
            return;

        OnPropertyChanged(nameof(ShowLocalTime));
        OnPropertyChanged(nameof(TimeHeaderFormat));
    }

    /// <summary>
    /// An SNTP server was edited in the settings (removed and added again): a new name is replaced in the input. A
    /// deleted SNTP server is removed from it (otherwise its name would be queried as a hostname).
    /// </summary>
    private void SNTPServers_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        switch (e.Action)
        {
            case NotifyCollectionChangedAction.Remove:
                var removed = e.OldItems?.OfType<ServerConnectionInfoProfile>().FirstOrDefault();
                _removedSNTPServer = removed;

                // Not added again right after (edit, see SNTPLookupSettingsViewModel): deleted
                Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
                {
                    if (removed == null || !ReferenceEquals(_removedSNTPServer, removed))
                        return;

                    _removedSNTPServer = null;
                    ReplaceSNTPServerName(removed.Name, null);
                }));
                break;
            case NotifyCollectionChangedAction.Add when _removedSNTPServer != null:
                var added = e.NewItems?.OfType<ServerConnectionInfoProfile>().FirstOrDefault();

                ReplaceSNTPServerName(_removedSNTPServer.Name, added?.Name);
                _removedSNTPServer = null;
                break;
        }
    }

    /// <summary>
    /// Replaces the name of an SNTP server in the input (null: removed), the first SNTP server if nothing is left. The
    /// last used input of new tabs is changed by SNTPLookupSettingsViewModel.
    /// </summary>
    private void ReplaceSNTPServerName(string oldName, string newName)
    {
        var newInput = NamedReferenceInput.ReplaceName(SNTPServer, oldName, newName);

        // Another SNTP server, not used in this tab
        if (newInput == SNTPServer)
            return;

        _isLoading = true;

        SNTPServer = string.IsNullOrWhiteSpace(newInput)
            ? SettingsManager.Current.SNTPLookup_SNTPServers.FirstOrDefault()?.Name
            : newInput;

        _isLoading = false;
    }

    private void Lookup_ResultReceived(object sender, SNTPLookupResultArgs e)
    {
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal,
            new Action(delegate { Results.Add(e.Args); }));
    }

    private void Lookup_LookupError(object sender, SNTPLookupErrorArgs e)
    {
        var message = e.Error switch
        {
            SNTPLookupError.Timeout => Strings.IPStatus_TimedOut,
            SNTPLookupError.PortUnreachable => Strings.IPStatus_DestinationPortUnreachable,
            SNTPLookupError.InvalidAnswer => Strings.InvalidAnswerFromSNTPServer,
            _ => e.ErrorMessage
        };

        // The message of a DNS error contains the server
        if (e.Error != SNTPLookupError.DNS)
            message = string.IsNullOrEmpty(e.IPEndPoint)
                ? $"{e.Server} ==> {message}"
                : $"{e.Server} ({e.IPEndPoint}) ==> {message}";

        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal,
            new Action(() =>
            {
                ErrorCount++;
                AppendStatusMessage(message);
            }));
    }

    private void Lookup_LookupComplete(object sender, EventArgs e)
    {
        // After the results and errors, which are queued with the same priority
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(EndQuery));
    }

    #endregion
}