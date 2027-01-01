using System.Collections.Generic;

namespace NETworkManager.Models.Network;

/// <summary>
///     Result of a capture.
/// </summary>
public class LLDPCDPCaptureResult
{
    /// <summary>
    ///     Neighbors that sent an LLDP or CDP packet.
    /// </summary>
    public IReadOnlyList<LLDPCDPPackageInfo> Packages { get; init; } = [];

    /// <summary>
    ///     Nothing was captured, because no wired network adapter is connected.
    /// </summary>
    public bool IsAdapterMissing { get; init; }

    /// <summary>
    ///     Nothing was captured, because the Packet Monitor of Windows is used by another program or another instance of
    ///     the application.
    /// </summary>
    public bool IsPacketMonitorInUse { get; init; }
}
