using System;
using System.Runtime.InteropServices;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class InterfaceTableTests
{
    private static InterfaceTable.MibIfRow2 Row(uint index, string alias, byte flags, uint type = 6, uint operStatus = 1,
        uint addressLength = 6)
    {
        var address = new byte[32];

        if (addressLength > 0)
            Convert.FromHexString("0200000000AA").CopyTo(address, 0);

        return new InterfaceTable.MibIfRow2
        {
            InterfaceIndex = index,
            Alias = alias,
            Description = alias + " adapter",
            PhysicalAddressLength = addressLength,
            PhysicalAddress = address,
            PermanentPhysicalAddress = new byte[32],
            Type = type,
            InterfaceAndOperStatusFlags = flags,
            OperStatus = operStatus
        };
    }

    [Theory]
    // x64, from netioapi.h
    [InlineData(nameof(InterfaceTable.MibIfRow2.InterfaceIndex), 8)]
    [InlineData(nameof(InterfaceTable.MibIfRow2.Alias), 28)]
    [InlineData(nameof(InterfaceTable.MibIfRow2.Description), 542)]
    [InlineData(nameof(InterfaceTable.MibIfRow2.PhysicalAddressLength), 1056)]
    [InlineData(nameof(InterfaceTable.MibIfRow2.PhysicalAddress), 1060)]
    [InlineData(nameof(InterfaceTable.MibIfRow2.Type), 1128)]
    [InlineData(nameof(InterfaceTable.MibIfRow2.InterfaceAndOperStatusFlags), 1152)]
    [InlineData(nameof(InterfaceTable.MibIfRow2.OperStatus), 1156)]
    public void MibIfRow2_HasTheLayoutOfWindows(string field, int offset)
    {
        Assert.Equal(offset, Marshal.OffsetOf<InterfaceTable.MibIfRow2>(field).ToInt32());
        Assert.Equal(1352, Marshal.SizeOf<InterfaceTable.MibIfRow2>());
    }

    [Fact]
    public void GetConnectedEthernetAdapters_OnlyConnectedEthernetAdapters()
    {
        InterfaceTable.MibIfRow2[] rows =
        [
            // Hardware, connector present
            Row(20, "Ethernet", 0x05),
            Row(17, "vEthernet (External)", 0x00),
            // Filter driver, not connected, Wi-Fi, Hyper-V switch without a MAC address
            Row(21, "Ethernet-QoS Packet Scheduler-0000", 0x02),
            Row(22, "Ethernet 2", 0x05, operStatus: 2),
            Row(15, "WLAN", 0x05, 71),
            Row(98, "vSwitch (External)", 0x00, addressLength: 0)
        ];

        var size = Marshal.SizeOf<InterfaceTable.MibIfRow2>();
        var table = Marshal.AllocHGlobal(8 + rows.Length * size);

        try
        {
            Marshal.WriteInt32(table, rows.Length);

            for (var i = 0; i < rows.Length; i++)
                Marshal.StructureToPtr(rows[i], table + 8 + i * size, false);

            Assert.Equal(
            [
                new LLDPCDPAdapter(20, "Ethernet", "Ethernet adapter", "02-00-00-00-00-AA", true),
                new LLDPCDPAdapter(17, "vEthernet (External)", "vEthernet (External) adapter", "02-00-00-00-00-AA", false)
            ], InterfaceTable.GetConnectedEthernetAdapters(table));
        }
        finally
        {
            Marshal.FreeHGlobal(table);
        }
    }
}
