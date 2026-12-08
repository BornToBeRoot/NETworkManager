using System.Net.NetworkInformation;

namespace NETworkManager.Models.Network;

/// <summary>
///     Result of the route discovery of the continuous mode, see <see cref="TracerouteMonitorHelper.GetDiscoveryResult" />.
/// </summary>
/// <param name="HopCount">Number of hops to monitor (0 if no hop answered).</param>
/// <param name="IsDestinationReached">The destination answered (it is the last hop).</param>
/// <param name="UnreachableStatus">
///     Status of an "unreachable" reply of the last hop (e.g. a firewall rejects the ping), otherwise
///     <see langword="null" />.
/// </param>
public sealed record TracerouteDiscoveryResult(int HopCount, bool IsDestinationReached, IPStatus? UnreachableStatus);
