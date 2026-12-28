using System.Collections.Generic;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class LLDPCDPPacketMonitorTests
{
    private const string NoFilters = "Paketfilter:\r\n    Keine\r\n";
    private const string NotRunning = "\r\nPaketmonitor wird nicht ausgeführt.\r\n";

    private const string Running = "\r\nCollected data:\r\n    Packet counters\r\n\r\nCapture type:\r\n    All packets\r\n";

    private static string Filters(params string[] names)
    {
        var list = "Packet Filters:\r\n     # Name           MAC Address       \r\n     - ----           -----------       \r\n";

        for (var i = 0; i < names.Length; i++)
            list += $"     {i + 1} {names[i]} 01-80-C2-00-00-0E \r\n";

        return list;
    }

    private static bool IsInUse(string filterList, string status)
    {
        return LLDPCDPPacketMonitor.IsInUse(filterList, status, x => x == "Leftover");
    }

    /// <summary>
    ///     External Hyper-V switch: the virtual adapter has the MAC address of the physical one, and the packet is also
    ///     captured at components that aren't network adapters.
    /// </summary>
    [Fact]
    public void GetFrames_SharedAdapter_BelongsToThePhysicalOne()
    {
        LLDPCDPAdapter[] adapters =
        [
            new(17, "vEthernet", null, "02-00-00-00-00-AA", false),
            new(20, "Ethernet", null, "02-00-00-00-00-AA", true),
            new(38, "vSwitch", null, null, false)
        ];

        var macAddresses = new Dictionary<int, string> { [2] = "0200000000AA", [11] = "0200000000BB" };

        var frame = Assert.Single(LLDPCDPPacketMonitor.GetFrames([(2, [1]), (3, [2]), (11, [3])], macAddresses, adapters));

        Assert.Equal(20, frame.InterfaceIndex);
        Assert.Equal([1], frame.Data);
    }

    [Fact]
    public void IsInUse_NoFiltersAndNotRunning_False()
    {
        Assert.False(IsInUse(NoFilters, NotRunning));
    }

    [Fact]
    public void IsInUse_Running_True()
    {
        Assert.True(IsInUse(NoFilters, Running));
    }

    [Fact]
    public void IsInUse_FiltersOfOtherPrograms_True()
    {
        Assert.True(IsInUse(Filters("Other"), NotRunning));
        Assert.True(IsInUse(Filters("Leftover", "Other"), Running));
    }

    [Fact]
    public void IsInUse_OnlyLeftoverFilters_False()
    {
        Assert.False(IsInUse(Filters("Leftover", "Leftover"), Running));
        Assert.False(IsInUse(Filters("Leftover"), NotRunning));
    }
}
