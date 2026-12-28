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
    ///     Nothing was captured, because these capture sessions of other programs exist (Windows allows only one).
    /// </summary>
    public IReadOnlyList<string> OtherSessions { get; init; } = [];

    /// <summary>
    ///     Errors of single network adapters that couldn't be captured (the others were).
    /// </summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}
