namespace NETworkManager.Models.Network;

/// <summary>
///     Network adapter that is used for a capture.
/// </summary>
/// <param name="InterfaceIndex">Index of the network adapter.</param>
/// <param name="Name">Name of the network connection (e.g. Ethernet).</param>
/// <param name="Description">Description of the network adapter.</param>
/// <param name="MACAddress">MAC address of the network adapter (e.g. 00-1A-2B-3C-4D-5E), can be empty.</param>
/// <param name="IsHardware">False for virtual adapters, e.g. of Hyper-V.</param>
public record LLDPCDPAdapter(int InterfaceIndex, string Name, string Description, string MACAddress, bool IsHardware);
