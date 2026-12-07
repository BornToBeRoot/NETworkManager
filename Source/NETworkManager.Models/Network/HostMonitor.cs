using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using log4net;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Checks a host continuously (Ping Monitor): one check of the <see cref="IHostMonitorProbe" />, then
///     <see cref="WaitTime" />, until it is canceled. Fully asynchronous - no thread is blocked while waiting for a
///     reply or between the checks, and a cancellation stops it right away.
/// </summary>
/// <remarks>
///     The events are raised on a thread pool thread.
/// </remarks>
public sealed class HostMonitor
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(HostMonitor));

    private readonly IHostMonitorProbe _probe;

    /// <summary>
    ///     Creates a new monitor for a host.
    /// </summary>
    /// <param name="ipAddress">IP address of the host, null if the probe connects by name (HTTP: the address it connected
    ///     to is reported by the probe).</param>
    /// <param name="hostname">Known hostname (e.g. typed by the user), null or empty to resolve the PTR record.</param>
    /// <param name="probe">Check of the host (e.g. <see cref="ICMPHostMonitorProbe" />).</param>
    public HostMonitor(IPAddress ipAddress, string hostname, IHostMonitorProbe probe)
    {
        IPAddress = ipAddress;
        Hostname = hostname;
        _probe = probe;
    }

    /// <summary>
    ///     IP address of the host.
    /// </summary>
    public IPAddress IPAddress { get; }

    /// <summary>
    ///     Hostname of the host (the known one, otherwise the PTR record once it is resolved).
    /// </summary>
    public string Hostname { get; private set; }

    /// <summary>
    ///     Time in milliseconds to wait between the checks. Default is 1000 ms.
    /// </summary>
    public int WaitTime { get; init; } = 1000;

    #region Events

    /// <summary>
    ///     Occurs after each check. A check that failed with an exception is reported with
    ///     <see cref="IPStatus.Unknown" /> and the message (<see cref="PingReceivedArgs.ErrorMessage" />).
    /// </summary>
    public event EventHandler<PingReceivedArgs> PingReceived;

    /// <summary>
    ///     Occurs when the PTR record of the host was resolved (only if no hostname was known).
    /// </summary>
    public event EventHandler<HostnameArgs> HostnameResolved;

    /// <summary>
    ///     Occurs when the monitor has stopped (canceled, or an unexpected error). Always the last event.
    /// </summary>
    public event EventHandler Stopped;

    /// <summary>
    ///     Message of the unexpected error that stopped the monitor, null if it was canceled (paused / closed). Set before
    ///     <see cref="Stopped" /> is raised.
    /// </summary>
    public string StopErrorMessage { get; private set; }

    #endregion

    /// <summary>
    ///     Starts the monitor in the background. It runs until the token is canceled.
    /// </summary>
    /// <param name="cancellationToken">Token to stop the monitor.</param>
    public void Start(CancellationToken cancellationToken)
    {
        // On the thread pool, not on the caller's (UI) thread. The token is deliberately not passed to Task.Run: a
        // token canceled before the task starts would skip RunAsync - and Stopped would never be raised.
        _ = Task.Run(() => RunAsync(cancellationToken), CancellationToken.None);
    }

    /// <summary>
    ///     Runs the monitor until the token is canceled. Never throws; <see cref="Stopped" /> is raised on every exit.
    /// </summary>
    /// <param name="cancellationToken">Token to stop the monitor.</param>
    /// <returns>Task that completes when the monitor has stopped.</returns>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (string.IsNullOrEmpty(Hostname) && IPAddress != null)
                await ResolveHostnameAsync().ConfigureAwait(false);

            while (!cancellationToken.IsCancellationRequested)
            {
                var timestamp = DateTime.Now;

                PingInfo pingInfo;
                string errorMessage = null;
                Exception error = null;

                try
                {
                    pingInfo = await _probe.ProbeAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    // E.g. a PingException while the network adapter / VPN is gone, a TLS error of an HTTP check:
                    // counted as lost, keep checking
                    pingInfo = new PingInfo(timestamp, IPAddress, IPStatus.Unknown);
                    errorMessage = GetErrorMessage(ex);
                    error = ex;
                }

                // One IP address instance for the whole history, with the hostname of the host. Without an IP address
                // (HTTP check), the address of the probe is kept (the one it connected to)
                if (IPAddress != null)
                    pingInfo.IPAddress = IPAddress;

                pingInfo.Hostname = Hostname;

                PingReceived?.Invoke(this, new PingReceivedArgs(pingInfo, errorMessage, error));

                await Task.Delay(WaitTime, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Canceled while waiting
        }
        catch (Exception ex)
        {
            Log.Error($"Host monitor of {LogName} stopped because of an unexpected error", ex);

            StopErrorMessage = ex.Message;
        }
        finally
        {
            // E.g. the HTTP client of the probe (a new probe is created on every start)
            try
            {
                _probe.Dispose();
            }
            catch (Exception ex)
            {
                Log.Warn($"Could not dispose the probe of the host monitor of {LogName}", ex);
            }

            Stopped?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    ///     Host in log messages: the IP address, the hostname without one (HTTP check).
    /// </summary>
    private string LogName => IPAddress?.ToString() ?? $"{Hostname} ({_probe.Name})";

    /// <summary>
    ///     Resolves the PTR record of the host. A failed lookup is ignored (the host is shown without hostname).
    /// </summary>
    private async Task ResolveHostnameAsync()
    {
        try
        {
            var dnsResult = await DNSClient.GetInstance().ResolvePtrAsync(IPAddress).ConfigureAwait(false);

            if (dnsResult.HasError)
                return;

            Hostname = dnsResult.Value;

            HostnameResolved?.Invoke(this, new HostnameArgs(Hostname));
        }
        catch (Exception ex)
        {
            Log.Warn($"Could not resolve the PTR record of {IPAddress}", ex);
        }
    }

    /// <summary>
    ///     Message of a failed check. The message of a <see cref="PingException" /> is generic ("An exception occurred
    ///     during a Ping request."), the inner exception has the reason. The innermost exception of an
    ///     <see cref="System.Net.Http.HttpRequestException" /> has the reason too (e.g. the certificate error instead of
    ///     "The SSL connection could not be established, see inner exception.").
    /// </summary>
    private static string GetErrorMessage(Exception ex)
    {
        return ex switch
        {
            PingException { InnerException: not null } => ex.InnerException.Message,
            System.Net.Http.HttpRequestException { InnerException: not null } => ex.GetBaseException().Message,
            _ => ex.Message
        };
    }
}
