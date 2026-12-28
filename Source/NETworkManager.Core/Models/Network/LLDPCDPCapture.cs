using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Management.Automation;
using System.Management.Automation.Runspaces;
using System.Threading;
using System.Threading.Tasks;
using log4net;
using SMA = System.Management.Automation;

namespace NETworkManager.Models.Network;

/// <summary>
///     Captures LLDP and CDP packets with a capture session of Windows (NetEventPacketCapture), which is controlled by
///     PowerShell. The packets are written to a temporary file and read after the capture. Requires administrator
///     rights.
/// </summary>
public static class LLDPCDPCapture
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(LLDPCDPCapture));

    /// <summary>
    ///     The name of a session contains the process ID, several instances of the application can be open.
    /// </summary>
    private const string SessionNamePrefix = "NETworkManager_LLDPCDPCapture_";

    private static readonly string SessionName = SessionNamePrefix + Environment.ProcessId;

    /// <summary>
    ///     Keyword of the packets that were sent by this computer (Microsoft-Windows-NDIS-PacketCapture).
    /// </summary>
    private const long KeywordSendPath = 0x100000000;

    /// <summary>
    ///     Captures packets until the duration is over or the capture is stopped. The packets captured so far are
    ///     returned in both cases. The capture session and the temporary file are always removed.
    /// </summary>
    /// <param name="duration">Duration of the capture.</param>
    /// <param name="protocol">Protocol to capture.</param>
    /// <param name="sessionsToRemove">
    ///     Capture sessions of other programs that can be removed. Nothing is captured if there are others (see
    ///     <see cref="LLDPCDPCaptureResult.OtherSessions" />).
    /// </param>
    /// <param name="stopToken">Stops the capture.</param>
    /// <returns>Result of the capture. The task doesn't need the thread of the caller to complete.</returns>
    public static Task<LLDPCDPCaptureResult> CaptureAsync(TimeSpan duration, LLDPCDPProtocol protocol,
        IReadOnlyCollection<string> sessionsToRemove, CancellationToken stopToken)
    {
        return Task.Run(() => Capture(duration, protocol, sessionsToRemove, stopToken), CancellationToken.None);
    }

    private static async Task<LLDPCDPCaptureResult> Capture(TimeSpan duration, LLDPCDPProtocol protocol,
        IReadOnlyCollection<string> sessionsToRemove, CancellationToken stopToken)
    {
        using var runspace = RunspaceFactory.CreateRunspace();
        runspace.Open();

        Initialize(runspace);

        var adapters = GetAdapters(runspace);

        // Virtual adapters (e.g. of Hyper-V or WSL) are always connected, also without a cable
        if (!adapters.Any(x => x.IsHardware))
            return new LLDPCDPCaptureResult { IsAdapterMissing = true };

        var sessions = GetSessions(runspace);
        var otherSessions = sessions.Where(x => !IsLeftoverSession(x, Environment.ProcessId, IsInstanceRunning)).ToList();

        // Stopped while PowerShell was started: don't change anything
        if (stopToken.IsCancellationRequested)
            return new LLDPCDPCaptureResult();

        if (otherSessions.Except(sessionsToRemove).Any())
            return new LLDPCDPCaptureResult { OtherSessions = otherSessions };

        // Also the leftover ones, e.g. if the application crashed while capturing
        foreach (var session in sessions)
            RemoveSession(runspace, session);

        var filePath = Path.Combine(Path.GetTempPath(), $"{SessionName}_{Guid.NewGuid():N}.etl");

        try
        {
            var warnings = StartSession(runspace, filePath, protocol, adapters);

            try
            {
                await Task.Delay(duration, stopToken);
            }
            catch (OperationCanceledException)
            {
                // Stopped: return the packets captured so far
            }

            Invoke(runspace, "param($Name) Stop-NetEventSession -Name $Name", ("Name", SessionName));

            return new LLDPCDPCaptureResult
            {
                Packages = GetPackages(ReadFrames(filePath), adapters),
                Warnings = warnings
            };
        }
        finally
        {
            Cleanup(runspace, filePath);
        }
    }

    /// <summary>
    ///     Gets the neighbors from the captured frames: one per network adapter, protocol and source address. The latest
    ///     frame of a neighbor is used, but not one that ends LLDP (time to live 0, without details) if there is another.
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

            var infos = neighbor.Select(x => LLDPCDPParser.Parse(x.Data, adapter?.Name, adapter?.Description)).ToList();

            var package = infos.LastOrDefault(x => x.TimeToLive != "0") ?? infos[^1];
            package.LocalInterfaceIndex = neighbor.Key.InterfaceIndex;

            packages.Add(package);
        }

        return packages;
    }

    /// <summary>
    ///     Checks if a capture session was left by this application, e.g. after a crash, and can be removed without
    ///     asking. The session of another instance that is still running can't.
    /// </summary>
    /// <param name="name">Name of the capture session.</param>
    /// <param name="processId">ID of this process.</param>
    /// <param name="isInstanceRunning">Checks if an instance of the application with the process ID is running.</param>
    /// <returns>True if the capture session is a leftover.</returns>
    public static bool IsLeftoverSession(string name, int processId, Func<int, bool> isInstanceRunning)
    {
        return name.StartsWith(SessionNamePrefix, StringComparison.Ordinal) &&
               int.TryParse(name[SessionNamePrefix.Length..], out var id) &&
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

    #region Capture session

    private static void Initialize(Runspace runspace)
    {
        // Fails if the execution policy is set by a group policy. The modules of Windows can usually be loaded anyway.
        try
        {
            Invoke(runspace, "Set-ExecutionPolicy -ExecutionPolicy Bypass -Scope Process");
        }
        catch (Exception ex)
        {
            Log.Warn($"Execution policy could not be set: {ex.Message}");
        }

        Invoke(runspace, "Import-Module NetAdapter, NetEventPacketCapture -ErrorAction Stop");
    }

    /// <summary>
    ///     Gets the connected Ethernet adapters, also virtual ones (e.g. teamed adapters, Hyper-V).
    /// </summary>
    private static List<LLDPCDPAdapter> GetAdapters(Runspace runspace)
    {
        // Select-Object: some properties (e.g. MacAddress) are scripts, which can only be read while the pipeline runs
        return Invoke(runspace,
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

    private static List<string> GetSessions(Runspace runspace)
    {
        return Invoke(runspace, "Get-NetEventSession | ForEach-Object { $_.Name }").Select(x => x.ToString()).ToList();
    }

    /// <summary>
    ///     Creates and starts the capture session.
    /// </summary>
    /// <returns>Errors of the network adapters that can't be captured.</returns>
    private static List<string> StartSession(Runspace runspace, string filePath, LLDPCDPProtocol protocol,
        IReadOnlyList<LLDPCDPAdapter> adapters)
    {
        Invoke(runspace,
            "param($Name, $Path) New-NetEventSession -Name $Name -LocalFilePath $Path -CaptureMode SaveToFile | Out-Null",
            ("Name", SessionName), ("Path", filePath));

        Invoke(runspace,
            "param($Name, $Addresses) Add-NetEventPacketCaptureProvider -SessionName $Name -TruncationLength 0 " +
            "-CaptureType Physical -LinkLayerAddress $Addresses | Out-Null",
            ("Name", SessionName), ("Addresses", GetDestinationAddresses(protocol)));

        List<string> errors = [];
        var isHardwareAdded = false;

        foreach (var adapter in adapters)
        {
            try
            {
                Invoke(runspace, "param($Name) Add-NetEventNetworkAdapter -Name $Name -PromiscuousMode $true | Out-Null",
                    ("Name", adapter.Name));

                isHardwareAdded |= adapter.IsHardware;
            }
            // The others can still be used
            catch (Exception ex)
            {
                Log.Warn($"Network adapter \"{adapter.Name}\" can't be captured: {ex.Message}");

                errors.Add($"{adapter.Name}: {ex.Message}");
            }
        }

        // The packets of the switch are not received with virtual adapters only
        if (!isHardwareAdded)
            throw new InvalidOperationException(string.Join(Environment.NewLine, errors));

        Invoke(runspace, "param($Name) Start-NetEventSession -Name $Name", ("Name", SessionName));

        return errors;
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

    private static void RemoveSession(Runspace runspace, string name)
    {
        Invoke(runspace,
            "param($Name) Get-NetEventSession | Where-Object { $_.Name -eq $Name } | ForEach-Object { " +
            "if ($_.SessionStatus -eq 'Running') { $_ | Stop-NetEventSession }; $_ | Remove-NetEventSession }",
            ("Name", name));
    }

    /// <summary>
    ///     Removes the capture session and the file. An error is only logged, so it doesn't replace the result or the
    ///     error of the capture.
    /// </summary>
    private static void Cleanup(Runspace runspace, string filePath)
    {
        try
        {
            RemoveSession(runspace, SessionName);
        }
        catch (Exception ex)
        {
            Log.Error("Capture session could not be removed", ex);
        }

        try
        {
            File.Delete(filePath);
        }
        catch (Exception ex)
        {
            Log.Error($"Capture file \"{filePath}\" could not be deleted", ex);
        }
    }

    /// <summary>
    ///     Runs a script and throws an exception with all errors. The values are passed as parameters, not as part of the
    ///     script.
    /// </summary>
    private static ICollection<PSObject> Invoke(Runspace runspace, string script,
        params (string Name, object Value)[] parameters)
    {
        using var ps = SMA.PowerShell.Create();
        ps.Runspace = runspace;
        ps.AddScript(script, true);

        foreach (var (name, value) in parameters)
            ps.AddParameter(name, value);

        var results = ps.Invoke();

        if (ps.Streams.Error.Count > 0)
            throw new InvalidOperationException(string.Join(Environment.NewLine, ps.Streams.Error.Select(x => x.ToString())));

        return results;
    }

    #endregion

    #region Capture file

    /// <summary>
    ///     Reads the received frames of a capture file.
    /// </summary>
    private static List<LLDPCDPFrame> ReadFrames(string filePath)
    {
        List<LLDPCDPFrame> frames = [];

        // Event 1001: captured packet
        using var reader = new EventLogReader(new EventLogQuery(filePath, PathType.FilePath, "*[System[EventID=1001]]"));

        using var selector = new EventLogPropertySelector([
            "Event/EventData/Data[@Name='MiniportIfIndex']",
            "Event/EventData/Data[@Name='Fragment']"
        ]);

        while (reader.ReadEvent() is { } record)
        {
            using (record)
            {
                if ((record.Keywords & KeywordSendPath) != 0)
                    continue;

                var values = ((EventLogRecord)record).GetPropertyValues(selector);

                if (values[1] is byte[] data)
                    frames.Add(new LLDPCDPFrame(Convert.ToInt32(values[0]), data));
            }
        }

        return frames;
    }

    #endregion
}
