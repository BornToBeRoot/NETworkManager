using log4net;
using MahApps.Metro.Controls;
using NETworkManager.Controls;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Export;
using NETworkManager.Models.RDAP;
using NETworkManager.Navigation;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Validators;
using NETworkManager.Views;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;

namespace NETworkManager.ViewModels;

public class RDAPViewModel : ViewModelBase
{
    #region Variables

    private static readonly ILog Log = LogManager.GetLogger(typeof(RDAPViewModel));

    private readonly Guid _tabId;
    private readonly bool _isLoading;
    private CancellationTokenSource _cancellationTokenSource;
    private bool _firstLoad = true;
    private bool _closed;

    public string Query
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

    public ICollectionView QueryHistoryView { get; }

    public List<RDAPQueryType> QueryTypes { get; } = [.. Enum.GetValues<RDAPQueryType>()];

    public RDAPQueryType QueryType
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.RDAP_QueryType = value;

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

    public bool IsResultVisible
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

    public List<RDAPObjectInfo> Results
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
    ///     Show the raw JSON response(s) instead of the parsed view.
    /// </summary>
    public bool ShowRawJSON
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

    public string RawJSON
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
    ///     Offer to open the domain in the Whois tool, if no RDAP server is known for it.
    /// </summary>
    public bool IsOpenInWhoisVisible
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
    ///     Query of the result (e.g. the registered domain of a subdomain), shown in the header.
    /// </summary>
    public RDAPQuery ResultQuery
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
    ///     Time of the last query, null before the first one.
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

    private RDAPResult _result;
    private List<string> _resultWarnings = [];
    private string _whoisDomain;

    #endregion

    #region Contructor, load settings

    public RDAPViewModel(Guid tabId, string query, RDAPQueryType? queryType, bool start = true)
    {
        _firstLoad = start;

        _isLoading = true;

        ConfigurationManager.Current.RDAPTabCount++;

        _tabId = tabId;
        Query = query;

        // Set collection view
        QueryHistoryView = CollectionViewSource.GetDefaultView(SettingsManager.Current.RDAP_QueryHistory);

        LoadSettings();

        // A query from a profile brings its own type.
        if (queryType != null)
            QueryType = queryType.Value;

        _isLoading = false;
    }

    public void OnLoaded()
    {
        if (!_firstLoad)
            return;

        if (!string.IsNullOrEmpty(Query))
            _ = RunQuery();

        _firstLoad = false;
    }

    private void LoadSettings()
    {
        QueryType = SettingsManager.Current.RDAP_QueryType;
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
            Stop();
        else
            _ = RunQuery();
    }

    public ICommand OpenInWhoisCommand => new RelayCommand(_ => OpenInWhoisAction());

    private void OpenInWhoisAction()
    {
        NavigationManager.Open(new ApplicationRequest(ApplicationName.Whois) { Target = _whoisDomain });
    }

    /// <summary>
    ///     Opens a link of a notice (e.g. terms of service). Only URLs validated by <see cref="RDAPObjectInfo" />
    ///     are passed to this command.
    /// </summary>
    public ICommand OpenUrlCommand => new RelayCommand(OpenUrlAction);

    private static void OpenUrlAction(object url)
    {
        ExternalProcessStarter.OpenUrl((string)url);
    }

    /// <summary>
    ///     Selected rows of the table whose context menu is open, in the order shown (set by the view).
    /// </summary>
    public IReadOnlyList<object> SelectedRows
    {
        get;
        set
        {
            field = value;
            OnPropertyChanged();
        }
    } = [];

    /// <summary>
    ///     Nameserver whose context menu is open ("Open in", set by the view), null for the other tables.
    /// </summary>
    public RDAPNameserverItem SelectedNameserver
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
    ///     Gets the command to copy a value of all selected rows (one per line). Parameter: name of the value.
    /// </summary>
    public ICommand CopySelectedRowsCommand => new RelayCommand(CopySelectedRowsAction);

    private void CopySelectedRowsAction(object parameter)
    {
        var values = SelectedRows.Select(x => GetRowValue(x, (string)parameter)).Where(x => !string.IsNullOrEmpty(x))
            .ToList();

        // Keep the clipboard if no selected row has the value (e.g. the phone number of a redacted contact).
        if (values.Count > 0)
            ClipboardHelper.SetClipboard(string.Join(Environment.NewLine, values));
    }

    private static string GetRowValue(object row, string name)
    {
        object value = row switch
        {
            RDAPEventItem x => name switch
            {
                nameof(x.Action) => x.Action,
                nameof(x.Date) => x.Date,
                _ => x.Actor
            },
            RDAPNameserverItem x => name == nameof(x.Name) ? x.Name : x.IPAddresses,
            RDAPDSDataItem x => name switch
            {
                nameof(x.KeyTag) => x.KeyTag,
                nameof(x.Algorithm) => x.Algorithm,
                nameof(x.DigestType) => x.DigestType,
                _ => x.Digest
            },
            RDAPKeyDataItem x => name switch
            {
                nameof(x.Flags) => x.Flags,
                nameof(x.Protocol) => x.Protocol,
                nameof(x.Algorithm) => x.Algorithm,
                _ => x.PublicKey
            },
            RDAPNetworkItem x => GetRangeValue(name, x.Handle, x.Name, x.Range, x.Country),
            RDAPAutnumItem x => GetRangeValue(name, x.Handle, x.Name, x.Range, x.Country),
            RDAPContactItem x => name switch
            {
                nameof(x.Roles) => x.Roles,
                nameof(x.Name) => x.Name,
                nameof(x.Organization) => x.Organization,
                nameof(x.Email) => x.Email,
                nameof(x.Handle) => x.Handle,
                nameof(x.JobTitle) => x.JobTitle,
                nameof(x.Phone) => x.Phone,
                nameof(x.Address) => x.Address,
                nameof(x.Website) => x.Website,
                nameof(x.PublicIds) => x.PublicIds,
                nameof(x.Status) => x.Status,
                _ => x.Remarks
            },
            _ => null
        };

        return value?.ToString();
    }

    private static string GetRangeValue(string name, string handle, string rangeName, string range, string country)
    {
        return name switch
        {
            nameof(RDAPNetworkItem.Handle) => handle,
            nameof(RDAPNetworkItem.Name) => rangeName,
            nameof(RDAPNetworkItem.Range) => range,
            _ => country
        };
    }

    /// <summary>
    ///     Gets the command to show the details of all contacts.
    /// </summary>
    public ICommand ExpandAllCommand => new RelayCommand(_ => SetIsExpanded(true), _ => HasContacts);

    /// <summary>
    ///     Gets the command to hide the details of all contacts.
    /// </summary>
    public ICommand CollapseAllCommand => new RelayCommand(_ => SetIsExpanded(false), _ => HasContacts);

    private bool HasContacts => Results?.Any(x => x.Contacts.Count > 0) == true;

    private void SetIsExpanded(bool isExpanded)
    {
        foreach (var contact in Results.SelectMany(x => x.Contacts))
            contact.IsExpanded = isExpanded;
    }

    public ICommand ExportCommand => new RelayCommand(_ => ExportAction(), _ => Export_CanExecute());

    private bool Export_CanExecute()
    {
        return !DialogHelper.IsAnyDialogOpen() && _result != null;
    }

    private void ExportAction()
    {
        _ = Export();
    }

    #endregion

    #region Methods

    private async Task RunQuery()
    {
        IsStatusMessageDisplayed = false;
        IsOpenInWhoisVisible = false;
        IsResultVisible = false;
        IsRunning = true;

        _result = null;
        Results = null;
        RawJSON = null;

        DragablzTabItem.SetTabHeader(_tabId, Query);

        var parseError = RDAPQueryParser.TryParse(QueryType, Query, out var input);

        if (parseError != RDAPQueryParseError.None)
        {
            ShowStatusMessage(RDAPQueryValidator.GetErrorMessage(parseError), StatusLevel.Error);
            IsRunning = false;

            return;
        }

        // A subdomain (e.g. a hostname) is queried as its registered domain, which is also used for the error messages
        // and Whois.
        var query = RDAPQueryParser.GetRegisteredDomain(input) ?? input;

        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = new CancellationTokenSource();

        try
        {
            _result = await RDAPClient.GetInstance().QueryAsync(query, GlobalStaticConfiguration.RDAP_CachePath,
                TimeSpan.FromSeconds(SettingsManager.Current.RDAP_Timeout),
                SettingsManager.Current.RDAP_FollowReferral, _cancellationTokenSource.Token);

            List<RDAPObjectInfo> results =
            [
                // The "Result" header is already shown. Titles are only needed to tell registry and registrar apart.
                new(_result, _result.Referral == null ? null : Strings.Registry)
            ];

            if (_result.Referral != null)
                results.Add(new RDAPObjectInfo(_result.Referral, Strings.Registrar));

            Results = results;
            RawJSON = string.Join(Environment.NewLine + Environment.NewLine,
                results.Select(x => $"// {x.RequestUrl}{Environment.NewLine}{x.FormattedJson}"));

            ResultQuery = _result.Query;
            IsResultVisible = true;

            List<string> messages = [];

            if (_result.Query.Value != input.Value)
                messages.Add(string.Format(Strings.RDAPXIsNotARegisteredDomainShowingY, input.Value,
                    _result.Query.Value));

            if (_result.ReferralError != null)
                messages.Add(GetReferralErrorMessage(_result.ReferralError, query));

            _resultWarnings = messages;

            if (messages.Count > 0)
                ShowStatusMessage(string.Join(Environment.NewLine, messages), StatusLevel.Warning);

            ListHelper.Modify(SettingsManager.Current.RDAP_QueryHistory, Query,
                SettingsManager.Current.General_HistoryListEntries);
        }
        catch (OperationCanceledException)
        {
            ShowStatusMessage(Strings.CanceledByUserMessage, StatusLevel.None);
        }
        catch (RDAPException ex)
        {
            Log.Warn($"RDAP query failed ({ex.Kind}): {ex.RequestUrl} - {ex.Message}");
            ShowStatusMessage(GetErrorMessage(ex, query), StatusLevel.Error);

            if (ex.Kind == RDAPErrorKind.NoServer && query.Type == RDAPQueryType.Domain)
            {
                _whoisDomain = query.DomainName;
                IsOpenInWhoisVisible = true;
            }
        }
        catch (Exception ex)
        {
            Log.Error("Error while querying RDAP.", ex);
            ShowStatusMessage(ex.Message, StatusLevel.Error);
        }
        finally
        {
            LastQueryTime = DateTime.Now;
            IsRunning = false;
            IsCanceling = false;
        }
    }

    private void Stop()
    {
        IsCanceling = true;
        _cancellationTokenSource?.Cancel();
    }

    private void ShowStatusMessage(string message, StatusLevel level)
    {
        StatusMessage = message;
        StatusMessageLevel = level;
        IsStatusMessageDisplayed = true;
    }

    private static string GetReferralErrorMessage(RDAPException ex, RDAPQuery query)
    {
        return ex.Kind switch
        {
            RDAPErrorKind.ReferralCanceled => Strings.RDAPReferralCanceled,
            RDAPErrorKind.InsecureReferral => string.Format(Strings.RDAPReferralInsecureX, ex.RequestUrl),
            RDAPErrorKind.PrivateAddress => string.Format(Strings.RDAPReferralPrivateAddressX, ex.RequestUrl),
            _ => string.Format(Strings.RDAPReferralFailedX, GetErrorMessage(ex, query))
        };
    }

    private static string GetErrorMessage(RDAPException ex, RDAPQuery query)
    {
        // Messages of .NET are not translated, so they are only logged.
        // Prefer the description sent by the server.
        var serverMessage = string.Join(" - ",
            new[] { ex.ErrorTitle, ex.ErrorDescription }.Where(x => !string.IsNullOrWhiteSpace(x)));

        if (string.IsNullOrEmpty(serverMessage))
            serverMessage = ex.Message;

        return ex.Kind switch
        {
            RDAPErrorKind.NoServer => string.Format(
                query.Type == RDAPQueryType.Entity ? Strings.RDAPNoServerForEntityX : Strings.RDAPNoServerForX,
                query.Value),
            RDAPErrorKind.BootstrapUnavailable => string.Format(Strings.RDAPBootstrapUnavailableX, ex.Message),
            RDAPErrorKind.NotFound => string.Format(Strings.RDAPNotFoundX, query.Value),
            RDAPErrorKind.BadRequest => string.Format(Strings.RDAPBadRequestX, serverMessage),
            RDAPErrorKind.RateLimited => ex.RetryAfter != null
                ? string.Format(Strings.RDAPRateLimitedTryAgainInXSeconds, Math.Ceiling(ex.RetryAfter.Value.TotalSeconds))
                : Strings.RDAPRateLimited,
            RDAPErrorKind.NotImplemented => Strings.RDAPNotImplemented,
            RDAPErrorKind.InsecureRedirect => string.Format(Strings.RDAPInsecureRedirectX, ex.Message),
            RDAPErrorKind.TooManyRedirects => Strings.RDAPTooManyRedirects,
            RDAPErrorKind.InvalidResponse => string.Format(Strings.RDAPInvalidResponseX, ex.RequestUrl),
            RDAPErrorKind.Network => string.Format(Strings.RDAPNetworkErrorX, ex.RequestUrl),
            // The timeout of the query (from the settings) is used for each request.
            RDAPErrorKind.Timeout => string.Format(Strings.RDAPTimeoutAfterXSeconds,
                SettingsManager.Current.RDAP_Timeout),
            _ => string.Format(Strings.RDAPHttpErrorX, serverMessage)
        };
    }

    public void OnClose()
    {
        // Prevent multiple calls
        if (_closed)
            return;

        _closed = true;

        // Stop the query
        if (IsRunning)
            Stop();

        ConfigurationManager.Current.RDAPTabCount--;
    }

    /// <summary>
    ///     Gets the content for the export. JSON contains the responses exactly as sent by the server(s), as an array
    ///     if the registrar referral was followed.
    /// </summary>
    private string GetExportContent(ExportFileType fileType)
    {
        if (fileType == ExportFileType.Json)
            return _result.Referral == null
                ? _result.RawJson
                : $"[{Environment.NewLine}{_result.RawJson},{Environment.NewLine}{_result.Referral.RawJson}{Environment.NewLine}]";

        List<string> header = [$"{Strings.Query}: {_result.Query.Value}", .. _resultWarnings];

        return string.Join(Environment.NewLine,
            [.. header, string.Empty, .. Results.Select(x => x.ToText())]);
    }

    private Task Export()
    {
        if (_result == null)
            return Task.CompletedTask;

        var window = DialogHelper.GetActiveWindow();

        var childWindow = new ExportChildWindow();

        var childWindowViewModel = new ExportViewModel(async instance =>
        {
            childWindow.IsOpen = false;

            try
            {
                ExportManager.Export(instance.FilePath, GetExportContent(instance.FileType));
            }
            catch (Exception ex)
            {
                Log.Error("Error while exporting data as " + instance.FileType, ex);

                await DialogHelper.ShowMessageAsync(window, Strings.Error,
                   Strings.AnErrorOccurredWhileExportingTheData + Environment.NewLine +
                   Environment.NewLine + ex.Message, ChildWindowIcon.Error);
            }

            SettingsManager.Current.RDAP_ExportFileType = instance.FileType;
            SettingsManager.Current.RDAP_ExportFilePath = instance.FilePath;
        }, _ =>
        {
            childWindow.IsOpen = false;
        }, [
            ExportFileType.Json, ExportFileType.Txt
        ], false, SettingsManager.Current.RDAP_ExportFileType, SettingsManager.Current.RDAP_ExportFilePath);

        childWindow.Title = Strings.Export;

        childWindow.DataContext = childWindowViewModel;

        return window.ShowChildWindowAsync(childWindow);
    }

    #endregion
}
