using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

/// <summary>
///     Mode of the Subnet Calculator for a subnet with an optional second value (run command).
/// </summary>
public static class SubnetCalculatorModeHelper
{
    /// <summary>
    ///     Gets the mode: only a subnet is calculated, with a new subnet mask or CIDR it is split (Subnetting), with a
    ///     second subnet of the same address family the supernet is calculated (Supernetting).
    /// </summary>
    /// <param name="subnet">Subnet (e.g. 10.0.0.0/16).</param>
    /// <param name="value">New subnet mask or CIDR (e.g. /24), second subnet or null.</param>
    /// <returns>Mode or null if a value isn't valid.</returns>
    public static SubnetCalculatorMode? GetMode(string subnet, string value)
    {
        if (!IPAddressHelper.TryParseSubnet(subnet, out var network))
            return null;

        if (string.IsNullOrEmpty(value))
            return SubnetCalculatorMode.Calculator;

        if (Subnetmask.TryGetNewCidr(network, value, out _))
            return SubnetCalculatorMode.Subnetting;

        return IPAddressHelper.TryParseSubnet(value, out var network2) &&
               network.AddressFamily == network2.AddressFamily
            ? SubnetCalculatorMode.Supernetting
            : null;
    }
}
