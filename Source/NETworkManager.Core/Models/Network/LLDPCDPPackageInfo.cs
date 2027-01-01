using System;
using System.Linq;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Class contains discovery protocol package information's.
/// </summary>
public class LLDPCDPPackageInfo : PropertyChangedBase
{
    /// <summary>
    ///     Creates a new instance of <see cref="LLDPCDPPackageInfo" />.
    /// </summary>
    public LLDPCDPPackageInfo()
    {
    }

    /// <summary>
    ///     Device name.
    /// </summary>
    public string Device { get; init; }

    /// <summary>
    ///     Device description.
    /// </summary>
    public string DeviceDescription { get; init; }

    /// <summary>
    ///     Port name or number.
    /// </summary>
    public string Port { get; init; }

    /// <summary>
    ///     Port description.
    /// </summary>
    public string PortDescription { get; init; }

    /// <summary>
    ///     Device model.
    /// </summary>
    public string Model { get; init; }

    /// <summary>
    ///     Native VLAN (CDP) or port VLAN (LLDP).
    /// </summary>
    public string VLAN { get; init; }

    /// <summary>
    ///     IP address(es) of the device.
    /// </summary>
    public string IPAddress { get; init; }

    /// <summary>
    ///     Protocol type.
    /// </summary>
    public string Protocol { get; init; }

    /// <summary>
    ///     Time to live of the LLDP/CDP package.
    /// </summary>
    public string TimeToLive { get; init; }

    /// <summary>
    ///     Device Management.
    /// </summary>
    public string Management { get; init; }

    /// <summary>
    ///     Device Chassis ID.
    /// </summary>
    public string ChassisId { get; init; }

    /// <summary>
    ///     Local connection used to capture the LLDP/CDP package.
    /// </summary>
    public string LocalConnection { get; init; }

    /// <summary>
    ///     Local interface used to capture the LLDP/CDP package.
    /// </summary>
    public string LocalInterface { get; init; }

    /// <summary>
    ///     Index of the local interface Windows uses for IP (not exported). With an external Hyper-V switch, it is the
    ///     virtual adapter, not <see cref="LocalInterface" />.
    /// </summary>
    public int LocalInterfaceIndex { get; set; }

    /// <summary>
    ///     Gets or sets whether the details are shown in the list (state of the view, not exported).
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

    /// <summary>
    ///     First address of the device or, if it sends none, of its management (IPv4 first), null if there is none.
    ///     A link-local address gets the local interface as scope, otherwise Windows may use another one.
    /// </summary>
    private System.Net.IPAddress FirstAddress => $"{IPAddress};{Management}"
        .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Select(x => System.Net.IPAddress.TryParse(x, out var address) ? address : null)
        // Some devices send 0.0.0.0 if no address is configured
        .Where(x => x != null && !x.Equals(System.Net.IPAddress.Any) && !x.Equals(System.Net.IPAddress.IPv6Any))
        .OrderBy(x => x.AddressFamily)
        .ThenBy(x => x.IsIPv6LinkLocal)
        .Select(x => x.IsIPv6LinkLocal && LocalInterfaceIndex > 0
            ? new System.Net.IPAddress(x.GetAddressBytes(), LocalInterfaceIndex)
            : x)
        .FirstOrDefault();

    /// <summary>
    ///     Host for the "Open in" menu: the IP address, the device name is often not a DNS name. Null without an address.
    /// </summary>
    public OpenInTarget OpenInTarget => OpenInTarget.FromHost(FirstAddress?.ToString());

    /// <summary>
    ///     Compares two devices by their first address (by value, not as text), e.g. to sort them. Devices without an
    ///     address are first.
    /// </summary>
    public static int CompareAddresses(LLDPCDPPackageInfo x, LLDPCDPPackageInfo y)
    {
        var xAddress = x.FirstAddress;
        var yAddress = y.FirstAddress;

        return xAddress != null && yAddress != null
            ? IPAddressHelper.CompareIPAddresses(xAddress, yAddress)
            : (xAddress != null).CompareTo(yAddress != null);
    }
}
