namespace NETworkManager.Models.Network;

/// <summary>
///     Mode of the Subnet Calculator.
/// </summary>
public enum SubnetCalculatorMode
{
    /// <summary>
    ///     Calculates a subnet.
    /// </summary>
    Calculator,

    /// <summary>
    ///     Splits a subnet into smaller subnets.
    /// </summary>
    Subnetting,

    /// <summary>
    ///     Calculates the smallest subnet that includes two subnets.
    /// </summary>
    Supernetting
}
