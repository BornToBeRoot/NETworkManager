using System;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using log4net;

namespace NETworkManager.Models.Network;

public class BandwidthMeter
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(BandwidthMeter));

    #region Constructor

    public BandwidthMeter(string id)
    {
        _id = id;
        _networkInterface = FindNetworkInterface(id);
    }

    #endregion

    #region Variables

    /// <summary>
    /// The default sample interval in milliseconds. Kept as a constant because the speed
    /// calculation and the consuming view model derive timing from it.
    /// </summary>
    public const double DefaultUpdateInterval = 1000;

    public double UpdateInterval
    {
        get;
        set
        {
            if (value == field)
                return;

            _timer?.Period = TimeSpan.FromMilliseconds(value);

            field = value;
        }
    } = DefaultUpdateInterval;

    public bool IsRunning => _timer != null;

    private PeriodicTimer _timer;
    private readonly string _id;
    private System.Net.NetworkInformation.NetworkInterface _networkInterface;
    private readonly Stopwatch _stopwatch = new();
    private long _previousBytesSent;
    private long _previousBytesReceived;
    private bool _canUpdate; // Collect initial data for correct calculation
    private bool _errorLogged;

    #endregion

    #region Public events

    public event EventHandler<BandwidthMeterSpeedArgs> UpdateSpeed;

    protected virtual void OnUpdateSpeed(BandwidthMeterSpeedArgs e)
    {
        UpdateSpeed?.Invoke(this, e);
    }

    #endregion

    #region Methods

    public void Start()
    {
        if (_timer != null)
            return;

        // Ticks on the thread that started the meter, like a DispatcherTimer: on the UI thread the view model can
        // update its bindings in the UpdateSpeed event
        _timer = new PeriodicTimer(TimeSpan.FromMilliseconds(UpdateInterval));

        _ = RunAsync(_timer);
    }

    private async Task RunAsync(PeriodicTimer timer)
    {
        // Ends when the timer is disposed (Stop); a tick that was already queued is skipped
        while (await timer.WaitForNextTickAsync() && timer == _timer)
        {
            // An error must not end the loop: the meter would stay running (IsRunning) and never update or
            // restart again. Skip the tick, seed the baseline again and log the error once until it works again.
            try
            {
                Update();

                _errorLogged = false;
            }
            catch (Exception ex)
            {
                _networkInterface = null;
                _canUpdate = false;

                if (_errorLogged)
                    continue;

                Log.Error("Error while updating the bandwidth meter.", ex);
                _errorLogged = true;
            }
        }
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;

        // Reset, so the next sample re-seeds the baseline (avoids a speed spike after a pause).
        _canUpdate = false;
    }

    private void Update()
    {
        // The interface may have been removed/disabled after this meter was created: look it up again (e.g. a
        // VPN or USB adapter that was added again with the same ID).
        _networkInterface ??= FindNetworkInterface(_id);

        if (_networkInterface == null)
            return;

        IPInterfaceStatistics stats;

        try
        {
            // IPStatistics covers both IPv4 and IPv6 traffic on the interface.
            stats = _networkInterface.GetIPStatistics();
        }
        catch (NetworkInformationException)
        {
            // Adapter going down or removed (the object is stale) - skip this tick and look it up again on the
            // next one. The baseline is seeded again, so there is no speed spike.
            _networkInterface = null;
            _canUpdate = false;

            return;
        }

        var totalBytesSent = stats.BytesSent;
        var totalBytesReceived = stats.BytesReceived;

        // First sample after start/resume: seed the baseline and start timing, no speed yet.
        if (!_canUpdate)
        {
            _previousBytesSent = totalBytesSent;
            _previousBytesReceived = totalBytesReceived;
            _stopwatch.Restart();
            _canUpdate = true;

            return;
        }

        var elapsedSeconds = _stopwatch.Elapsed.TotalSeconds;
        _stopwatch.Restart();

        // Clamp negative deltas: cumulative counters can reset/wrap (driver reset, disable/enable).
        var deltaSent = Math.Max(0, totalBytesSent - _previousBytesSent);
        var deltaReceived = Math.Max(0, totalBytesReceived - _previousBytesReceived);

        // Derive a true per-second rate from the measured elapsed time (robust against timer jitter).
        var byteSentSpeed = elapsedSeconds > 0 ? (long)(deltaSent / elapsedSeconds) : 0;
        var byteReceivedSpeed = elapsedSeconds > 0 ? (long)(deltaReceived / elapsedSeconds) : 0;

        _previousBytesSent = totalBytesSent;
        _previousBytesReceived = totalBytesReceived;

        OnUpdateSpeed(new BandwidthMeterSpeedArgs(DateTime.Now, totalBytesReceived, totalBytesSent,
            byteReceivedSpeed, byteSentSpeed));
    }

    private static System.Net.NetworkInformation.NetworkInterface FindNetworkInterface(string id)
    {
        return System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
            .FirstOrDefault(x => x.Id == id);
    }

    #endregion
}
