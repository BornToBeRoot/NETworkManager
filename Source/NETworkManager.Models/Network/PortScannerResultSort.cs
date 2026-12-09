using System;
using System.Collections.Generic;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Order of the results of the Port Scanner: grouped by host, so the hosts are always in the order of their IP
///     address and a column only sorts the ports of each host.
/// </summary>
public static class PortScannerResultSort
{
    /// <summary>
    ///     Creates the comparer of a column: by IP address, then by the value of the column, then by port.
    /// </summary>
    /// <param name="sortMemberPath">
    ///     Sort member path of the column (e.g. <c>LookupInfo.Service</c>), <see langword="null" /> for the default order
    ///     (IP address and port).
    /// </param>
    /// <param name="descending">Sorts the value of the column descending (the hosts stay in ascending order).</param>
    /// <returns>Comparer, <see langword="null" /> if the column can't be sorted.</returns>
    public static Comparer<PortScannerPortInfo> Create(string sortMemberPath = null, bool descending = false)
    {
        Comparison<PortScannerPortInfo> compareValue = sortMemberPath switch
        {
            null => (_, _) => 0,
            nameof(PortInfo.Port) => (x, y) => x.Port.CompareTo(y.Port),
            nameof(PortInfo.State) => (x, y) => x.State.CompareTo(y.State),
            nameof(PortScannerPortInfo.Change) => (x, y) => x.Change.CompareTo(y.Change),
            $"{nameof(PortInfo.LookupInfo)}.{nameof(PortInfo.LookupInfo.Protocol)}" => (x, y) =>
                Nullable.Compare(x.LookupInfo?.Protocol, y.LookupInfo?.Protocol),
            $"{nameof(PortInfo.LookupInfo)}.{nameof(PortInfo.LookupInfo.Service)}" => (x, y) =>
                string.Compare(x.LookupInfo?.Service, y.LookupInfo?.Service, StringComparison.OrdinalIgnoreCase),
            $"{nameof(PortInfo.LookupInfo)}.{nameof(PortInfo.LookupInfo.Description)}" => (x, y) =>
                string.Compare(x.LookupInfo?.Description, y.LookupInfo?.Description,
                    StringComparison.OrdinalIgnoreCase),
            _ => null
        };

        if (compareValue == null)
            return null;

        return Comparer<PortScannerPortInfo>.Create((x, y) =>
        {
            var result = IPAddressHelper.CompareIPAddresses(x.IPAddress, y.IPAddress);

            if (result != 0)
                return result;

            result = compareValue(x, y);

            if (result != 0)
                return descending ? -result : result;

            return x.Port.CompareTo(y.Port);
        });
    }
}
