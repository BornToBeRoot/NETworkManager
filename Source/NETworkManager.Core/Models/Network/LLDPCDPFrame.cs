namespace NETworkManager.Models.Network;

/// <summary>
///     Ethernet frame of a capture.
/// </summary>
/// <param name="InterfaceIndex">Index of the network adapter the frame was received on.</param>
/// <param name="Data">Ethernet frame, starting with the destination address.</param>
public record LLDPCDPFrame(int InterfaceIndex, byte[] Data);
