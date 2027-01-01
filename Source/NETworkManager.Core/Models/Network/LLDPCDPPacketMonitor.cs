using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using log4net;

namespace NETworkManager.Models.Network;

/// <summary>
///     Captures packets with the Packet Monitor of Windows (pktmon). Unlike a capture session (NetEventPacketCapture), it
///     also receives the packets of network adapters that are shared with an external Hyper-V switch. Its filters and
///     its capture exist only once per computer, so it is not changed if it is in use. Requires administrator rights.
/// </summary>
public static partial class LLDPCDPPacketMonitor
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(LLDPCDPPacketMonitor));

    /// <summary>
    ///     Event of a captured packet.
    /// </summary>
    private const int EventPacket = 160;

    /// <summary>
    ///     Event with a number that describes a component (e.g. a network adapter), written when the capture is stopped.
    /// </summary>
    private const int EventComponentProperty = 30;

    private const int PropertyInterfaceIndex = 1;

    private const int DirectionReceived = 3;

    /// <summary>
    ///     Row of a filter: number and name. The other texts are localized.
    /// </summary>
    [GeneratedRegex(@"^\s*\d+\s+(\S+)", RegexOptions.Multiline)]
    private static partial Regex FilterRegex();

    /// <summary>
    ///     Checks if the Packet Monitor is used by another program or another instance of the application.
    /// </summary>
    /// <param name="filterList">Output of "pktmon filter list".</param>
    /// <param name="status">Output of "pktmon status".</param>
    /// <param name="isLeftover">Checks if a filter with the name was left by this application, e.g. after a crash.</param>
    /// <returns>True if the Packet Monitor can't be used.</returns>
    public static bool IsInUse(string filterList, string status, Func<string, bool> isLeftover)
    {
        var filters = GetFilterNames(filterList);

        if (filters.Count == 0)
            return IsRunning(status);

        return !filters.All(isLeftover) || (IsRunning(status) && IsOtherCapture(status, filters[0]));
    }

    private static List<string> GetFilterNames(string filterList)
    {
        return FilterRegex().Matches(filterList).Select(x => x.Groups[1].Value).ToList();
    }

    private static bool IsRunning(string status)
    {
        // Only one line (localized) if it isn't running
        return status.Split('\n').Count(x => !string.IsNullOrWhiteSpace(x)) > 1;
    }

    /// <summary>
    ///     Checks if the running capture was started by someone else. Ours always shows its file, whose name starts with
    ///     the name of the filters (others may have no file, e.g. in real-time mode).
    /// </summary>
    /// <param name="status">Output of "pktmon status".</param>
    /// <param name="name">Name of the filters.</param>
    /// <returns>True if the capture doesn't write to a file with the name.</returns>
    public static bool IsOtherCapture(string status, string name)
    {
        return !status.Contains(name + "_", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Starts the capture, if the Packet Monitor isn't used by another program or another instance of the
    ///     application. <see cref="Stop" /> must be called afterwards.
    /// </summary>
    /// <param name="name">Name of the filters.</param>
    /// <param name="filePath">File the packets are written to, its name must start with the name of the filters and "_".</param>
    /// <param name="destinationAddresses">Destination MAC addresses of the packets.</param>
    /// <param name="isLeftover">Checks if a filter with the name was left by this application, e.g. after a crash.</param>
    /// <param name="stopToken">Ends waiting for another instance that is just starting a capture.</param>
    /// <returns>False if the Packet Monitor is in use or the capture was stopped before, it isn't changed then.</returns>
    public static bool TryStart(string name, string filePath, IEnumerable<string> destinationAddresses,
        Func<string, bool> isLeftover, CancellationToken stopToken)
    {
        // Another instance must not start between the check and the start
        using var mutex = new Mutex(false, @"Global\NETworkManager_PacketMonitor");

        if (!Wait(mutex, stopToken))
            return false;

        try
        {
            return !stopToken.IsCancellationRequested &&
                   CheckAndStart(name, filePath, destinationAddresses, isLeftover);
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    /// <summary>
    ///     Waits up to 10 seconds for the mutex, usually the other instance only needs a moment.
    /// </summary>
    private static bool Wait(Mutex mutex, CancellationToken stopToken)
    {
        try
        {
            for (var i = 0; i < 100 && !stopToken.IsCancellationRequested; i++)
            {
                if (mutex.WaitOne(100))
                    return true;
            }

            return false;
        }
        catch (AbandonedMutexException)
        {
            // The other instance was closed meanwhile, the mutex is ours now
            return true;
        }
    }

    private static bool CheckAndStart(string name, string filePath, IEnumerable<string> destinationAddresses,
        Func<string, bool> isLeftover)
    {
        var filters = Run("filter", "list");
        var status = Run("status");

        if (IsInUse(filters, status, isLeftover))
            return false;

        // Left by this application
        if (GetFilterNames(filters).Count > 0)
        {
            if (IsRunning(status))
                Run("stop");

            Run("filter", "remove");
        }

        try
        {
            foreach (var address in destinationAddresses)
                Run("filter", "add", name, "-m", address);

            Run("start", "--capture", "--comp", "nics", "--pkt-size", "0", "--file-name", filePath);
        }
        catch
        {
            // Another program may have started a capture in the meantime, only ours is stopped
            try
            {
                Stop(name);
            }
            catch (Exception ex)
            {
                Log.Error("Capture of the Packet Monitor could not be stopped", ex);
            }

            throw;
        }

        return true;
    }

    /// <summary>
    ///     Stops the capture and removes the filters, the file can be read afterwards. Nothing is stopped if it was
    ///     already stopped by someone else. If it can't be stopped, the filters are kept: the next capture recognizes it
    ///     by them and stops it.
    /// </summary>
    /// <param name="name">Name of the filters.</param>
    public static void Stop(string name)
    {
        if (IsOwnCaptureRunning(name))
        {
            try
            {
                Run("stop");
            }
            catch (Exception ex)
            {
                if (IsOwnCaptureRunning(name))
                    throw;

                // E.g. stopped by someone else in the meantime
                Log.Warn("Capture of the Packet Monitor was already stopped", ex);
            }
        }

        RemoveFilters(name);
    }

    private static bool IsOwnCaptureRunning(string name)
    {
        try
        {
            var status = Run("status");

            return IsRunning(status) && !IsOtherCapture(status, name);
        }
        catch (Exception ex)
        {
            Log.Warn("Status of the Packet Monitor could not be read", ex);

            // It would continue in Windows otherwise. The filters are others if someone else uses it by now.
            return HasOnlyFilters(name);
        }
    }

    /// <summary>
    ///     Removes the filters, if there are no others (only all can be removed). An error is only logged.
    /// </summary>
    private static void RemoveFilters(string name)
    {
        try
        {
            if (HasOnlyFilters(name))
                Run("filter", "remove");
        }
        catch (Exception ex)
        {
            Log.Error("Filters of the Packet Monitor could not be removed", ex);
        }
    }

    private static bool HasOnlyFilters(string name)
    {
        var filters = GetFilterNames(Run("filter", "list"));

        return filters.Count > 0 && filters.All(x => x == name);
    }

    /// <summary>
    ///     Reads the received frames of a capture file.
    /// </summary>
    /// <param name="filePath">File of the capture.</param>
    /// <param name="adapters">Network adapters whose frames are returned.</param>
    /// <returns>Received frames, oldest first.</returns>
    public static List<LLDPCDPFrame> ReadFrames(string filePath, IReadOnlyList<LLDPCDPAdapter> adapters)
    {
        List<(int ComponentId, byte[] Data)> packets = [];
        Dictionary<int, int> interfaceIndexes = [];

        using var reader = new EventLogReader(new EventLogQuery(filePath, PathType.FilePath,
            $"*[System[EventID={EventPacket} or EventID={EventComponentProperty}]]"));

        using var packetSelector = new EventLogPropertySelector([
            "Event/EventData/Data[@Name='ComponentId']",
            "Event/EventData/Data[@Name='DirTag']",
            "Event/EventData/Data[@Name='Payload']"
        ]);

        using var propertySelector = new EventLogPropertySelector([
            "Event/EventData/Data[@Name='ComponentId']",
            "Event/EventData/Data[@Name='Type']",
            "Event/EventData/Data[@Name='Value']"
        ]);

        while (reader.ReadEvent() is { } record)
        {
            using (record)
            {
                var isPacket = record.Id == EventPacket;

                var values = ((EventLogRecord)record).GetPropertyValues(isPacket ? packetSelector : propertySelector);

                if (isPacket)
                {
                    if (Convert.ToInt32(values[1]) == DirectionReceived && values[2] is byte[] data)
                        packets.Add((Convert.ToInt32(values[0]), data));
                }
                else if (Convert.ToInt32(values[1]) == PropertyInterfaceIndex)
                {
                    interfaceIndexes[Convert.ToInt32(values[0])] = Convert.ToInt32(values[2]);
                }
            }
        }

        return GetFrames(packets, interfaceIndexes, adapters);
    }

    /// <summary>
    ///     Assigns the packets to the network adapters. A packet can also be captured at a virtual adapter behind the
    ///     physical one (e.g. external Hyper-V switch, team), maybe without its VLAN tag. Only the physical one is used then.
    /// </summary>
    /// <param name="packets">Received packets with the component they were captured at.</param>
    /// <param name="interfaceIndexes">Interface indexes of the components.</param>
    /// <param name="adapters">Network adapters whose frames are returned.</param>
    /// <returns>Frames of the network adapters.</returns>
    public static List<LLDPCDPFrame> GetFrames(IReadOnlyList<(int ComponentId, byte[] Data)> packets,
        IReadOnlyDictionary<int, int> interfaceIndexes, IReadOnlyList<LLDPCDPAdapter> adapters)
    {
        var frames = packets
            .Select(x => (Adapter: adapters.FirstOrDefault(y =>
                interfaceIndexes.TryGetValue(x.ComponentId, out var index) && y.InterfaceIndex == index), x.Data))
            .Where(x => x.Adapter != null)
            .ToList();

        if (packets.Count > 0 && frames.Count == 0)
            Log.Warn($"{packets.Count} packets of the Packet Monitor don't belong to a used network adapter.");

        var hardwareData = frames.Where(x => x.Adapter.IsHardware).Select(x => GetKey(x.Data)).ToHashSet();

        return frames
            .Where(x => x.Adapter.IsHardware || !hardwareData.Contains(GetKey(x.Data)))
            .Select(x => new LLDPCDPFrame(x.Adapter.InterfaceIndex, x.Data))
            .ToList();

        static string GetKey(byte[] data) => Convert.ToHexString(LLDPCDPParser.RemoveVlanTags(data));
    }

    /// <summary>
    ///     Runs a command of the Packet Monitor and throws an exception with its output if it fails.
    /// </summary>
    private static string Run(params string[] arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(
            Path.Combine(Environment.SystemDirectory, "pktmon.exe"), arguments)
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            UseShellExecute = false
        });

        var output = process!.StandardOutput.ReadToEnd();
        process.WaitForExit();

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"pktmon {arguments[0]}: {output.Trim()} ({process.ExitCode})");

        return output;
    }
}
