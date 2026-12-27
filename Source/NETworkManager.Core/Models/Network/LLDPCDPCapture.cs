using System;
using System.Collections.Generic;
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

    private const string SessionName = "NETworkManager_LLDPCDPCapture";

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
    /// <param name="removeOtherSessions">
    ///     Removes capture sessions of other programs. Otherwise, nothing is captured if there are any (see
    ///     <see cref="LLDPCDPCaptureResult.OtherSessions" />).
    /// </param>
    /// <param name="stopToken">Stops the capture.</param>
    /// <returns>Result of the capture. The task doesn't need the thread of the caller to complete.</returns>
    public static Task<LLDPCDPCaptureResult> CaptureAsync(TimeSpan duration, LLDPCDPProtocol protocol,
        bool removeOtherSessions, CancellationToken stopToken)
    {
        return Task.Run(() => Capture(duration, protocol, removeOtherSessions, stopToken), CancellationToken.None);
    }

    private static async Task<LLDPCDPCaptureResult> Capture(TimeSpan duration, LLDPCDPProtocol protocol,
        bool removeOtherSessions, CancellationToken stopToken)
    {
        using var runspace = RunspaceFactory.CreateRunspace();
        runspace.Open();

        Initialize(runspace);

        var adapters = GetAdapters(runspace);

        if (adapters.Count == 0)
            return new LLDPCDPCaptureResult { IsAdapterMissing = true };

        var sessions = GetSessions(runspace);
        var otherSessions = sessions.Where(x => x != SessionName).ToList();

        if (otherSessions.Count > 0 && !removeOtherSessions)
            return new LLDPCDPCaptureResult { OtherSessions = otherSessions };

        // Also the own one, e.g. if the application crashed while capturing
        foreach (var session in sessions)
            RemoveSession(runspace, session);

        var filePath = Path.Combine(Path.GetTempPath(), $"{SessionName}_{Guid.NewGuid():N}.etl");

        try
        {
            StartSession(runspace, filePath, protocol, adapters);

            try
            {
                await Task.Delay(duration, stopToken);
            }
            catch (OperationCanceledException)
            {
                // Stopped: return the packets captured so far
            }

            Invoke(runspace, "param($Name) Stop-NetEventSession -Name $Name", ("Name", SessionName));

            return new LLDPCDPCaptureResult { Packages = GetPackages(ReadFrames(filePath), adapters) };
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

        var neighbors = frames
            .Where(x => LLDPCDPParser.GetProtocol(x.Data) != null)
            .GroupBy(x => (x.InterfaceIndex, LLDPCDPParser.GetProtocol(x.Data), Convert.ToHexString(x.Data, 6, 6)));

        foreach (var neighbor in neighbors)
        {
            var adapter = adapters.FirstOrDefault(x => x.InterfaceIndex == neighbor.Key.InterfaceIndex);

            var infos = neighbor.Select(x => LLDPCDPParser.Parse(x.Data, adapter?.Name, adapter?.Description)).ToList();

            packages.Add(infos.LastOrDefault(x => x.TimeToLive != "0") ?? infos[^1]);
        }

        return packages;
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
        return Invoke(runspace, "Get-NetAdapter | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceType -eq 6 }")
            .Select(x => new LLDPCDPAdapter(
                Convert.ToInt32(x.Properties["InterfaceIndex"].Value.ToString()),
                x.Properties["Name"]?.Value?.ToString(),
                x.Properties["InterfaceDescription"]?.Value?.ToString()))
            .ToList();
    }

    private static List<string> GetSessions(Runspace runspace)
    {
        return Invoke(runspace, "Get-NetEventSession | ForEach-Object { $_.Name }").Select(x => x.ToString()).ToList();
    }

    private static void StartSession(Runspace runspace, string filePath, LLDPCDPProtocol protocol,
        IReadOnlyList<LLDPCDPAdapter> adapters)
    {
        Invoke(runspace,
            "param($Name, $Path) New-NetEventSession -Name $Name -LocalFilePath $Path -CaptureMode SaveToFile | Out-Null",
            ("Name", SessionName), ("Path", filePath));

        Invoke(runspace,
            "param($Name, $Addresses) Add-NetEventPacketCaptureProvider -SessionName $Name -TruncationLength 0 " +
            "-CaptureType Physical -LinkLayerAddress $Addresses | Out-Null",
            ("Name", SessionName), ("Addresses", GetDestinationAddresses(protocol)));

        var addedAdapters = 0;

        foreach (var adapter in adapters)
        {
            try
            {
                Invoke(runspace, "param($Name) Add-NetEventNetworkAdapter -Name $Name -PromiscuousMode $true | Out-Null",
                    ("Name", adapter.Name));

                addedAdapters++;
            }
            // Only an error if it was the last one, the others can still be used
            catch (Exception ex) when (addedAdapters > 0 || adapter != adapters[^1])
            {
                Log.Warn($"Network adapter \"{adapter.Name}\" can't be captured: {ex.Message}");
            }
        }

        Invoke(runspace, "param($Name) Start-NetEventSession -Name $Name", ("Name", SessionName));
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
