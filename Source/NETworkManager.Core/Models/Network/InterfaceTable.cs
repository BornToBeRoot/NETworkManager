using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace NETworkManager.Models.Network;

/// <summary>
///     Reads the network adapters from the interface table of Windows. Unlike
///     <see cref="System.Net.NetworkInformation.NetworkInterface" />, it contains adapters without IP (e.g. the physical
///     adapter of an external Hyper-V switch) and whether an adapter is hardware.
/// </summary>
public static class InterfaceTable
{
    private const uint InterfaceTypeEthernet = 6;

    private const uint OperStatusUp = 1;

    private const byte FlagHardwareInterface = 0x01;

    private const byte FlagFilterInterface = 0x02;

    /// <summary>
    ///     Position of the first row: the number of rows is padded to 8 bytes.
    /// </summary>
    private const int FirstRowOffset = 8;

    [DllImport("iphlpapi.dll")]
    private static extern uint GetIfTable2(out IntPtr table);

    [DllImport("iphlpapi.dll")]
    private static extern void FreeMibTable(IntPtr memory);

    /// <summary>
    ///     Beginning of MIB_IF_ROW2 (netioapi.h), the statistics at the end are not needed. The size is the one of the whole
    ///     structure.
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Size = 1352)]
    public struct MibIfRow2
    {
        public ulong InterfaceLuid;
        public uint InterfaceIndex;
        public Guid InterfaceGuid;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)]
        public string Alias;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)]
        public string Description;

        public uint PhysicalAddressLength;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] PhysicalAddress;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] PermanentPhysicalAddress;

        public uint Mtu;
        public uint Type;
        public uint TunnelType;
        public uint MediaType;
        public uint PhysicalMediumType;
        public uint AccessType;
        public uint DirectionType;
        public byte InterfaceAndOperStatusFlags;
        public uint OperStatus;
    }

    /// <summary>
    ///     Gets the connected Ethernet adapters, also virtual ones (e.g. teamed adapters, Hyper-V).
    /// </summary>
    public static List<LLDPCDPAdapter> GetConnectedEthernetAdapters()
    {
        var error = GetIfTable2(out var table);

        if (error != 0)
            throw new Win32Exception((int)error);

        try
        {
            return GetConnectedEthernetAdapters(table);
        }
        finally
        {
            FreeMibTable(table);
        }
    }

    /// <summary>
    ///     Gets the connected Ethernet adapters of a MIB_IF_TABLE2. The entries of the filter drivers (one per adapter and
    ///     driver) and adapters without a MAC address (e.g. the Hyper-V switch itself) are skipped.
    /// </summary>
    public static List<LLDPCDPAdapter> GetConnectedEthernetAdapters(IntPtr table)
    {
        List<LLDPCDPAdapter> adapters = [];

        var count = Marshal.ReadInt32(table);

        for (var i = 0; i < count; i++)
        {
            var row = Marshal.PtrToStructure<MibIfRow2>(table + FirstRowOffset + i * Marshal.SizeOf<MibIfRow2>());

            if (row.Type != InterfaceTypeEthernet || row.OperStatus != OperStatusUp || row.PhysicalAddressLength != 6 ||
                (row.InterfaceAndOperStatusFlags & FlagFilterInterface) != 0)
                continue;

            adapters.Add(new LLDPCDPAdapter((int)row.InterfaceIndex, row.Alias, row.Description,
                BitConverter.ToString(row.PhysicalAddress, 0, 6),
                (row.InterfaceAndOperStatusFlags & FlagHardwareInterface) != 0));
        }

        return adapters;
    }
}
