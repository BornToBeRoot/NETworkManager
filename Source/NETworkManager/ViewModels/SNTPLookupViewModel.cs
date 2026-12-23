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
    private readonly bool _isLoading;
    private bool _closed;
    private CancellationTokenSource _cancellationTokenSource;

    // The selected SNTP server was removed from the settings, an edit adds it again (see SNTPServers_CollectionChanged)
    private bool _isSNTPServerRemoved;
    private ServerConnectionInfoProfile _editedSNTPServer;

    public ICollectionView SNTPServers { get; }

    public ServerConnectionInfoProfile SNTPServer
    {
        get;
        set
        {
            // Null: the ComboBox lost its selection (e.g. the only SNTP server was edited in the settings)
            if (value == null || value == field)
                return;

            // Not the server the ComboBox selects instead of a removed one
            if (!_isLoading && !_isSNTPServerRemoved)
                SettingsManager.Current.SNTPLookup_SelectedSNTPServer = value;

            field = value;
            OnPropertyChanged();
        }
    } = new();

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

    public SNTPLookupViewModel(Guid tabId)
    {
        _isLoading = true;

        ConfigurationManager.Current.SNTPLookupTabCount++;

        _tabId = tabId;

        // Before the view is created, so a removed SNTP server is noticed before the ComboBox selects another one
        SettingsManager.Current.SNTPLookup_SNTPServers.CollectionChanged += SNTPServers_CollectionChanged;

        SNTPServers = new CollectionViewSource { Source = SettingsManager.Current.SNTPLookup_SNTPServers }.View;
        SNTPServers.SortDescriptions.Add(new SortDescription(nameof(ServerConnectionInfoProfile.Name),
            ListSortDirection.Ascending));
        SNTPServer =
            SNTPServers.SourceCollection.Cast<ServerConnectionInfoProfile>().FirstOrDefault(x =>
                x.Name == SettingsManager.Current.SNTPLookup_SelectedSNTPServer?.Name) ??
            SNTPServers.SourceCollection.Cast<ServerConnectionInfoProfile>().FirstOrDefault();

        ResultsView = CollectionViewSource.GetDefaultView(Results);
        ResultsView.SortDescriptions.Add(
            new SortDescription(nameof(SNTPLookupInfo.Server), ListSortDirection.Ascending));

        _isLoading = false;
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
            Query();
    }

    /// <summary>
    /// Gets the command to copy a column of the selected results, one line per result (parameter: name of the column).
    /// </summary>
    public ICommand CopySelectedResultsCommand => new RelayCommand(CopySelectedResultsAction);

    private void CopySelectedResultsAction(object parameter)
    {
        // Numbers like in the grid (with unit)
        Func<SNTPLookupInfo, string> selector = parameter switch
        {
            "Server" => x => x.Server,
            "IPEndPoint" => x => x.IPEndPoint,
            "NetworkTime" => x => DateTimeHelper.DateTimeToFullDateTimeString(x.DateTime.NetworkTime),
            "Offset" => x => Convert(new DoubleToSecondsStringConverter(), x.DateTime.Offset),
            "RoundTripDelay" => x => Convert(new DoubleToMillisecondsStringConverter(), x.DateTime.RoundTripDelay),
            _ => null
        };

        if (selector == null)
            return;

        ClipboardHelper.SetClipboard(string.Join(Environment.NewLine,
            ResultsView.GetSelectedItemsInViewOrder<SNTPLookupInfo>(SelectedResults).Select(selector)));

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

    private void Query()
    {
        IsStatusMessageDisplayed = false;
        StatusMessage = string.Empty;
        StatusMessageLevel = StatusLevel.None;

        IsRunning = true;

        // Reset the latest results
        Results.Clear();
        ErrorCount = 0;
        ServerCount = SNTPServer.Servers.Count;
        HasQuery = true;

        DragablzTabItem.SetTabHeader(_tabId, SNTPServer.Name);

        SNTPLookupSettings settings = new(
            SettingsManager.Current.SNTPLookup_Timeout
        );

        SNTPLookup lookup = new(settings);

        lookup.ResultReceived += Lookup_ResultReceived;
        lookup.LookupError += Lookup_LookupError;
        lookup.LookupComplete += Lookup_LookupComplete;

        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = new CancellationTokenSource();

        // The lookup reports its errors and always completes (IsRunning = false)
        _ = lookup.QueryAsync(SNTPServer.Servers, SettingsManager.Current.Network_ResolveHostnamePreferIPv4,
            _cancellationTokenSource.Token);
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
        ], true, SettingsManager.Current.SNTPLookup_ExportFileType, SettingsManager.Current.SNTPLookup_ExportFilePath);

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

        ConfigurationManager.Current.SNTPLookupTabCount--;
    }

    #endregion

    #region Events

    /// <summary>
    /// The selected SNTP server was edited (removed and added again) or deleted in the settings: the edited one is
    /// selected again, otherwise the one selected by the ComboBox is kept (or the first one).
    /// </summary>
    private void SNTPServers_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        switch (e.Action)
        {
            case NotifyCollectionChangedAction.Remove when e.OldItems?.Contains(SNTPServer) == true:
                _isSNTPServerRemoved = true;
                _editedSNTPServer = null;

                // After an edited server was added again
                Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
                {
                    _isSNTPServerRemoved = false;

                    if (_editedSNTPServer != null)
                        SNTPServer = _editedSNTPServer;
                    else if (!SettingsManager.Current.SNTPLookup_SNTPServers.Contains(SNTPServer))
                        SNTPServer = SettingsManager.Current.SNTPLookup_SNTPServers.FirstOrDefault();
                }));
                break;
            case NotifyCollectionChangedAction.Add when _isSNTPServerRemoved:
                _editedSNTPServer = e.NewItems?.OfType<ServerConnectionInfoProfile>().FirstOrDefault();
                break;
        }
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
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
        {
            if (IsCanceling)
                AppendStatusMessage(Strings.CanceledByUserMessage, StatusLevel.None);

            LastQueryTime = DateTime.Now;
            IsCanceling = false;
            IsRunning = false;
        }));
    }

    #endregion
}