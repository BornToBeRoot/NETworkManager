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
                    // Send 3 pings at the same time
                    TracerouteProbe[] probes;

                    try
                    {
                        probes = await Task.WhenAll(ProbeAsync(ipAddress, i), ProbeAsync(ipAddress, i),
                            ProbeAsync(ipAddress, i)).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        OnTraceError(new TracerouteErrorArgs(ex.Message));
                        return;
                    }

                    var ipAddressHop = TracerouteHop.GetAddress(probes);

                    // Resolve Hostname
                    var hostname = string.Empty;

                    if (_options.ResolveHostname && ipAddressHop != null)
                    {
                        var dnsResult = await DNSClient.GetInstance().ResolvePtrAsync(ipAddressHop).ConfigureAwait(false);

                        if (!dnsResult.HasError)
                            hostname = dnsResult.Value;
                    }

                    IPGeolocationResult ipGeolocationResult = null;

                    // Get IP geolocation info
                    if (_options.CheckIPApiIPGeolocation && ipAddressHop != null &&
                        !IPAddressHelper.IsPrivateIPAddress(ipAddressHop))
                        ipGeolocationResult = await IPGeolocationService.GetInstance()
                            .GetIPGeolocationAsync($"{ipAddressHop}").ConfigureAwait(false);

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

    /// <summary>
    ///     Sends one ICMP echo request with the TTL of the hop.
    /// </summary>
    /// <param name="ipAddress">IP address of the destination.</param>
    /// <param name="ttl">TTL (hop) of the echo request.</param>
    /// <returns>Status, address and time of the reply.</returns>
    private async Task<TracerouteProbe> ProbeAsync(IPAddress ipAddress, int ttl)
    {
        using var ping = new System.Net.NetworkInformation.Ping();

        // The time is measured: the round-trip time of the reply is 0 for "TTL expired"
        var stopwatch = Stopwatch.StartNew();

        var pingReply = await ping.SendPingAsync(ipAddress, TimeSpan.FromMilliseconds(_options.Timeout), _buffer,
            new PingOptions { Ttl = ttl, DontFragment = _options.DontFragment }).ConfigureAwait(false);

        stopwatch.Stop();

        return new TracerouteProbe(pingReply.Status, pingReply.Address, stopwatch.ElapsedMilliseconds);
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