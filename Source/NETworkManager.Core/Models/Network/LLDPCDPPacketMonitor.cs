using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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
    ///     Event with a binary property of a component (e.g. a network adapter), written when the capture is stopped.
    /// </summary>
    private const int EventComponentProperty = 70;

    private const int PropertyMACAddress = 6;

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
        var filters = FilterRegex().Matches(filterList).Select(x => x.Groups[1].Value).ToList();

        if (filters.Count > 0)
            return !filters.All(isLeftover);

        return IsRunning(status);
    }

    private static bool IsRunning(string status)
    {
        // Only one line (localized) if it isn't running
        return status.Split('\n').Count(x => !string.IsNullOrWhiteSpace(x)) > 1;
    }

    /// <summary>
    ///     Starts the capture, if the Packet Monitor isn't used by another program or another instance of the
    ///     application. <see cref="Stop" /> and <see cref="RemoveFilters" /> (or <see cref="Reset" />) must be called
    ///     afterwards.
    /// </summary>
    /// <param name="name">Name of the filters.</param>
    /// <param name="filePath">File the packets are written to.</param>
    /// <param name="destinationAddresses">Destination MAC addresses of the packets.</param>
    /// <param name="isLeftover">Checks if a filter with the name was left by this application, e.g. after a crash.</param>
    /// <returns>False if the Packet Monitor is in use, it isn't changed then.</returns>
    public static bool TryStart(string name, string filePath, IEnumerable<string> destinationAddresses,
        Func<string, bool> isLeftover)
    {
        var filterList = Run("filter", "list");

        if (IsInUse(filterList, Run("status"), isLeftover))
            return false;

        // Left by this application
        if (FilterRegex().IsMatch(filterList))
            Reset();

        try
        {
            foreach (var address in destinationAddresses)
                Run("filter", "add", name, "-m", address);

            Run("start", "--capture", "--comp", "nics", "--pkt-size", "0", "--file-name", filePath);
        }
        catch
        {
            // Don't stop it, another program may have started it in the meantime
            RemoveFilters();
            throw;
        }

        return true;
    }

    /// <summary>
    ///     Stops the capture, the file can be read afterwards.
    /// </summary>
    public static void Stop()
    {
        Run("stop");
    }

    /// <summary>
    ///     Stops the capture, if it is still running, and removes all filters. Errors are only logged, so they don't
    ///     replace the result or the error of the capture.
    /// </summary>
    public static void Reset()
    {
        try
        {
            if (IsRunning(Run("status")))
                Stop();
        }
        catch (Exception ex)
        {
            Log.Error("Packet Monitor could not be stopped", ex);
        }

        RemoveFilters();
    }

    /// <summary>
    ///     Removes all filters. An error is only logged.
    /// </summary>
    public static void RemoveFilters()
    {
        try
        {
            Run("filter", "remove");
        }
        catch (Exception ex)
        {
            Log.Error("Filters of the Packet Monitor could not be removed", ex);
        }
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
        Dictionary<int, string> macAddresses = [];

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
                else if (Convert.ToInt32(values[1]) == PropertyMACAddress && values[2] is byte[] macAddress)
                {
                    macAddresses[Convert.ToInt32(values[0])] = Convert.ToHexString(macAddress);
                }
            }
        }

        return GetFrames(packets, macAddresses, adapters);
    }

    /// <summary>
    ///     Assigns the packets to the network adapters. A packet is captured at several components, only the ones of the
    ///     network adapters are used.
    /// </summary>
    /// <param name="packets">Received packets with the component they were captured at.</param>
    /// <param name="macAddresses">MAC addresses of the components, without separators.</param>
    /// <param name="adapters">Network adapters whose frames are returned.</param>
    /// <returns>Frames of the network adapters.</returns>
    public static List<LLDPCDPFrame> GetFrames(IReadOnlyList<(int ComponentId, byte[] Data)> packets,
        IReadOnlyDictionary<int, string> macAddresses, IReadOnlyList<LLDPCDPAdapter> adapters)
    {
        // The virtual adapter of an external Hyper-V switch has the MAC address of the physical one
        var interfaceIndexes = adapters
            .Where(x => !string.IsNullOrEmpty(x.MACAddress))
            .OrderByDescending(x => x.IsHardware)
            .DistinctBy(x => x.MACAddress)
            .ToDictionary(x => x.MACAddress.Replace("-", "").ToUpperInvariant(), x => x.InterfaceIndex);

        List<LLDPCDPFrame> frames = [];

        foreach (var (componentId, data) in packets)
        {
            if (macAddresses.TryGetValue(componentId, out var macAddress) &&
                interfaceIndexes.TryGetValue(macAddress, out var interfaceIndex))
                frames.Add(new LLDPCDPFrame(interfaceIndex, data));
        }

        if (packets.Count > 0 && frames.Count == 0)
            Log.Warn($"{packets.Count} packets of the Packet Monitor don't belong to a used network adapter.");

        return frames;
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
