using System;
using System.Collections.Generic;
using System.Linq;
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

    private static readonly LLDPCDPAdapter[] Adapters =
    [
        new(17, "vEthernet", null, "02-00-00-00-00-AA", false),
        new(20, "Ethernet", null, "02-00-00-00-00-AA", true),
        new(21, "Ethernet 2", null, "02-00-00-00-00-AA", true)
    ];

    private static string[] GetFrames(params (int ComponentId, byte[] Data)[] packets)
    {
        // Component 4 has no interface index, the adapter of component 5 isn't used (e.g. Wi-Fi)
        var interfaceIndexes = new Dictionary<int, int> { [1] = 20, [2] = 21, [3] = 17, [5] = 99 };

        return LLDPCDPPacketMonitor.GetFrames(packets, interfaceIndexes, Adapters)
            .Select(x => $"{x.InterfaceIndex}|{Convert.ToHexString(x.Data)}").ToArray();
    }

    [Fact]
    public void GetFrames_AdaptersWithTheSameMACAddress_AreSeparated()
    {
        Assert.Equal(["20|01", "21|02", "21|01"], GetFrames((1, [1]), (2, [2]), (2, [1])));
    }

    [Fact]
    public void GetFrames_VirtualAdapter_OnlyIfThePhysicalOneDidNotReceiveThePacket()
    {
        Assert.Equal(["20|01", "17|02"], GetFrames((3, [1]), (1, [1]), (3, [2])));
    }

    [Fact]
    public void GetFrames_VirtualAdapterWithoutVlanTag_IsTheSamePacket()
    {
        const string addresses = "0180C200000E020000000001", data = "88CC0000";

        var tagged = Convert.FromHexString(addresses + "81000001" + data);
        var untagged = Convert.FromHexString(addresses + data);

        Assert.Equal([$"20|{addresses}81000001{data}"], GetFrames((1, tagged), (3, untagged)));
        Assert.Equal([$"20|{addresses}{data}"], GetFrames((1, untagged), (3, tagged)));
    }

    [Fact]
    public void GetFrames_UnknownComponentOrAdapter_IsIgnored()
    {
        Assert.Empty(GetFrames((4, [1]), (5, [2])));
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
        Assert.False(IsInUse(Filters("Leftover", "Leftover"), Running + "    Log file: C:\\Temp\\Leftover_1a.etl\r\n"));
        Assert.False(IsInUse(Filters("Leftover"), NotRunning));
    }

    [Fact]
    public void IsInUse_LeftoverFiltersButOtherCapture_True()
    {
        Assert.True(IsInUse(Filters("Leftover"), Running + "    Log file: C:\\Temp\\PktMon.etl\r\n"));
        // Without a file (real-time mode)
        Assert.True(IsInUse(Filters("Leftover"), Running));
    }

    [Theory]
    [InlineData("C:\\Temp\\Name_1_1a.etl", false)]
    [InlineData("C:\\Temp\\Name_12_1a.etl", true)]
    [InlineData("C:\\Temp\\PktMon.etl", true)]
    // Without a file (e.g. real-time mode)
    [InlineData("", true)]
    public void IsOtherCapture_ByTheNameOfTheFile(string filePath, bool expected)
    {
        Assert.Equal(expected, LLDPCDPPacketMonitor.IsOtherCapture(Running + filePath, "Name_1"));
    }
}
