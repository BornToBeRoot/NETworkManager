using LiveChartsCore;
using LiveChartsCore.Drawing;
using LiveChartsCore.Kernel;
using LiveChartsCore.SkiaSharpView;
using log4net;
using MahApps.Metro.SimpleChildWindow;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Export;
using NETworkManager.Models.Network;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Ping = NETworkManager.Models.Network.Ping;

namespace NETworkManager.ViewModels;

/// <summary>
/// ViewModel for the Ping Monitor feature, representing a single monitored host.
/// </summary>
public class PingMonitorViewModel : ViewModelBase, IPingMonitorHostStatus
{
    #region Contructor, load settings

    /// <summary>
    /// Initializes a new instance of the <see cref="PingMonitorViewModel"/> class.
    /// </summary>
    /// <param name="hostId">The unique identifier for the host.</param>
    /// <param name="removeHostByGuid">Action to remove the host by its GUID.</param>
    /// <param name="host">Tuple containing the IP address and hostname.</param>
    /// <param name="group">The group name the host belongs to.</param>
    public PingMonitorViewModel(Guid hostId, Action<Guid> removeHostByGuid,
        (IPAddress ipAddress, string hostname) host, string group)
    {
        HostId = hostId;
        _removeHostByGuid = removeHostByGuid;

        Title = string.IsNullOrEmpty(host.hostname) ? host.ipAddress.ToString() : $"{host.hostname} # {host.ipAddress}";

        IPAddress = host.ipAddress;
        Hostname = host.hostname;
        Group = group;

        InitialTimeChart();

        ExpandHostView = SettingsManager.Current.PingMonitor_ExpandHostView;

        SettingsManager.Current.PropertyChanged += SettingsManager_PropertyChanged;
        AppearanceManager.ThemeResourcesChanged += AppearanceManager_ThemeResourcesChanged;
    }

    #endregion

    #region Variables
    private static readonly ILog Log = LogManager.GetLogger(typeof(PingMonitorViewModel));

    private CancellationTokenSource _cancellationTokenSource;
    private HostMonitor _hostMonitor;
    private int _maxPingValues;
    private int _sessionId;
    private bool _updatingAxisFromCode;

    public readonly Guid HostId;
    private readonly Action<Guid> _removeHostByGuid;

    private List<PingInfo> _pingInfoList = [];

    // Notification threshold tracking. The status transition (and notification) only fires once
    // the configured number of consecutive successes/failures is reached, to avoid noise from
    // flapping hosts. The initial state is established silently (no notification).
    private int _consecutiveSuccesses;
    private int _consecutiveFailures;
    private bool _initialStateEstablished;

    /// <summary>
    /// Gets the title of the monitor, typically "Hostname # IP".
    /// </summary>
    public string Title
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
    /// Gets the host display name used as the notification header: the hostname if available,
    /// otherwise the IP address as a fallback. Without a trailing dot (single-label name from DNS like
    /// "gateway." or a hostname entered with a dot).
    /// </summary>
    private string NotificationHostDisplay =>
        DNSClientHelper.SanitizeHostname(Hostname) is { Length: > 0 } hostname ? hostname : IPAddress.ToString();

    /// <summary>
    /// IP address in the line of a notification ("10.0.0.1 · Up"), null if the title already is the IP address.
    /// </summary>
    private string NotificationIPAddress =>
        NotificationHostDisplay == IPAddress.ToString() ? null : IPAddress.ToString();

    /// <summary>
    /// Gets the hostname of the monitored host.
    /// </summary>
    public string Hostname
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
    /// Gets the IP address of the monitored host.
    /// </summary>
    public IPAddress IPAddress
    {
        get;
        private init
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the group the monitored host belongs to.
    /// </summary>
    public string Group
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
    /// Gets or sets a value indicating whether the ping monitoring is currently running.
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
    /// Gets or sets a value indicating whether the host is reachable (responds to ping).
    /// </summary>
    public bool IsReachable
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
    /// Gets the time of the last status update.
    /// </summary>
    public DateTime StatusTime
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(StatusTimeToolTip));
        }
    }

    /// <summary>
    /// Gets the tooltip text for the connectivity icon, e.g. "Last status change: 14:32:05".
    /// </summary>
    public string StatusTimeToolTip => $"{Strings.StatusChange}: {StatusTime:HH:mm:ss}";

    /// <summary>
    /// Gets or sets the total number of ping packets transmitted.
    /// </summary>
    public int Transmitted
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
    /// Gets the total number of ping packets received.
    /// </summary>
    public int Received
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
    /// Gets or sets the total number of ping packets lost.
    /// </summary>
    public int Lost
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
    /// Gets or sets the percentage of packet loss.
    /// </summary>
    public double PacketLoss
    {
        get;
        set
        {
            if (Math.Abs(value - field) < 0.01)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the round-trip time in milliseconds of the last ping.
    /// </summary>
    public long TimeMs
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

    private ObservableCollection<LvlChartsDefaultInfo> _pingValues;

    /// <summary>
    /// Initializes the time chart configuration.
    /// </summary>
    private void InitialTimeChart()
    {
        _pingValues = [];

        var chartColor = ChartColors.Primary;

        Series =
        [
            new LineSeries<LvlChartsDefaultInfo>
            {
                Name = Strings.Time,
                Values = _pingValues,
                Mapping = (info, _) => double.IsNaN(info.Value)
                    ? Coordinate.Empty
                    : new((info.DateTime - _sessionStartTime).TotalSeconds, info.Value),
                GeometrySize = 0,
                LineSmoothness = 0.3,
                DataPadding = new LvcPoint(0, 0),
                Stroke = ChartColors.LineStroke(chartColor),
                Fill = ChartColors.AreaFill(chartColor)
            }
        ];

        PingXAxes =
        [
            new Axis
            {
                Labeler = value => DateTimeHelper.DateTimeToTimeString(
                    _sessionStartTime.AddSeconds(value)),
                TextSize = 10,
                Padding = new Padding(0, 4, 0, 0),
                LabelsPaint = ChartColors.LabelPaint(),
                SeparatorsPaint = ChartColors.SeparatorPaint(),
                MinStep = SettingsManager.Current.PingMonitor_ChartTime / 4.0,
                ForceStepToMin = true
            }
        ];

        PingYAxes =
        [
            new Axis
            {
                MinLimit = 0,
                MinStep = 25,
                ForceStepToMin = true,
                Labeler = value => $"{value} ms",
                TextSize = 11,
                Padding = new Padding(4, 0),
                LabelsPaint = ChartColors.LabelPaint(),
                SeparatorsPaint = ChartColors.SeparatorPaint()
            }
        ];

        PingXAxes[0].PropertyChanged += (_, args) =>
        {
            if (_updatingAxisFromCode)
                return;

            if (args.PropertyName is not (nameof(Axis.MinLimit) or nameof(Axis.MaxLimit)))
                return;

            IsLiveMode = false;

            var axis = PingXAxes[0];
            if (axis.MinLimit.HasValue && axis.MaxLimit.HasValue)
            {
                _updatingAxisFromCode = true;
                axis.MinStep = (axis.MaxLimit.Value - axis.MinLimit.Value) / 4.0;
                _updatingAxisFromCode = false;
            }
        };
    }

    /// <summary>
    /// Gets or sets the series collection for the chart.
    /// </summary>
    public ISeries[] Series { get; private set; }

    /// <summary>
    /// Gets the X-axes configuration for the ping time chart.
    /// </summary>
    public Axis[] PingXAxes { get; private set; }

    /// <summary>
    /// Gets the Y-axes configuration for the ping time chart.
    /// </summary>
    public Axis[] PingYAxes { get; private set; }

    /// <summary>
    /// Gets or sets a value indicating whether the chart is in live (auto-scrolling) mode.
    /// </summary>
    public bool IsLiveMode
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
    /// Gets the error message of the last ping, if it failed with an error (e.g. no network). Cleared by the next ping
    /// without an error.
    /// </summary>
    public string ErrorMessage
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
    /// Gets or sets a value indicating whether the error message is displayed (instead of the status icon).
    /// </summary>
    public bool IsErrorMessageDisplayed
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
    /// Gets or sets a value indicating whether the host view is expanded.
    /// </summary>
    public bool ExpandHostView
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

    #region ICommands & Actions

    /// <summary>
    /// Gets the command to start or stop the ping monitoring.
    /// </summary>
    public ICommand PingCommand => new RelayCommand(_ => PingAction());

    /// <summary>
    /// Action to start or stop the ping monitoring.
    /// </summary>
    private void PingAction()
    {
        if (IsRunning)
            Stop();
        else
            Start();
    }

    /// <summary>
    /// Gets the command to close the monitor and remove the host.
    /// </summary>
    public ICommand CloseCommand => new RelayCommand(_ => CloseAction());

    private void CloseAction()
    {
        _removeHostByGuid(HostId);
    }

    /// <summary>
    /// Gets the command to export the ping monitoring results of this host.
    /// </summary>
    public ICommand ExportCommand => new RelayCommand(_ => ExportAction());

    private void ExportAction()
    {
        _ = Export();
    }

    /// <summary>
    /// Gets the command to return the chart to live (auto-scrolling) mode.
    /// </summary>
    public ICommand GoLiveCommand => new RelayCommand(_ => GoLiveAction());

    private void GoLiveAction()
    {
        IsLiveMode = true;

        // Samples received while inspecting were not added to the chart, so rebuild the
        // rolling buffer from the most recent history to resume at the current time.
        var recent = _pingInfoList
            .Skip(Math.Max(0, _pingInfoList.Count - _maxPingValues))
            .Select(info => new LvlChartsDefaultInfo(
                info.Timestamp, info.Status == IPStatus.Success ? info.Time : double.NaN));

        _pingValues = new ObservableCollection<LvlChartsDefaultInfo>(recent);
        ((LineSeries<LvlChartsDefaultInfo>)Series[0]).Values = _pingValues;

        UpdateXAxisWindow(DateTime.Now);
        UpdateYAxis();
    }

    #endregion

    #region Methods

    /// <summary>
    /// Starts the ping monitoring.
    /// </summary>
    public void Start()
    {
        // The previous run must have ended (Stopped) - otherwise two loops would update this host
        if (IsRunning)
            return;

        IsErrorMessageDisplayed = false;
        ErrorMessage = null;
        IsRunning = true;
        IsLiveMode = true;

        _sessionId++;

        // Reset history
        _pingInfoList = [];

        // Reset the latest results
        StatusTime = DateTime.Now;
        Transmitted = 0;
        Received = 0;
        Lost = 0;
        PacketLoss = 0;

        // Reset notification threshold tracking so the initial state is re-established silently.
        // IsReachable is cleared too, so a prior run's state can't linger and show a stale (e.g.
        // green "up") icon during the first few pings before the new initial state is established.
        _consecutiveSuccesses = 0;
        _consecutiveFailures = 0;
        _initialStateEstablished = false;
        IsReachable = false;

        // Reset chart
        _sessionStartTime = DateTime.Now;
        ResetTimeChart();

        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = new CancellationTokenSource();

        UpdateMaxPingValues();

        var probe = new ICMPHostMonitorProbe(IPAddress, SettingsManager.Current.PingMonitor_Timeout,
            GlobalStaticConfiguration.LimitICMPBuffer(SettingsManager.Current.PingMonitor_Buffer),
            SettingsManager.Current.PingMonitor_TTL, SettingsManager.Current.PingMonitor_DontFragment);

        // The known hostname (typed, from DNS or resolved before) is kept, the PTR record is only resolved without one
        _hostMonitor = new HostMonitor(IPAddress, Hostname, probe)
        {
            WaitTime = SettingsManager.Current.PingMonitor_WaitTime
        };

        _hostMonitor.PingReceived += HostMonitor_PingReceived;
        _hostMonitor.HostnameResolved += HostMonitor_HostnameResolved;
        _hostMonitor.Stopped += HostMonitor_Stopped;

        _hostMonitor.Start(_cancellationTokenSource.Token);
    }

    /// <summary>
    /// Stops the ping monitoring.
    /// </summary>
    public void Stop()
    {
        if (!IsRunning)
            return;

        _cancellationTokenSource?.Cancel();
    }

    private DateTime _sessionStartTime;

    private void ResetTimeChart()
    {
        if (_pingValues == null)
            return;

        _pingValues.Clear();
        UpdateXAxisWindow(DateTime.Now);
    }

    private void UpdateXAxisWindow(DateTime now)
    {
        _updatingAxisFromCode = true;
        var axis = PingXAxes[0];
        var chartTime = SettingsManager.Current.PingMonitor_ChartTime;
        var elapsed = (now - _sessionStartTime).TotalSeconds;
        axis.MinStep = chartTime / 4.0;
        axis.MinLimit = elapsed - chartTime;
        axis.MaxLimit = elapsed;
        _updatingAxisFromCode = false;
    }

    /// <summary>
    /// Exports the ping monitoring results to a file.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public Task Export()
    {
        var childWindow = new ExportChildWindow();

        var childWindowViewModel = new ExportViewModel(async instance =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;

            try
            {
                // Copied on the UI thread (the history is updated there while pinging), exported in the background
                var results = _pingInfoList.ToList();

                await Task.Run(() => ExportManager.Export(instance.FilePath, instance.FileType, results));
            }
            catch (Exception ex)
            {
                Log.Error("Error while exporting data as " + instance.FileType, ex);

                await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error,
                   Strings.AnErrorOccurredWhileExportingTheData + Environment.NewLine +
                   Environment.NewLine + ex.Message, ChildWindowIcon.Error);
            }

            SettingsManager.Current.PingMonitor_ExportFileType = instance.FileType;
            SettingsManager.Current.PingMonitor_ExportFilePath = instance.FilePath;
        }, _ =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;
        }, [
            ExportFileType.Csv, ExportFileType.Xml, ExportFileType.Json
        ], false,
        SettingsManager.Current.PingMonitor_ExportFileType,
        SettingsManager.Current.PingMonitor_ExportFilePath);

        childWindow.Title = Strings.Export;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.Current.IsChildWindowOpen = true;

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    #endregion

    #region Events

    /// <summary>
    /// Handles the PingReceived event (thread pool thread): the ping is processed on the UI thread, where every state of
    /// this host is changed (statistics, status, history, chart), so nothing is changed concurrently.
    /// </summary>
    /// <param name="sender">The host monitor that sent the ping.</param>
    /// <param name="e">The <see cref="PingReceivedArgs"/> instance containing the event data.</param>
    private void HostMonitor_PingReceived(object sender, PingReceivedArgs e)
    {
        // Null exception may occur when the application is closing
        Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
        {
            // A late ping of a previous run (or of a closed host)
            if (!ReferenceEquals(sender, _hostMonitor))
                return;

            OnPingReceived(e);
        });
    }

    /// <summary>
    /// Updates statistics, status, history and the chart with a ping. Runs on the UI thread.
    /// </summary>
    /// <param name="e">The <see cref="PingReceivedArgs"/> instance containing the event data.</param>
    private void OnPingReceived(PingReceivedArgs e)
    {
        // Calculate statistics
        Transmitted++;

        LvlChartsDefaultInfo timeInfo;

        var successThreshold = SettingsManager.Current.PingMonitor_NotificationSuccessThreshold;
        var failureThreshold = SettingsManager.Current.PingMonitor_NotificationFailureThreshold;

        if (e.Args.Status == IPStatus.Success)
        {
            _consecutiveSuccesses++;
            _consecutiveFailures = 0;

            if (!_initialStateEstablished)
            {
                if (_consecutiveSuccesses >= successThreshold)
                {
                    _initialStateEstablished = true;
                    StatusTime = DateTime.Now;
                    IsReachable = true;
                    // No notification — this is the initial state being established.
                }
            }
            else if (!IsReachable && _consecutiveSuccesses >= successThreshold)
            {
                StatusTime = DateTime.Now;
                IsReachable = true;

                NotificationManager.Show(new NotificationInfo(ApplicationName.PingMonitor, NotificationStatus.Up,
                        NotificationHostDisplay, [new NotificationLine(NotificationIPAddress, Strings.Up, NotificationStatus.Up)],
                        SettingsManager.Current.PingMonitor_NotificationCloseTime),
                    SettingsManager.Current.PingMonitor_ShowNotificationPopup,
                    SettingsManager.Current.PingMonitor_NotificationSound);
            }

            Received++;

            timeInfo = new LvlChartsDefaultInfo(e.Args.Timestamp, e.Args.Time);
        }
        else
        {
            _consecutiveFailures++;
            _consecutiveSuccesses = 0;

            if (!_initialStateEstablished)
            {
                if (_consecutiveFailures >= failureThreshold)
                {
                    _initialStateEstablished = true;
                    StatusTime = DateTime.Now;
                    IsReachable = false;
                    // No notification or sound — initial state.
                }
            }
            else if (IsReachable && _consecutiveFailures >= failureThreshold)
            {
                StatusTime = DateTime.Now;
                IsReachable = false;

                NotificationManager.Show(new NotificationInfo(ApplicationName.PingMonitor, NotificationStatus.Down,
                        NotificationHostDisplay, [new NotificationLine(NotificationIPAddress, Strings.Down, NotificationStatus.Down)],
                        SettingsManager.Current.PingMonitor_NotificationCloseTime),
                    SettingsManager.Current.PingMonitor_ShowNotificationPopup,
                    SettingsManager.Current.PingMonitor_NotificationSound);
            }

            Lost++;

            timeInfo = new LvlChartsDefaultInfo(e.Args.Timestamp, double.NaN);
        }

        PacketLoss = Math.Round((double)Lost / Transmitted * 100, 2);
        TimeMs = e.Args.Time;

        // A ping that failed with an error (e.g. no network) is counted as lost, the host keeps being pinged. The error
        // is shown (status icon tooltip) until a ping works again.
        ErrorMessage = e.ErrorMessage;
        IsErrorMessageDisplayed = e.ErrorMessage != null;

        // Add to history, limited by age (PingMonitor_HistoryHours)
        _pingInfoList.Add(e.Args);
        PingMonitorHistory.Trim(_pingInfoList, DateTime.Now,
            TimeSpan.FromHours(SettingsManager.Current.PingMonitor_HistoryHours));

        // While the user is inspecting the chart (zoomed/panned, i.e. not live), keep
        // the chart frozen: ignore new samples here so the view does not move and the
        // buffer does not grow. The sample is still recorded in the history above and
        // becomes visible again when the user returns to live mode (see GoLiveAction).
        if (!IsLiveMode)
            return;

        _pingValues.Add(timeInfo);
        if (_pingValues.Count > _maxPingValues)
            _pingValues.RemoveAt(0);

        UpdateXAxisWindow(timeInfo.DateTime);
        UpdateYAxis();
    }

    /// <summary>
    /// Handles the Stopped event of the host monitor (paused, closed or an unexpected error).
    /// </summary>
    /// <param name="sender">The host monitor that stopped.</param>
    /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
    private void HostMonitor_Stopped(object sender, EventArgs e)
    {
        // After the pings of this run (same priority, processed in order)
        Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
        {
            if (!ReferenceEquals(sender, _hostMonitor))
                return;

            IsRunning = false;
        });
    }

    /// <summary>
    /// Handles the HostnameResolved event (only raised without a known hostname). Updates the hostname and title.
    /// </summary>
    /// <param name="sender">The host monitor that resolved the hostname.</param>
    /// <param name="e">The <see cref="HostnameArgs"/> instance containing the event data.</param>
    private void HostMonitor_HostnameResolved(object sender, HostnameArgs e)
    {
        Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
        {
            if (!ReferenceEquals(sender, _hostMonitor))
                return;

            Title = $"{DNSClientHelper.SanitizeHostname(e.Hostname)} # {IPAddress}";
            Hostname = e.Hostname;
        });
    }

    /// <summary>
    /// Unsubscribes from global settings and theme changes. Must be called when the host is removed,
    /// so this transient view model is not kept alive by the long-lived settings singleton.
    /// </summary>
    public void Cleanup()
    {
        SettingsManager.Current.PropertyChanged -= SettingsManager_PropertyChanged;
        AppearanceManager.ThemeResourcesChanged -= AppearanceManager_ThemeResourcesChanged;
    }

    /// <summary>
    /// Colors of the chart for the new theme (the paints don't follow the theme).
    /// </summary>
    private void AppearanceManager_ThemeResourcesChanged(object sender, EventArgs e)
    {
        var chartColor = ChartColors.Primary;

        if (Series[0] is LineSeries<LvlChartsDefaultInfo> series)
        {
            series.Stroke = ChartColors.LineStroke(chartColor);
            series.Fill = ChartColors.AreaFill(chartColor);
        }

        ChartColors.ApplyAxisColors(PingXAxes[0]);
        ChartColors.ApplyAxisColors(PingYAxes[0]);
    }

    private void SettingsManager_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(SettingsInfo.PingMonitor_ChartTime):
                UpdateMaxPingValues();
                if (IsRunning && IsLiveMode)
                    UpdateXAxisWindow(DateTime.Now);
                break;
            case nameof(SettingsInfo.PingMonitor_WaitTime):
                UpdateMaxPingValues();
                break;
        }
    }

    /// <summary>
    /// Extra share of samples kept beyond the visible window so the chart has a little
    /// off-screen history (smoother left edge while live + minor pan-back headroom).
    /// </summary>
    private const double PingValuesHeadroom = 1.1;

    private void UpdateMaxPingValues()
    {
        var visibleValues = (double)SettingsManager.Current.PingMonitor_ChartTime * 1000 /
                            SettingsManager.Current.PingMonitor_WaitTime;

        _maxPingValues = (int)Math.Ceiling(visibleValues * PingValuesHeadroom);
    }

    /// <summary>
    /// Rescales the Y axis to the current values. The step is derived from a 20% padded
    /// max and MaxLimit is set to step * 3, so the 4th label lands exactly on MaxLimit and
    /// is never cut off by rounding.
    /// </summary>
    private void UpdateYAxis()
    {
        var maxVal = _pingValues.Where(p => !double.IsNaN(p.Value)).Select(p => p.Value).DefaultIfEmpty(0).Max();
        if (!(maxVal > 0))
            return;

        var yAxis = PingYAxes[0];
        var step = Math.Ceiling(maxVal * 1.2 / 3.0);
        yAxis.MinStep = step;
        yAxis.MaxLimit = step * 3;
    }

    #endregion
}
