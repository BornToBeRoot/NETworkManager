namespace NETworkManager.Models.Firewall;

/// <summary>
/// Represents a port or port range of a firewall rule.
/// </summary>
/// <param name="start">Port or first port of the range.</param>
/// <param name="end">Last port of the range, -1 for a single port.</param>
public class FirewallPortSpecification(int start, int end = -1)
{
    /// <summary>
    /// Port or first port of the range.
    /// </summary>
    public int Start { get; } = start;

    /// <summary>
    /// Last port of the range, -1 for a single port.
    /// </summary>
    public int End { get; } = end;

    /// <summary>
    /// Returns the port (e.g. <c>80</c>) or port range (e.g. <c>0-1023</c>).
    /// </summary>
    public override string ToString() => End == -1 ? $"{Start}" : $"{Start}-{End}";
}
