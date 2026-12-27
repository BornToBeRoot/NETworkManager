namespace NETworkManager.Models.Network;

/// <summary>
///     Network adapter that is used for a capture.
/// </summary>
/// <param name="InterfaceIndex">Index of the network adapter.</param>
/// <param name="Name">Name of the network connection (e.g. Ethernet).</param>
/// <param name="Description">Description of the network adapter.</param>
public record LLDPCDPAdapter(int InterfaceIndex, string Name, string Description);
