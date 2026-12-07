using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Models.IPApi;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

public sealed class Traceroute
{
    #region Variables

    private readonly TracerouteOptions _options;

    // Data sent with the ping, created once (see TracerouteOptions.BufferSize)
    private readonly byte[] _buffer;

    #endregion

    #region Constructor

    public Traceroute(TracerouteOptions options)
    {
        _options = options;
        _buffer = new byte[options.BufferSize];
    }

    #endregion

    #region Methods

    public void TraceAsync(IPAddress ipAddress, CancellationToken cancellationToken)
    {
        Task.Run(async () =>
        {
            try
            {
                for (var i = 1; i < _options.MaximumHops + 1; i++)
                {
                    var tasks = new List<Task<TracerouteProbe>>();

                    // Send 3 pings
                    for (var y = 0; y < 3; y++)
                    {
                        var i1 = i;

                        tasks.Add(Task.Run(() =>
                        {
                            var stopwatch = new Stopwatch();

                            PingReply pingReply;

                            using (var ping = new System.Net.NetworkInformation.Ping())
                            {
                                stopwatch.Start();

                                pingReply = ping.Send(ipAddress, _options.Timeout, _buffer,
                                    new PingOptions { Ttl = i1, DontFragment = _options.DontFragment });

                                stopwatch.Stop();
                            }

                            return new TracerouteProbe(pingReply.Status, pingReply.Address,
                                stopwatch.ElapsedMilliseconds);
                        }, cancellationToken));
                    }

                    try
                    {
                        Task.WaitAll(tasks.ToArray());
                    }
                    catch (AggregateException ex)
                    {
                        // Remove duplicate messages
                        OnTraceError(new TracerouteErrorArgs(string.Join(", ",
                            ex.Flatten().InnerExceptions.Select(s => s.Message).Distinct())));
                        return;
                    }

                    var probes = tasks.Select(task => task.Result).ToArray();

                    var ipAddressHop = TracerouteHop.GetAddress(probes);

                    // Resolve Hostname
                    var hostname = string.Empty;

                    if (_options.ResolveHostname && ipAddressHop != null)
                    {
                        var dnsResult = await DNSClient.GetInstance().ResolvePtrAsync(ipAddressHop);

                        if (!dnsResult.HasError)
                            hostname = dnsResult.Value;
                    }

                    IPGeolocationResult ipGeolocationResult = null;

                    // Get IP geolocation info
                    if (_options.CheckIPApiIPGeolocation && ipAddressHop != null &&
                        !IPAddressHelper.IsPrivateIPAddress(ipAddressHop))
                        ipGeolocationResult =
                            await IPGeolocationService.GetInstance().GetIPGeolocationAsync($"{ipAddressHop}");

                    OnHopReceived(new TracerouteHopReceivedArgs(new TracerouteHopInfo(i,
                        probes[0].Status, probes[0].Time,
                        probes[1].Status, probes[1].Time,
                        probes[2].Status, probes[2].Time,
                        ipAddressHop, hostname, ipGeolocationResult ?? new IPGeolocationResult())));

                    // Check if finished
                    if (TracerouteHop.IsDestinationReached(ipAddressHop, ipAddress))
                    {
                        OnTraceComplete();
                        return;
                    }

                    // Check for cancel
                    if (!cancellationToken.IsCancellationRequested)
                        continue;

                    OnUserHasCanceled();
                    return;
                }

                // Max hops reached...
                OnMaximumHopsReached(new MaximumHopsReachedArgs(_options.MaximumHops));
            }
            catch (Exception ex)
            {
                OnTraceError(new TracerouteErrorArgs(ex.Message));
            }
        }, cancellationToken);
    }

    #endregion

    #region Events

    public event EventHandler<TracerouteHopReceivedArgs> HopReceived;

    private void OnHopReceived(TracerouteHopReceivedArgs e)
    {
        HopReceived?.Invoke(this, e);
    }

    public event EventHandler TraceComplete;

    private void OnTraceComplete()
    {
        TraceComplete?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler<MaximumHopsReachedArgs> MaximumHopsReached;

    private void OnMaximumHopsReached(MaximumHopsReachedArgs e)
    {
        MaximumHopsReached?.Invoke(this, e);
    }

    public event EventHandler<TracerouteErrorArgs> TraceError;

    private void OnTraceError(TracerouteErrorArgs e)
    {
        TraceError?.Invoke(this, e);
    }

    public event EventHandler UserHasCanceled;

    private void OnUserHasCanceled()
    {
        UserHasCanceled?.Invoke(this, EventArgs.Empty);
    }

    #endregion
}