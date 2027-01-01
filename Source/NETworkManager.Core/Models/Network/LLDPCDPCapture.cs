using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management.Automation.Runspaces;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using log4net;
using SMA = System.Management.Automation;

namespace NETworkManager.Models.Network;

/// <summary>
///     Captures LLDP and CDP packets with the Packet Monitor of Windows (<see cref="LLDPCDPPacketMonitor" />). The
///     packets are written to a temporary file and read after the capture. Requires administrator rights.
/// </summary>
public static class LLDPCDPCapture
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(LLDPCDPCapture));

    /// <summary>
    ///     The name of the filters contains the process ID, several instances of the application can be open. It must be
    ///     short: "pktmon filter list" cuts off names with more than about 24 characters.
    /// </summary>
    private const string FilterNamePrefix = "NETworkManager_";

    private static readonly string FilterName = FilterNamePrefix + Environment.ProcessId;

    /// <summary>
    ///     Captures packets until the duration is over or the capture is stopped. The packets captured so far are
    ///     returned in both cases. The Packet Monitor is always stopped and the temporary file removed.
    /// </summary>
    /// <param name="duration">Duration of the capture.</param>
    /// <param name="protocol">Protocol to capture.</param>
    /// <param name="started">Called when the capture was started and the duration begins (not on the thread of the caller).</param>
    /// <param name="stopToken">Stops the capture.</param>
    /// <returns>Result of the capture. The task doesn't need the thread of the caller to complete.</returns>
    public static Task<LLDPCDPCaptureResult> CaptureAsync(TimeSpan duration, LLDPCDPProtocol protocol,
        Action started, CancellationToken stopToken)
    {
        return Task.Run(() => Capture(duration, protocol, started, stopToken), CancellationToken.None);
    }

    private static async Task<LLDPCDPCaptureResult> Capture(TimeSpan duration, LLDPCDPProtocol protocol,
        Action started, CancellationToken stopToken)
    {
        var adapters = GetAdapters();

        // Virtual adapters (e.g. of Hyper-V or WSL) are always connected, also without a cable
        if (!adapters.Any(x => x.IsHardware))
            return new LLDPCDPCaptureResult { IsAdapterMissing = true };

        // Stopped while PowerShell was started: don't change anything
        if (stopToken.IsCancellationRequested)
            return new LLDPCDPCaptureResult();

        var filePath = Path.Combine(Path.GetTempPath(), $"{FilterName}_{Guid.NewGuid():N}.etl");

        try
        {
            if (!LLDPCDPPacketMonitor.TryStart(FilterName, filePath, GetDestinationAddresses(protocol),
                    x => IsLeftover(x, Environment.ProcessId, IsInstanceRunning), stopToken))
                return new LLDPCDPCaptureResult { IsPacketMonitorInUse = !stopToken.IsCancellationRequested };

            List<Socket> sockets = [];

            try
            {
                EnablePromiscuousMode(adapters, sockets);

                started();

                await Task.Delay(duration, stopToken);
            }
            catch (OperationCanceledException)
            {
                // Stopped: return the packets captured so far
            }
            finally
            {
                sockets.ForEach(x => x.Dispose());

                LLDPCDPPacketMonitor.Stop(FilterName);
            }

            return new LLDPCDPCaptureResult
            {
                Packages = GetPackages(LLDPCDPPacketMonitor.ReadFrames(filePath, adapters), adapters)
            };
        }
        finally
        {
            try
            {
                File.Delete(filePath);
            }
            catch (Exception ex)
            {
                Log.Error($"Capture file \"{filePath}\" could not be deleted", ex);
            }
        }
    }

    /// <summary>
    ///     Gets the neighbors from the captured frames: one per network adapter, protocol and source address. The latest
    ///     frame of a neighbor is used, but not one that ends LLDP (time to live 0, without details) if there is another.
    ///     Frames with a VLAN tag are only used if there are no others with details: a device can also send them for its VLAN interfaces.
    /// </summary>
    /// <param name="frames">Captured frames, oldest first.</param>
    /// <param name="adapters">Network adapters used for the capture.</param>
    /// <returns>Neighbors in the order of their first frame.</returns>
    public static List<LLDPCDPPackageInfo> GetPackages(IEnumerable<LLDPCDPFrame> frames,
        IReadOnlyList<LLDPCDPAdapter> adapters)
    {
        List<LLDPCDPPackageInfo> packages = [];

        var ownAddresses = adapters
            .Where(x => !string.IsNullOrEmpty(x.MACAddress))
            .Select(x => x.MACAddress.Replace("-", "").ToUpperInvariant())
            .ToHashSet();

        // A frame sent by an adapter of this computer can be received by another one
        var neighbors = frames
            .Where(x => LLDPCDPParser.GetProtocol(x.Data) != null)
            .GroupBy(x => (x.InterfaceIndex, Protocol: LLDPCDPParser.GetProtocol(x.Data),
                Source: Convert.ToHexString(x.Data, 6, 6)))
            .Where(x => !ownAddresses.Contains(x.Key.Source));

        foreach (var neighbor in neighbors)
        {
            var adapter = adapters.FirstOrDefault(x => x.InterfaceIndex == neighbor.Key.InterfaceIndex);

            // The last one is preferred: frames without a VLAN tag at the end
            var infos = neighbor.OrderByDescending(x => LLDPCDPParser.HasVlanTag(x.Data))
                .Select(x => LLDPCDPParser.Parse(x.Data, adapter?.Name, adapter?.Description)).ToList();

            var package = infos.LastOrDefault(x => x.TimeToLive != "0") ?? infos[^1];
            package.LocalInterfaceIndex = adapter == null
                ? neighbor.Key.InterfaceIndex
                : GetIPAdapter(adapter, adapters).InterfaceIndex;

            packages.Add(package);
        }

        return packages;
    }

    /// <summary>
    ///     Checks if a filter of the Packet Monitor was left by this application, e.g. after a crash. The filter of
    ///     another instance that is still running wasn't.
    /// </summary>
    /// <param name="name">Name of the filter.</param>
    /// <param name="processId">ID of this process.</param>
    /// <param name="isInstanceRunning">Checks if an instance of the application with the process ID is running.</param>
    /// <returns>True if the filter is a leftover.</returns>
    public static bool IsLeftover(string name, int processId, Func<int, bool> isInstanceRunning)
    {
        return name.StartsWith(FilterNamePrefix, StringComparison.Ordinal) &&
               int.TryParse(name[FilterNamePrefix.Length..], out var id) &&
               (id == processId || !isInstanceRunning(id));
    }

    private static bool IsInstanceRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            using var currentProcess = Process.GetCurrentProcess();

            // The ID can be used by another program by now
            return process.ProcessName == currentProcess.ProcessName;
        }
        // Not running (anymore)
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Gets the destination addresses the protocols are sent to.
    /// </summary>
    private static string[] GetDestinationAddresses(LLDPCDPProtocol protocol)
    {
        string[] lldp = ["01-80-c2-00-00-0e", "01-80-c2-00-00-03", "01-80-c2-00-00-00"];
        string[] cdp = ["01-00-0c-cc-cc-cc"];

        return protocol switch
        {
            LLDPCDPProtocol.Lldp => lldp,
            LLDPCDPProtocol.Cdp => cdp,
            _ => [.. lldp, .. cdp]
        };
    }

    /// <summary>
    ///     Enables the promiscuous mode of the network adapters as long as the sockets are open. Otherwise, a network
    ///     adapter can drop packets that Windows doesn't expect (CDP, or LLDP without the LLDP driver). An IP address is
    ///     required. A physical adapter of a Hyper-V switch has none, it is controlled by the switch.
    /// </summary>
    private static void EnablePromiscuousMode(IReadOnlyList<LLDPCDPAdapter> adapters, List<Socket> sockets)
    {
        System.Net.NetworkInformation.NetworkInterface[] networkInterfaces;

        try
        {
            networkInterfaces = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces();
        }
        // LLDP can usually be received anyway
        catch (Exception ex)
        {
            Log.Warn("Promiscuous mode could not be enabled", ex);
            return;
        }

        foreach (var adapter in adapters)
        {
            // IPv4 first
            var addresses = networkInterfaces.FirstOrDefault(x => x.Name == adapter.Name)?.GetIPProperties()
                .UnicastAddresses.Select(x => x.Address).OrderBy(x => x.AddressFamily).ToList() ?? [];

            if (addresses.Count == 0 && GetIPAdapter(adapter, adapters) == adapter)
                Log.Warn($"Promiscuous mode of \"{adapter.Name}\" could not be enabled without an IP address, " +
                         "packets (e.g. CDP) may be missing.");

            // An address can't be used right after the cable was connected, one is enough
            foreach (var address in addresses)
            {
                Socket socket = null;

                try
                {
                    socket = new Socket(address.AddressFamily, SocketType.Raw,
                        address.AddressFamily == AddressFamily.InterNetwork ? ProtocolType.IP : ProtocolType.IPv6);
                    socket.Bind(new IPEndPoint(address, 0));
                    socket.IOControl(IOControlCode.ReceiveAll, BitConverter.GetBytes(1), new byte[4]);

                    sockets.Add(socket);
                    break;
                }
                // LLDP can usually be received anyway
                catch (Exception ex)
                {
                    socket?.Dispose();

                    Log.Warn($"Promiscuous mode of \"{adapter.Name}\" could not be enabled with {address}", ex);
                }
            }
        }
    }

    /// <summary>
    ///     Gets the adapter Windows uses for IP: the virtual one with the same MAC address if a physical adapter is shared
    ///     with an external Hyper-V switch or part of a team, otherwise the adapter itself.
    /// </summary>
    private static LLDPCDPAdapter GetIPAdapter(LLDPCDPAdapter adapter, IReadOnlyList<LLDPCDPAdapter> adapters)
    {
        if (!adapter.IsHardware || string.IsNullOrEmpty(adapter.MACAddress))
            return adapter;

        return adapters.FirstOrDefault(x => !x.IsHardware && x.MACAddress == adapter.MACAddress) ?? adapter;
    }

    /// <summary>
    ///     Gets the connected Ethernet adapters, also virtual ones (e.g. teamed adapters, Hyper-V).
    /// </summary>
    private static List<LLDPCDPAdapter> GetAdapters()
    {
        using var runspace = RunspaceFactory.CreateRunspace();
        runspace.Open();

        // Fails if the execution policy is set by a group policy. The modules of Windows can usually be loaded anyway.
        try
        {
            Invoke(runspace, "Set-ExecutionPolicy -ExecutionPolicy Bypass -Scope Process");
        }
        catch (Exception ex)
        {
            Log.Warn($"Execution policy could not be set: {ex.Message}");
        }

        // Select-Object: some properties (e.g. MacAddress) are scripts, which can only be read while the pipeline runs
        return Invoke(runspace,
                "Import-Module NetAdapter -ErrorAction Stop; " +
                "Get-NetAdapter | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceType -eq 6 } | " +
                "Select-Object InterfaceIndex, Name, InterfaceDescription, MacAddress, HardwareInterface")
            .Select(x => new LLDPCDPAdapter(
                Convert.ToInt32(x.Properties["InterfaceIndex"].Value.ToString()),
                x.Properties["Name"]?.Value?.ToString(),
                x.Properties["InterfaceDescription"]?.Value?.ToString(),
                x.Properties["MacAddress"]?.Value?.ToString(),
                x.Properties["HardwareInterface"]?.Value is true))
            .ToList();
    }

    /// <summary>
    ///     Runs a script and throws an exception with all errors.
    /// </summary>
    private static ICollection<SMA.PSObject> Invoke(Runspace runspace, string script)
    {
        using var ps = SMA.PowerShell.Create();
        ps.Runspace = runspace;
        ps.AddScript(script, true);

        var results = ps.Invoke();

        if (ps.Streams.Error.Count > 0)
            throw new InvalidOperationException(string.Join(Environment.NewLine, ps.Streams.Error.Select(x => x.ToString())));

        return results;
    }
}
