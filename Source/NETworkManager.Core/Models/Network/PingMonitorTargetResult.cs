namespace NETworkManager.Models.Network;

/// <summary>
///     Target of the Ping Monitor run command, see <see cref="PingMonitorTarget.TryResolve" />.
/// </summary>
/// <param name="Method">Protocol of the checks.</param>
/// <param name="Target">Input of the Ping Monitor: hosts (ICMP / TCP) or URLs (HTTP(S)).</param>
/// <param name="Port">Port or port profile of TCP, null for the other protocols.</param>
public sealed record PingMonitorTargetResult(HostMonitorMethod Method, string Target, string Port);
