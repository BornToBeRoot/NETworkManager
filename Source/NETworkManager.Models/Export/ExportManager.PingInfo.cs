using System.Collections.Generic;
using NETworkManager.Models.Network;

namespace NETworkManager.Models.Export;

public static partial class ExportManager
{
    /// <summary>
    ///     Exported fields of a <see cref="PingInfo" /> (status, time, TTL, bytes like the ping of the IP Scanner). Time
    ///     (ms), TTL and bytes are empty without a reply.
    /// </summary>
    private static readonly ExportField<PingInfo>[] PingInfoExportFields =
    [
        new(nameof(PingInfo.Timestamp), x => x.Timestamp),
        new(nameof(PingInfo.IPAddress), x => x.IPAddress),
        new(nameof(PingInfo.Hostname), x => x.Hostname, true),
        new(nameof(PingInfo.Status), x => x.Status),
        new(nameof(PingInfo.Time), x => HasPingReply(x.Status) ? x.Time : null),
        new(nameof(PingInfo.TTL), x => HasPingReply(x.Status) ? x.TTL : null),
        new(nameof(PingInfo.Bytes), x => HasPingReply(x.Status) ? x.Bytes : null)
    ];

    /// <summary>
    ///     Exported fields of a TCP check of a <see cref="PingInfo" /> (no TTL / bytes, the port instead).
    /// </summary>
    private static readonly ExportField<PingInfo>[] PingInfoTCPExportFields =
    [
        new(nameof(PingInfo.Timestamp), x => x.Timestamp),
        new(nameof(PingInfo.IPAddress), x => x.IPAddress),
        new(nameof(PingInfo.Hostname), x => x.Hostname, true),
        new(nameof(PingInfo.Port), x => x.Port),
        new(nameof(PingInfo.Status), x => x.Status),
        new(nameof(PingInfo.Time), x => HasPingReply(x.Status) ? x.Time : null)
    ];

    /// <summary>
    ///     Method to export objects from type <see cref="PingInfo" /> to a file.
    /// </summary>
    /// <param name="filePath">Path to the export file.</param>
    /// <param name="fileType">Allowed <see cref="ExportFileType" /> are CSV, XML or JSON.</param>
    /// <param name="collection">Objects as <see cref="IReadOnlyList{PingInfo}" /> to export.</param>
    /// <param name="method">Method of the checks, selects the exported fields (ICMP by default).</param>
    public static void Export(string filePath, ExportFileType fileType, IReadOnlyList<PingInfo> collection,
        HostMonitorMethod method = HostMonitorMethod.ICMP)
    {
        Export(filePath, fileType, collection,
            method == HostMonitorMethod.TCP ? PingInfoTCPExportFields : PingInfoExportFields,
            ApplicationName.PingMonitor);
    }
}
