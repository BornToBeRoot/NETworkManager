using NETworkManager.Appearance;
using NETworkManager.Charts;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Network;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace NETworkManager.ViewModels;

/// <summary>
///     A hop in the hop list of the Traceroute: the hop of a trace or, in the continuous mode, its statistics, state and
///     a small chart of the round-trip times in the row (<see cref="LiveTimeChart" />, like the dashboard).
/// </summary>
public class TracerouteHopViewModel : ViewModelBase
{
    #region Variables

    private bool _isClosed;

    /// <summary>
    ///     Gets the hop (address, hostname, IP geolocation, times of a trace, statistics of the continuous mode).
    /// </summary>
    public TracerouteHopInfo Info { get; }

    /// <summary>
    ///     Gets whether the hop is pinged continuously (statistics and charts instead of the three times of a trace).
    /// </summary>
    public bool IsContinuous => Info.Statistics != null;

    /// <summary>
    ///     Gets the state of the hop in the continuous mode (loss, rate limited, ...), see
    ///     <see cref="TracerouteMonitorHelper.GetHopState" />.
    /// </summary>
    public TracerouteHopState State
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
    ///     Gets whether the hop has an IP geolocation (checked and found): not for a private address (e.g. the local
    ///     router), a hop without reply, an error or the rate limit of ip-api.com.
    /// </summary>
    public bool HasIPGeolocation => SettingsManager.Current.Traceroute_CheckIPApiIPGeolocation &&
                                    Info.IPGeolocationResult?.Info != null;

    /// <summary>
    ///     Gets whether the hop has details: the IP geolocation or, in the continuous mode, several addresses (load
    ///     balancing, a changed path - a single one is already in the row). Without, the hop can't be expanded (no empty
    ///     details).
    /// </summary>
    public bool HasDetails => HasIPGeolocation || Info.Statistics?.Addresses.Count > 1;

    /// <summary>
    ///     Gets or sets whether the details (IP geolocation, addresses) are shown.
    /// </summary>
    public bool IsExpanded
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsDetailsVisible));
        }
    }

    /// <summary>
    ///     Gets whether the details are shown (expanded and there are details).
    /// </summary>
    public bool IsDetailsVisible => IsExpanded && HasDetails;

    /// <summary>
    ///     Gets the chart of the round-trip times in the row (continuous mode, time range Traceroute_ChartTime when the
    ///     hop is added), <see langword="null" /> for a trace.
    /// </summary>
    public LiveTimeChart Sparkline { get; }

    /// <summary>
    ///     Gets the location of the hop: "continent › country" of the IP geolocation, "Local" for a private / local
    ///     address (not looked up), empty without a geolocation.
    /// </summary>
    public string LocationText
    {
        get
        {
            if (Info.IPGeolocationResult?.Info is { } info)
                return string.IsNullOrEmpty(info.Continent) ? info.Country : $"{info.Continent} › {info.Country}";

            return Info.IPAddress != null && !TracerouteHop.IsPublicAddress(Info.IPAddress) ? Strings.Local : string.Empty;
        }
    }

    /// <summary>
    ///     Gets the AS number of the IP geolocation (e.g. "AS15169"), <see langword="null" /> without one.
    /// </summary>
    public string ASN => TracerouteHop.GetASN(Info.IPGeolocationResult?.Info?.As);

    /// <summary>
    ///     Gets the hop for the "Open in" menu (with its AS number for RDAP), &lt;see langword="null" /&gt; for a timed out
    ///     hop.
    /// </summary>
    public OpenInTarget OpenInTarget => Info.IPAddress == null
        ? null
        : OpenInTarget.FromHost(Info.IPAddress.ToString()) with
        {
            Hostname = string.IsNullOrEmpty(Info.Hostname) ? null : Info.Hostname,
            ASN = ASN,
            Url = WebConsoleUrlHelper.CreateUrl(
                string.IsNullOrEmpty(Info.Hostname) ? Info.IPAddress.ToString() : Info.Hostname, 443)
        };

    #endregion

    #region Constructor

    /// <summary>
    ///     Creates a hop of the hop list.
    /// </summary>
    /// <param name="info">Hop of the trace or the continuous mode (with <see cref="TracerouteHopInfo.Statistics" />).</param>
    public TracerouteHopViewModel(TracerouteHopInfo info)
    {
        Info = info;

        // Hostname / IP geolocation arrive after the hop is shown
        Info.PropertyChanged += Info_PropertyChanged;

        if (IsContinuous)
        {
            Sparkline = new LiveTimeChart(Strings.Time,
                TimeSpan.FromSeconds(SettingsManager.Current.Traceroute_ChartTime));

            AppearanceManager.ThemeResourcesChanged += AppearanceManager_ThemeResourcesChanged;
        }

        IsExpanded = SettingsManager.Current.Traceroute_ExpandHopView;
    }

    #endregion

    #region Methods

    /// <summary>
    ///     Adds a ping of the continuous mode to the statistics (shown with <see cref="NotifyChanged" />) and the chart.
    ///     Called on the UI thread.
    /// </summary>
    /// <param name="probe">Result of the ping.</param>
    /// <param name="timestamp">Time of the ping.</param>
    /// <returns><see langword="true" /> if the ping was answered by an address not seen before for this hop.</returns>
    public bool AddSample(TracerouteProbe probe, DateTime timestamp)
    {
        var isNewAddress = Info.Statistics.Add(probe);

        // A second address: the hop has details
        if (isNewAddress && Info.Statistics.Addresses.Count == 2)
        {
            OnPropertyChanged(nameof(HasDetails));
            OnPropertyChanged(nameof(IsDetailsVisible));
        }

        // The time window of the chart is in UTC (see LiveTimeChart), a lost ping is a gap
        Sparkline.Add(timestamp.ToUniversalTime(), Ping.HasReply(probe.Status) ? probe.Time : null);

        return isNewAddress;
    }

    /// <summary>
    ///     Updates the statistics in the view and the state of the hop (once per UI update, not per ping).
    /// </summary>
    /// <param name="state">State of the hop.</param>
    public void NotifyChanged(TracerouteHopState state)
    {
        Info.Statistics?.NotifyChanged();
        State = state;
    }

    /// <summary>
    ///     Gets the values of the hop as one line separated by tabs (copy of the selected hops): hop, IP address,
    ///     hostname, the times of a trace or the statistics of the continuous mode, location and AS number.
    /// </summary>
    public string ToCopyText()
    {
        var values = new List<string> { $"{Info.Hop}", Info.IPAddress?.ToString() ?? "-/-", Info.Hostname ?? string.Empty };

        if (Info.Statistics is { } statistics)
        {
            values.AddRange([
                $"{statistics.PacketLoss} %", $"{statistics.Sent}", $"{statistics.Received}", statistics.LastText,
                statistics.AverageText, statistics.MinimumText, statistics.MaximumText, statistics.JitterText
            ]);
        }
        else
        {
            values.AddRange([
                Ping.TimeToString(Info.Status1, Info.Time1), Ping.TimeToString(Info.Status2, Info.Time2),
                Ping.TimeToString(Info.Status3, Info.Time3)
            ]);
        }

        if (SettingsManager.Current.Traceroute_CheckIPApiIPGeolocation)
            values.AddRange([LocationText, Info.IPGeolocationResult?.Info?.Isp ?? string.Empty, ASN ?? string.Empty]);

        return string.Join("\t", values);
    }

    private void Info_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(TracerouteHopInfo.IPAddress) or nameof(TracerouteHopInfo.IPGeolocationResult)))
            return;

        OnPropertyChanged(nameof(LocationText));
        OnPropertyChanged(nameof(ASN));

        // The IP geolocation arrives after the hop is shown (or the address changed)
        NotifyHasDetailsChanged();
    }

    /// <summary>
    ///     Updates whether the hop has details (the IP geolocation arrived or was turned on / off in the settings).
    /// </summary>
    public void NotifyHasDetailsChanged()
    {
        OnPropertyChanged(nameof(HasIPGeolocation));
        OnPropertyChanged(nameof(HasDetails));
        OnPropertyChanged(nameof(IsDetailsVisible));
    }

    /// <summary>
    ///     Colors of the chart for the new theme (the paints don't follow the theme).
    /// </summary>
    private void AppearanceManager_ThemeResourcesChanged(object sender, EventArgs e)
    {
        Sparkline?.ApplyColors();
    }

    /// <summary>
    ///     Detaches the hop from the theme and its info (the hop is removed from the list or the tab is
    ///     closed).
    /// </summary>
    public void Close()
    {
        if (_isClosed)
            return;

        _isClosed = true;

        Info.PropertyChanged -= Info_PropertyChanged;

        if (!IsContinuous)
            return;

        AppearanceManager.ThemeResourcesChanged -= AppearanceManager_ThemeResourcesChanged;
    }

    #endregion
}
