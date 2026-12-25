using System;
using System.Net;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>A discovered DNS-SD instance. Updated on the UI thread from independent cache snapshots.</summary>
public sealed class MDNSServiceInfo : PropertyChangedBase
{
    public string FullName { get; init; }
    public string Name { get; init; }
    public string ServiceType { get; init; }
    public string NetworkInterface { get; init; }
    public string Hostname { get; private set; }
    public ushort? Port { get; private set; }
    public ushort? Priority { get; private set; }
    public ushort? Weight { get; private set; }
    public string Addresses { get; private set; }
    public string TXTRecords { get; private set; }
    public uint TTL { get; private set; }

    /// <summary>
    ///     Gets or sets whether the details of the service are shown in the list (state of the view, not changed by
    ///     <see cref="UpdateFrom" />).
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
        }
    }

    public MDNSServiceInfo(string fullName, string name, string serviceType, string networkInterface,
        string hostname, ushort? port, ushort? priority, ushort? weight, string addresses, string txtRecords, uint ttl)
    {
        FullName = fullName;
        Name = name;
        ServiceType = serviceType;
        NetworkInterface = networkInterface;
        Hostname = hostname;
        Port = port;
        Priority = priority;
        Weight = weight;
        Addresses = addresses;
        TXTRecords = txtRecords;
        TTL = ttl;
    }

    /// <summary>
    ///     First address (IPv4 first, see <see cref="MDNSServiceCache.GetServices" />), null if there is none.
    /// </summary>
    private string FirstAddress => string.IsNullOrEmpty(Addresses) ? null : Addresses.Split("; ")[0];

    /// <summary>
    ///     Host for the "Open in" menu: the IP address (IPv4 first), not the hostname - ".local" names may not be
    ///     resolvable via DNS in the other tool. The port only of a TCP service (Port Scanner), the URL (Web Console)
    ///     only of a web service. Null without an address.
    /// </summary>
    public OpenInTarget OpenInTarget
    {
        get
        {
            if (FirstAddress == null)
                return null;

            var port = Port is > 0 && ServiceType.EndsWith("._tcp.local.", StringComparison.Ordinal) ? Port : null;

            var scheme = ServiceType switch
            {
                "_http._tcp.local." => "http",
                "_https._tcp.local." => "https",
                _ => null
            };

            return new OpenInTarget
            {
                IPAddress = FirstAddress,
                Port = port,
                Url = port == null || scheme == null
                    ? null
                    : WebConsoleUrlHelper.CreateUrl(FirstAddress, port.Value, scheme)
            };
        }
    }

    /// <summary>
    ///     Compares two services by their first address (by value, not as text), e.g. to sort them. Services without an
    ///     address are first.
    /// </summary>
    public static int CompareAddresses(MDNSServiceInfo x, MDNSServiceInfo y)
    {
        var hasXAddress = IPAddress.TryParse(x.FirstAddress, out var xAddress);
        var hasYAddress = IPAddress.TryParse(y.FirstAddress, out var yAddress);

        return hasXAddress && hasYAddress
            ? IPAddressHelper.CompareIPAddresses(xAddress, yAddress)
            : hasXAddress.CompareTo(hasYAddress);
    }

    /// <summary>
    ///     Takes the values of a newer snapshot. Only changed properties are raised: live filtering re-filters a row
    ///     only for its filtered properties (not every second for the TTL countdown).
    /// </summary>
    public void UpdateFrom(MDNSServiceInfo value)
    {
        if (Hostname != value.Hostname) { Hostname = value.Hostname; OnPropertyChanged(nameof(Hostname)); }
        if (Port != value.Port) { Port = value.Port; OnPropertyChanged(nameof(Port)); }
        if (Priority != value.Priority) { Priority = value.Priority; OnPropertyChanged(nameof(Priority)); }
        if (Weight != value.Weight) { Weight = value.Weight; OnPropertyChanged(nameof(Weight)); }
        if (Addresses != value.Addresses) { Addresses = value.Addresses; OnPropertyChanged(nameof(Addresses)); }
        if (TXTRecords != value.TXTRecords) { TXTRecords = value.TXTRecords; OnPropertyChanged(nameof(TXTRecords)); }
        if (TTL != value.TTL) { TTL = value.TTL; OnPropertyChanged(nameof(TTL)); }
    }
}
