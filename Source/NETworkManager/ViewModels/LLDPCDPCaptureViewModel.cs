using log4net;
using MahApps.Metro.Controls;
using NETworkManager.Controls;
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
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;

namespace NETworkManager.ViewModels;

/// <summary>
/// View model for the LLDP / CDP Capture view.
/// </summary>
public class LLDPCDPCaptureViewModel : ViewModelBase
{
    #region Variables
    private static readonly ILog Log = LogManager.GetLogger(typeof(LLDPCDPCaptureViewModel));

    /// <summary>
    /// Time a capture runs longer than selected, so a packet that is sent exactly every 30 or 60 seconds isn't missed.
    /// </summary>
    private static readonly TimeSpan AdditionalDuration = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Number of neighbors up to which the details are shown right away.
    /// </summary>
    private const int MaxExpandedResults = 3;

    /// <summary>
    /// Stops the running capture.
    /// </summary>
    private CancellationTokenSource _cancellationTokenSource;

    /// <summary>
    /// The running capture, see <see cref="OnClose" />.
    /// </summary>
    private Task<LLDPCDPCaptureResult> _captureTask;

    /// <summary>
    /// Indicates whether the view model is loading.
    /// </summary>
    private readonly bool _isLoading;

    /// <summary>
    /// The timer for the remaining time.
    /// </summary>
    private readonly DispatcherTimer _remainingTimer;

    /// <summary>
    /// The time since the capture was started.
    /// </summary>
    private readonly Stopwatch _captureStopwatch = new();

    /// <summary>
    /// Gets a value indicating whether a capture was started (the number of neighbors is shown).
    /// </summary>
    public bool IsCaptured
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
    /// Gets the time of the last capture.
    /// </summary>
    public DateTime? LastCaptureTime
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
    /// Gets the seconds since the capture was started (progress bar).
    /// </summary>
    public double SecondsElapsed
    {
        get;
        private set
        {
            if (value.Equals(field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets the duration of the running capture in seconds (progress bar).
    /// </summary>
    public double CaptureDuration
    {
        get;
        private set
        {
            if (value.Equals(field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Indicates if packets can be captured: requires administrator rights, except in the screenshot mode
    /// (<see cref="ScreenshotData" />), which shows sample data instead of a capture.
    /// </summary>
    public bool CanCapture => ConfigurationManager.Current.IsAdmin || ScreenshotData.IsEnabled;

    /// <summary>
    /// Gets the list of available discovery protocols.
    /// </summary>
    public List<LLDPCDPProtocol> Protocols
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = new();

    /// <summary>
    /// Gets or sets the selected discovery protocol.
    /// </summary>
    public LLDPCDPProtocol SelectedProtocol
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.LLDPCDPCapture_Protocol = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets the list of available durations.
    /// </summary>
    public List<int> Durations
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
    /// Gets or sets the selected duration.
    /// </summary>
    public int SelectedDuration
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.LLDPCDPCapture_Duration = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the capture is running.
    /// </summary>
    public bool IsCapturing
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
    /// Gets a value indicating whether the capture is being stopped.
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
    /// Gets the message for the remaining time.
    /// </summary>
    public string TimeRemainingMessage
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

    /// <summary>
    /// Gets a value indicating whether the capture worked, but no discovery package has been received.
    /// </summary>
    public bool IsNoPackageReceived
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
    /// Gets the neighbors that sent a packet.
    /// </summary>
    public ObservableRangeCollection<LLDPCDPPackageInfo> Results { get; } = [];

    /// <summary>
    /// Gets the sorted view of the neighbors.
    /// </summary>
    public ICollectionView ResultsView { get; }

    /// <summary>
    /// Gets or sets the selected neighbor.
    /// </summary>
    public LLDPCDPPackageInfo SelectedResult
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
    /// Gets or sets the selected neighbors.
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

    #endregion

    #region Constructor, LoadSettings

    /// <summary>
    /// Initializes a new instance of the <see cref="LLDPCDPCaptureViewModel"/> class.
    /// </summary>
    public LLDPCDPCaptureViewModel()
    {
        _isLoading = true;

        ResultsView = CollectionViewSource.GetDefaultView(Results);

        _remainingTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };

        _remainingTimer.Tick += (_, _) => UpdateTimeRemaining();

        LoadSettings();

        _isLoading = false;

        // Screenshot mode: result right away (like the dashboard)
        if (ScreenshotData.IsEnabled)
            ShowScreenshotData();
    }

    /// <summary>
    /// Loads the settings.
    /// </summary>
    private void LoadSettings()
    {
        Protocols = Enum.GetValues(typeof(LLDPCDPProtocol)).Cast<LLDPCDPProtocol>().OrderBy(x => x.ToString())
            .ToList();
        SelectedProtocol = Protocols.FirstOrDefault(x => x == SettingsManager.Current.LLDPCDPCapture_Protocol);
        Durations = new List<int> { 15, 30, 60, 90, 120 };
        SelectedDuration = Durations.Contains(SettingsManager.Current.LLDPCDPCapture_Duration)
            ? SettingsManager.Current.LLDPCDPCapture_Duration
            : GlobalStaticConfiguration.LLDPCDPCapture_Duration;
    }

    #endregion

    #region ICommands & Actions

    /// <summary>
    /// Gets the command to restart the application as administrator.
    /// </summary>
    public ICommand RestartAsAdminCommand => new RelayCommand(parameter => { _ = RestartAsAdminAction(); },
        _ => !DialogHelper.IsAnyDialogOpen());

    /// <summary>
    /// Action to restart the application as administrator.
    /// </summary>
    private async Task RestartAsAdminAction()
    {
        try
        {
            (Application.Current.MainWindow as MainWindow)?.RestartApplication(true);
        }
        catch (Exception ex)
        {
            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, ex.Message, ChildWindowIcon.Error);
        }
    }

    /// <summary>
    /// Gets the command to start or stop the capture.
    /// </summary>
    public ICommand CaptureCommand => new RelayCommand(_ => CaptureAction(), Capture_CanExecute);

    /// <summary>
    /// Gets the command to start the capture (F5, doesn't stop a running one).
    /// </summary>
    public ICommand StartCaptureCommand => new RelayCommand(_ => CaptureAction(), x => !IsCapturing && Capture_CanExecute(x));

    private bool Capture_CanExecute(object _) => !DialogHelper.IsAnyDialogOpen() && CanCapture && !IsCanceling;

    /// <summary>
    /// Action to start or stop the capture.
    /// </summary>
    private void CaptureAction()
    {
        if (IsCapturing)
            Stop();
        else if (ScreenshotData.IsEnabled)
            ShowScreenshotData();
        else
            _ = Capture();
    }

    /// <summary>
    /// Gets the command to expand the details of all neighbors.
    /// </summary>
    public ICommand ExpandAllCommand => new RelayCommand(_ => SetIsExpanded(true));

    /// <summary>
    /// Gets the command to collapse the details of all neighbors.
    /// </summary>
    public ICommand CollapseAllCommand => new RelayCommand(_ => SetIsExpanded(false));

    private void SetIsExpanded(bool isExpanded)
    {
        foreach (var result in Results)
            result.IsExpanded = isExpanded;
    }

    /// <summary>
    /// Gets the command to copy a value of all selected neighbors (one per line, in the order shown in the grid). The
    /// parameter is the name of the property.
    /// </summary>
    public ICommand CopySelectedResultsCommand => new RelayCommand(CopySelectedResultsAction);

    private void CopySelectedResultsAction(object parameter)
    {
        Func<LLDPCDPPackageInfo, string> selector = parameter switch
        {
            nameof(LLDPCDPPackageInfo.Device) => x => x.Device,
            nameof(LLDPCDPPackageInfo.Port) => x => x.Port,
            nameof(LLDPCDPPackageInfo.VLAN) => x => x.VLAN,
            nameof(LLDPCDPPackageInfo.IPAddress) => x => x.IPAddress,
            nameof(LLDPCDPPackageInfo.LocalConnection) => x => x.LocalConnection,
            nameof(LLDPCDPPackageInfo.DeviceDescription) => x => x.DeviceDescription,
            nameof(LLDPCDPPackageInfo.Model) => x => x.Model,
            nameof(LLDPCDPPackageInfo.Management) => x => x.Management,
            nameof(LLDPCDPPackageInfo.ChassisId) => x => x.ChassisId,
            nameof(LLDPCDPPackageInfo.PortDescription) => x => x.PortDescription,
            _ => null
        };

        if (selector == null)
            return;

        ClipboardHelper.SetClipboard(string.Join(Environment.NewLine,
            ResultsView.GetSelectedItemsInViewOrder<LLDPCDPPackageInfo>(SelectedResults).Select(selector)
                .Where(x => !string.IsNullOrEmpty(x)).Distinct()));
    }

    /// <summary>
    /// Gets the command to export the result.
    /// </summary>
    public ICommand ExportCommand => new RelayCommand(_ => { _ = ExportAction(); }, Export_CanExecute);

    private bool Export_CanExecute(object _) => !DialogHelper.IsAnyDialogOpen() && Results.Count > 0;

    /// <summary>
    /// Action to export the result.
    /// </summary>
    private Task ExportAction()
    {
        var childWindow = new ExportChildWindow();

        var childWindowViewModel = new ExportViewModel(async instance =>
        {
            childWindow.IsOpen = false;

            try
            {
                ExportManager.Export(instance.FilePath, instance.FileType,
                    ResultsView.GetItemsInViewOrder<LLDPCDPPackageInfo>(instance.ExportAll, SelectedResults));
            }
            catch (Exception ex)
            {
                Log.Error("Error while exporting data as " + instance.FileType, ex);

                await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error,
                   Strings.AnErrorOccurredWhileExportingTheData + Environment.NewLine +
                   Environment.NewLine + ex.Message, ChildWindowIcon.Error);
            }

            SettingsManager.Current.LLDPCDPCapture_ExportFileType = instance.FileType;
            SettingsManager.Current.LLDPCDPCapture_ExportFilePath = instance.FilePath;
        }, _ =>
        {
            childWindow.IsOpen = false;
        },
            [
                ExportFileType.Csv, ExportFileType.Xml, ExportFileType.Json
            ], SelectedResults.Count > 0, SettingsManager.Current.LLDPCDPCapture_ExportFileType,
            SettingsManager.Current.LLDPCDPCapture_ExportFilePath);

        childWindow.Title = Strings.Export;

        childWindow.DataContext = childWindowViewModel;

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    #endregion

    #region Methods

    /// <summary>
    /// Captures packets and shows the result.
    /// </summary>
    private async Task Capture()
    {
        var previousState = (IsCaptured, IsNoPackageReceived, LastCaptureTime);
        var previousResults = Results.ToList();

        IsCaptured = true;
        IsStatusMessageDisplayed = false;
        IsNoPackageReceived = false;
        Results.Clear();

        try
        {
            List<string> sessionsToRemove = [];

            var result = await RunCapture(sessionsToRemove);

            // Asked again if there is another one after the question
            while (result.OtherSessions.Count > 0)
            {
                if (!await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
                        Strings.CaptureSessionExists,
                        Strings.CaptureSessionExistsMessage + Environment.NewLine + Environment.NewLine +
                        string.Join(Environment.NewLine, result.OtherSessions),
                        ChildWindowIcon.Question, Strings.Capture))
                {
                    // Nothing was captured
                    Results.ReplaceAll(previousResults);
                    (IsCaptured, IsNoPackageReceived, LastCaptureTime) = previousState;

                    return;
                }

                sessionsToRemove.AddRange(result.OtherSessions);

                result = await RunCapture(sessionsToRemove);
            }

            LastCaptureTime = DateTime.Now;

            if (result.IsAdapterMissing)
            {
                SetStatusMessage(Strings.NoConnectedWiredNetworkAdapterFound, StatusLevel.Warning);
                return;
            }

            ShowResults(result.Packages);

            if (result.Warnings.Count > 0)
                SetStatusMessage(string.Join(Environment.NewLine, result.Warnings), StatusLevel.Warning);
            else if (_cancellationTokenSource.IsCancellationRequested)
                SetStatusMessage(Strings.CanceledByUserMessage, StatusLevel.None);
        }
        catch (Exception ex)
        {
            Log.Error("Error while capturing LLDP / CDP packets", ex);

            LastCaptureTime = DateTime.Now;
            SetStatusMessage(ex.Message, StatusLevel.Error);
        }
        finally
        {
            // Export: the commands are only updated on the next input otherwise
            CommandManager.InvalidateRequerySuggested();
        }
    }

    /// <summary>
    /// Shows the neighbors. The details are shown right away if there are only a few.
    /// </summary>
    private void ShowResults(IReadOnlyList<LLDPCDPPackageInfo> results)
    {
        Results.ReplaceAll(results);

        SetIsExpanded(results.Count <= MaxExpandedResults);

        IsNoPackageReceived = results.Count == 0;
    }

    /// <summary>
    /// Runs a capture and shows the remaining time meanwhile.
    /// </summary>
    /// <param name="sessionsToRemove">Capture sessions of other programs that can be removed.</param>
    private async Task<LLDPCDPCaptureResult> RunCapture(IReadOnlyCollection<string> sessionsToRemove)
    {
        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = new CancellationTokenSource();

        IsCapturing = true;

        CaptureDuration = (TimeSpan.FromSeconds(SelectedDuration) + AdditionalDuration).TotalSeconds;
        _captureStopwatch.Restart();
        UpdateTimeRemaining();
        _remainingTimer.Start();

        try
        {
            _captureTask = LLDPCDPCapture.CaptureAsync(TimeSpan.FromSeconds(CaptureDuration),
                SelectedProtocol, sessionsToRemove, _cancellationTokenSource.Token);

            return await _captureTask;
        }
        finally
        {
            _remainingTimer.Stop();

            IsCapturing = false;
            IsCanceling = false;

            // The commands are only updated on the next input otherwise
            CommandManager.InvalidateRequerySuggested();
        }
    }

    /// <summary>
    /// Stops the capture. The packets captured so far are shown.
    /// </summary>
    private void Stop()
    {
        IsCanceling = true;
        _cancellationTokenSource?.Cancel();
    }

    private void UpdateTimeRemaining()
    {
        SecondsElapsed = _captureStopwatch.Elapsed.TotalSeconds;

        TimeRemainingMessage = string.Format(Strings.XXSecondsRemainingDots,
            Math.Clamp((int)Math.Ceiling(CaptureDuration - SecondsElapsed), 0, SelectedDuration));
    }

    private void SetStatusMessage(string message, StatusLevel level)
    {
        StatusMessage = message;
        StatusMessageLevel = level;
        IsStatusMessageDisplayed = true;
    }

    /// <summary>
    ///     Screenshot mode (<c>--screenshot</c>): shows a sample packet instead of a capture (no PowerShell, no
    ///     progress).
    /// </summary>
    private void ShowScreenshotData()
    {
        IsCaptured = true;
        LastCaptureTime = DateTime.Now;

        ShowResults([ScreenshotData.CreateLLDPCDPPackage()]);
    }

    /// <summary>
    /// Called when the view becomes visible.
    /// </summary>
    public void OnViewVisible()
    {
    }

    /// <summary>
    /// Called when the view is hidden.
    /// </summary>
    public void OnViewHide()
    {
    }

    /// <summary>
    /// Called when the application is closed: stops a running capture and waits until its session is removed from
    /// Windows, otherwise it would continue.
    /// </summary>
    public void OnClose()
    {
        if (_captureTask is not { IsCompleted: false })
            return;

        Stop();

        try
        {
            // Doesn't need the UI thread
            if (!_captureTask.Wait(TimeSpan.FromSeconds(10)))
                Log.Warn("LLDP / CDP capture could not be stopped in time.");
        }
        catch (Exception ex)
        {
            Log.Error("Error while stopping the LLDP / CDP capture", ex);
        }
    }

    #endregion
}
