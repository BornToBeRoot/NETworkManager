using System.Net;
using System.Net.NetworkInformation;

namespace NETworkManager.Models.Network;

/// <summary>
///     Result of one ICMP echo request of a <see cref="Traceroute" /> hop.
/// </summary>
/// <param name="Status">Status of the reply.</param>
/// <param name="Address">Address that sent the reply (router or destination), or <see langword="null" /> without reply.</param>
/// <param name="Time">Time (ms) until the reply arrived.</param>
public readonly record struct TracerouteProbe(IPStatus Status, IPAddress Address, long Time);
