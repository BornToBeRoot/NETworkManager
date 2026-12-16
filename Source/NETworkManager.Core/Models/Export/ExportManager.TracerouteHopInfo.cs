using System;
using System.Collections.Generic;
using NETworkManager.Models.IPApi;
using NETworkManager.Models.Network;

namespace NETworkManager.Models.Export;

public static partial class ExportManager
{
    /// <summary>
    ///     Exported fields of a <see cref="TracerouteHopInfo" />. The times (ms) are empty without a reply, the IP
    ///     geolocation values without a geolocation.
    /// </summary>
    private static readonly ExportField<TracerouteHopInfo>[] TracerouteHopInfoExportFields =
    [
        new(nameof(TracerouteHopInfo.Hop), x => x.Hop),
        new(nameof(TracerouteHopInfo.Status1), x => x.Status1),
        new(nameof(TracerouteHopInfo.Time1), x => Ping.HasReply(x.Status1) ? x.Time1 : null),
        new(nameof(TracerouteHopInfo.Status2), x => x.Status2),
        new(nameof(TracerouteHopInfo.Time2), x => Ping.HasReply(x.Status2) ? x.Time2 : null),
        new(nameof(TracerouteHopInfo.Status3), x => x.Status3),
        new(nameof(TracerouteHopInfo.Time3), x => Ping.HasReply(x.Status3) ? x.Time3 : null),
        new(nameof(TracerouteHopInfo.IPAddress), x => x.IPAddress),
        new(nameof(TracerouteHopInfo.Hostname), x => x.Hostname, true),
        new(nameof(IPGeolocationInfo.Continent), IfGeolocation(x => x.Continent), true),
        new(nameof(IPGeolocationInfo.Country), IfGeolocation(x => x.Country), true),
        new(nameof(IPGeolocationInfo.Region), IfGeolocation(x => x.Region)),
        new(nameof(IPGeolocationInfo.RegionName), IfGeolocation(x => x.RegionName), true),
        new(nameof(IPGeolocationInfo.City), IfGeolocation(x => x.City), true),
        new(nameof(IPGeolocationInfo.District), IfGeolocation(x => x.District), true),
        new(nameof(IPGeolocationInfo.Isp), IfGeolocation(x => x.Isp), true),
        new(nameof(IPGeolocationInfo.Org), IfGeolocation(x => x.Org), true),
        new(nameof(IPGeolocationInfo.As), IfGeolocation(x => x.As), true),
        new(nameof(IPGeolocationInfo.Asname), IfGeolocation(x => x.Asname), true),
        new(nameof(IPGeolocationInfo.Hosting), IfGeolocation(x => x.Hosting)),
        new(nameof(IPGeolocationInfo.Proxy), IfGeolocation(x => x.Proxy)),
        new(nameof(IPGeolocationInfo.Mobile), IfGeolocation(x => x.Mobile))
    ];

    /// <summary>
    ///     Exported fields of a <see cref="TracerouteHopInfo" /> of the continuous mode: the statistics of the pings instead
    ///     of the three times of a trace. The times (ms) are empty without a reply.
    /// </summary>
    private static readonly ExportField<TracerouteHopInfo>[] TracerouteHopStatisticsExportFields =
    [
        new(nameof(TracerouteHopInfo.Hop), x => x.Hop),
        new(nameof(TracerouteHopInfo.IPAddress), x => x.IPAddress),
        new(nameof(TracerouteHopInfo.Hostname), x => x.Hostname, true),
        new(nameof(TracerouteHopStatistics.Sent), x => x.Statistics?.Sent),
        new(nameof(TracerouteHopStatistics.Received), x => x.Statistics?.Received),
        new(nameof(TracerouteHopStatistics.Lost), x => x.Statistics?.Lost),
        new(nameof(TracerouteHopStatistics.PacketLoss), x => x.Statistics?.PacketLoss),
        new(nameof(TracerouteHopStatistics.Last), x => x.Statistics?.Last),
        new(nameof(TracerouteHopStatistics.Minimum), x => x.Statistics?.Minimum),
        new(nameof(TracerouteHopStatistics.Average), x => x.Statistics?.Average is { } average ? Math.Round(average, 2) : null),
        new(nameof(TracerouteHopStatistics.Maximum), x => x.Statistics?.Maximum),
        new(nameof(TracerouteHopStatistics.Jitter), x => x.Statistics?.Jitter is { } jitter ? Math.Round(jitter, 2) : null),
        .. TracerouteHopInfoExportFields[9..]
    ];

    /// <summary>
    ///     Method to export objects from type <see cref="TracerouteHopInfo" /> to a file.
    /// </summary>
    /// <param name="filePath">Path to the export file.</param>
    /// <param name="fileType">Allowed <see cref="ExportFileType" /> are CSV, XML or JSON.</param>
    /// <param name="collection">Objects as <see cref="IReadOnlyList{TracerouteHopInfo}" /> to export.</param>
    /// <param name="isContinuous">Exports the statistics of the continuous mode instead of the times of a trace.</param>
    public static void Export(string filePath, ExportFileType fileType,
        IReadOnlyList<TracerouteHopInfo> collection, bool isContinuous = false)
    {
        Export(filePath, fileType, collection,
            isContinuous ? TracerouteHopStatisticsExportFields : TracerouteHopInfoExportFields,
            ApplicationName.Traceroute);
    }

    /// <summary>
    ///     Gets a value of the IP geolocation of a hop, null without a geolocation.
    /// </summary>
    /// <param name="value">Value of the IP geolocation.</param>
    private static Func<TracerouteHopInfo, object> IfGeolocation(Func<IPGeolocationInfo, object> value)
    {
        return x => x.IPGeolocationResult?.Info is { } info ? value(info) : null;
    }
}
