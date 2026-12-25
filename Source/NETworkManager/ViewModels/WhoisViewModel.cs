using log4net;
using MahApps.Metro.Controls;
using NETworkManager.Controls;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Export;
using NETworkManager.Models.Network;
using NETworkManager.Navigation;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;

namespace NETworkManager.ViewModels;

public class WhoisViewModel : ViewModelBase
{
    #region Variables
    private static readonly ILog Log = LogManager.GetLogger(typeof(WhoisViewModel));

    private readonly Guid _tabId;
    private bool _firstLoad = true;
    private bool _closed;
    private CancellationTokenSource _cancellationTokenSource;
    private string _rdapQuery;

    public string Domain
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

    public ICollectionView WebsiteUriHistoryView { get; }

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
    ///     Time of the last query, shown in the header of the result.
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

    public string Result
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
    ///     Domain of the result (e.g. the registered domain of a subdomain).
    /// </summary>
    public string ResultDomain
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
    ///     Whois server that sent the result.
    /// </summary>
    public string ResultServer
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
    ///     Offer to open the domain in RDAP, if there is no Whois server for it or the server can't be queried.
    /// </summary>
    public bool IsOpenInRDAPVisible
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

    #endregion

    #region Contructor, load settings

    public WhoisViewModel(Guid tabId, string domain, bool start = true)
    {
        _firstLoad = start;

        ConfigurationManager.Current.WhoisTabCount++;

        _tabId = tabId;
        Domain = domain;

        // Set collection view
        WebsiteUriHistoryView = CollectionViewSource.GetDefaultView(SettingsManager.Current.Whois_DomainHistory);
    }

    public void OnLoaded()
    {
        if (!_firstLoad)
            return;

        if (!string.IsNullOrEmpty(Domain))
            _ = Query();

        _firstLoad = false;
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
            _ = Query();
    }

    public ICommand OpenInRDAPCommand => new RelayCommand(_ => OpenInRDAPAction());

    private void OpenInRDAPAction()
    {
        NavigationManager.Open(new ApplicationRequest(ApplicationName.RDAP) { Target = _rdapQuery });
    }

    public ICommand ExportCommand => new RelayCommand(_ => ExportAction(), _ => Export_CanExecute());

    private bool Export_CanExecute()
    {
        return !DialogHelper.IsAnyDialogOpen() && !string.IsNullOrEmpty(Result);
    }

    private void ExportAction()
    {
        _ = Export();
    }

    #endregion

    #region Methods

    private async Task Query()
    {
        IsStatusMessageDisplayed = false;
        IsOpenInRDAPVisible = false;
        IsResultVisible = false;
        IsRunning = true;

        Result = null;

        DragablzTabItem.SetTabHeader(_tabId, Domain);

        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = new CancellationTokenSource();

        string whoisServer = null;

        try
        {
            var input = Whois.NormalizeDomain(Domain);

            // A subdomain (e.g. a hostname) is queried as its registered domain.
            var domain = Whois.GetQueryDomain(input);
            _rdapQuery = domain;

            whoisServer = Whois.GetWhoisServer(domain);

            if (string.IsNullOrEmpty(whoisServer))
            {
                ShowStatusMessage(string.Format(Strings.WhoisServerNotFoundForTheDomain, domain), StatusLevel.Error);
                IsOpenInRDAPVisible = true;

                return;
            }

            List<string> messages = [];

            var result = await QueryServer(domain, whoisServer);

            // An empty response doesn't mean that the domain is not registered (e.g. too many queries).
            if (result.IsComplete && !string.IsNullOrWhiteSpace(result.Text) &&
                Whois.GetFallbackDomain(domain, result.Text) is { } fallbackDomain)
            {
                try
                {
                    var fallbackResult = await QueryServer(fallbackDomain, whoisServer);

                    // Otherwise keep the first response (e.g. too many queries, or the second level is shared and
                    // can't be registered itself).
                    if (Whois.HasRecord(fallbackDomain, fallbackResult.Text))
                    {
                        result = fallbackResult;
                        domain = fallbackDomain;
                    }
                    else if (string.IsNullOrWhiteSpace(fallbackResult.Text))
                    {
                        messages.Add($"{fallbackDomain}: {string.Format(Strings.WhoisEmptyResponseX, whoisServer)}");
                    }
                }
                catch (OperationCanceledException)
                {
                    messages.Add(Strings.CanceledByUserMessage);
                }
                catch (Exception ex)
                {
                    // Keep the first response.
                    Log.Warn($"Whois query for {fallbackDomain} at {whoisServer} failed.", ex);
                    messages.Add($"{fallbackDomain}: {GetErrorMessage(ex, whoisServer)}");
                }
            }

            if (string.IsNullOrWhiteSpace(result.Text))
            {
                ShowStatusMessage(string.Format(Strings.WhoisEmptyResponseX, whoisServer), StatusLevel.Error);
                IsOpenInRDAPVisible = true;

                return;
            }

            Result = result.Text;
            ResultDomain = domain;
            ResultServer = whoisServer;
            IsResultVisible = true;

            if (domain != input)
                messages.Add(string.Format(Strings.XWasQueriedAsY, input, domain));

            if (!result.IsComplete)
                messages.Add(Strings.WhoisResponseMayBeIncomplete);

            if (messages.Count > 0)
                ShowStatusMessage(string.Join(Environment.NewLine, messages), StatusLevel.Warning);

            ListHelper.Modify(SettingsManager.Current.Whois_DomainHistory, Domain,
                SettingsManager.Current.General_HistoryListEntries);
        }
        catch (OperationCanceledException)
        {
            ShowStatusMessage(Strings.CanceledByUserMessage, StatusLevel.None);
        }
        catch (Exception ex) when (ex is TimeoutException or SocketException or IOException && whoisServer != null)
        {
            Log.Warn($"Whois query at {whoisServer} failed.", ex);
            ShowStatusMessage(GetErrorMessage(ex, whoisServer), StatusLevel.Error);
            IsOpenInRDAPVisible = true;
        }
        catch (Exception ex)
        {
            Log.Error("Error while querying Whois.", ex);
            ShowStatusMessage(ex.Message, StatusLevel.Error);
        }
        finally
        {
            LastQueryTime = DateTime.Now;
            IsRunning = false;
            IsCanceling = false;
        }
    }

    private Task<(string Text, bool IsComplete)> QueryServer(string domain, string whoisServer)
    {
        return Whois.QueryAsync(domain, whoisServer, TimeSpan.FromSeconds(SettingsManager.Current.Whois_Timeout),
            _cancellationTokenSource.Token);
    }

    private static string GetErrorMessage(Exception ex, string whoisServer)
    {
        // Messages of .NET are not translated, so they are only logged.
        return ex switch
        {
            TimeoutException => string.Format(Strings.WhoisTimeoutAfterXSeconds, whoisServer,
                SettingsManager.Current.Whois_Timeout),
            SocketException or IOException => string.Format(Strings.WhoisNetworkErrorX, whoisServer),
            _ => ex.Message
        };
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

    public void OnClose()
    {
        // Prevent multiple calls
        if (_closed)
            return;

        _closed = true;

        // Stop the query
        if (IsRunning)
            Stop();

        ConfigurationManager.Current.WhoisTabCount--;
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
                ExportManager.Export(instance.FilePath, Result);
            }
            catch (Exception ex)
            {
                Log.Error("Error while exporting data as " + instance.FileType, ex);

                await DialogHelper.ShowMessageAsync(window, Strings.Error,
                   Strings.AnErrorOccurredWhileExportingTheData + Environment.NewLine +
                   Environment.NewLine + ex.Message, ChildWindowIcon.Error);
            }

            SettingsManager.Current.Whois_ExportFileType = instance.FileType;
            SettingsManager.Current.Whois_ExportFilePath = instance.FilePath;
        }, _ =>
        {
            childWindow.IsOpen = false;
        }, [
            ExportFileType.Txt
        ], false, SettingsManager.Current.Whois_ExportFileType, SettingsManager.Current.Whois_ExportFilePath);

        childWindow.Title = Strings.Export;

        childWindow.DataContext = childWindowViewModel;

        return window.ShowChildWindowAsync(childWindow);
    }

    #endregion
}