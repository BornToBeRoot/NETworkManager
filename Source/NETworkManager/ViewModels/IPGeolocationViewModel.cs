using log4net;
using MahApps.Metro.Controls;
using NETworkManager.Controls;
using NETworkManager.Dialogs;
using NETworkManager.Localization;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Export;
using NETworkManager.Models.IPApi;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;
using System;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;

namespace NETworkManager.ViewModels;

/// <summary>
/// View model for the IP geolocation view.
/// </summary>
public class IPGeolocationViewModel : ViewModelBase
{
    #region Variables

    private static readonly ILog Log = LogManager.GetLogger(typeof(IPGeolocationViewModel));

    private readonly Guid _tabId;
    private bool _firstLoad = true;
    private bool _closed;

    /// <summary>
    /// Gets or sets the host to query.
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
    /// Gets the collection view of host history.
    /// </summary>
    public ICollectionView HostHistoryView { get; }

    /// <summary>
    /// Gets or sets a value indicating whether the query is running.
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
    /// Gets or sets a value indicating whether the result is visible.
    /// </summary>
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

    /// <summary>
    /// Gets the IP geolocation result.
    /// </summary>
    public IPGeolocationInfo Result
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
    /// Initializes a new instance of the <see cref="IPGeolocationViewModel"/> class.
    /// </summary>
    /// <param name="tabId">The ID of the tab.</param>
    /// <param name="host">The host to query.</param>
    /// <param name="start">Starts it on the first load. If false, the input is only filled in.</param>
    public IPGeolocationViewModel(Guid tabId, string host, bool start = true)
    {
        _firstLoad = start;

        ConfigurationManager.Current.IPGeolocationTabCount++;

        _tabId = tabId;
        Host = host;

        // Set collection view
        HostHistoryView = CollectionViewSource.GetDefaultView(SettingsManager.Current.IPGeolocation_HostHistory);

        LoadSettings();
    }

    /// <summary>
    /// Called when the view is loaded.
    /// </summary>
    public void OnLoaded()
    {
        if (!_firstLoad)
            return;

        if (!string.IsNullOrEmpty(Host))
            _ = Query();

        _firstLoad = false;
    }

    /// <summary>
    /// Loads the settings.
    /// </summary>
    private void LoadSettings()
    {
    }

    #endregion

    #region ICommands & Actions

    /// <summary>
    /// Gets the command to start the query.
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
    /// Action to start the query.
    /// </summary>
    private void QueryAction()
    {
        _ = Query();
    }

    /// <summary>
    /// Gets the command to export the result.
    /// </summary>
    public ICommand ExportCommand => new RelayCommand(_ => ExportAction(), _ => !DialogHelper.IsAnyDialogOpen());

    /// <summary>
    /// Action to export the result.
    /// </summary>
    private void ExportAction()
    {
        _ = Export();
    }

    #endregion

    #region Methods

    /// <summary>
    /// Performs the IP geolocation query.
    /// </summary>
    private async Task Query()
    {
        IsStatusMessageDisplayed = false;
        IsResultVisible = false;
        IsRunning = true;

        Result = null;

        DragablzTabItem.SetTabHeader(_tabId, Host);

        try
        {
            var result = await IPGeolocationService.GetInstance().GetIPGeolocationAsync(Host);

            if (result.HasError)
            {
                Log.Error($"ip-api.com error: {result.ErrorMessage}, error code: {result.ErrorCode}");

                // Translated (the exception text of .NET is logged), like the IP geolocation widget of the dashboard
                StatusMessage = WebRequestErrorMessage.Get(IPGeolocationService.Host,
                    IPGeolocationService.RequestTimeout, result.Error);
                StatusMessageLevel = StatusLevel.Error;
                IsStatusMessageDisplayed = true;

                return;
            }

            if (result.RateLimitIsReached)
            {
                Log.Warn($"ip-api.com rate limit reached. Try again in {result.RateLimitRemainingTime} seconds.");

                StatusMessage =
                    $"ip-api.com {string.Format(Strings.RateLimitReachedTryAgainInXSeconds, result.RateLimitRemainingTime)}";
                StatusMessageLevel = StatusLevel.Warning;
                IsStatusMessageDisplayed = true;

                return;
            }

            // No geolocation for the query (HTTP 200, e.g. a private IP address): the reason instead of an empty result
            if (result.Info.HasFailed)
            {
                Log.Warn($"ip-api.com has no geolocation for {Host}: {result.Info.Message}");

                StatusMessage = string.Format(Strings.XXXHasNoIPGeolocationForXXXReasonXXX, IPGeolocationService.Host,
                    Host, result.Info.Message);
                StatusMessageLevel = StatusLevel.Warning;
                IsStatusMessageDisplayed = true;

                return;
            }

            Result = result.Info;
            IsResultVisible = true;

            ListHelper.Modify(SettingsManager.Current.IPGeolocation_HostHistory, Host,
                SettingsManager.Current.General_HistoryListEntries);
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            StatusMessageLevel = StatusLevel.Error;
            IsStatusMessageDisplayed = true;
        }
        finally
        {
            // Also after an error or the rate limit (early return), otherwise the tab stays busy
            IsRunning = false;
        }
    }

    /// <summary>
    /// Exports the result.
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
                ExportManager.Export(instance.FilePath, instance.FileType,
                    [Result]);
            }
            catch (Exception ex)
            {
                Log.Error("Error while exporting data as " + instance.FileType, ex);

                await DialogHelper.ShowMessageAsync(window, Strings.Error,
                   Strings.AnErrorOccurredWhileExportingTheData + Environment.NewLine +
                   Environment.NewLine + ex.Message, ChildWindowIcon.Error);
            }

            SettingsManager.Current.IPGeolocation_ExportFileType = instance.FileType;
            SettingsManager.Current.IPGeolocation_ExportFilePath = instance.FilePath;
        }, _ =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;
        }, [
                ExportFileType.Csv, ExportFileType.Xml, ExportFileType.Json
        ], false, SettingsManager.Current.IPGeolocation_ExportFileType,
        SettingsManager.Current.IPGeolocation_ExportFilePath);

        childWindow.Title = Strings.Export;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.Current.IsChildWindowOpen = true;

        return window.ShowChildWindowAsync(childWindow);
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

        ConfigurationManager.Current.IPGeolocationTabCount--;
    }

    #endregion
}