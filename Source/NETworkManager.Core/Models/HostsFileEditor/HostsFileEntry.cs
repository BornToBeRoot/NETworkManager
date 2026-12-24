using NETworkManager.Utilities;

namespace NETworkManager.Models.HostsFileEditor;

/// <summary>
/// Class that represents a single entry in the hosts file.
/// </summary>
public class HostsFileEntry
{
    /// <summary>
    /// Indicates whether the entry is enabled or not.
    /// </summary>
    public bool IsEnabled { get; init; }

    /// <summary>
    /// IP address of the host.
    /// </summary>
    public string IPAddress { get; init; }

    /// <summary>
    /// Host name(s) of the host. Multiple host names are separated by a
    /// space (equal to the hosts file format).
    /// </summary>
    public string Hostname { get; init; }

    /// <summary>
    /// Comment of the host.
    /// </summary>
    public string Comment { get; init; }

    /// <summary>
    /// Line of the entry in the hosts file.
    /// </summary>
    public string Line { get; init; }

    /// <summary>
    /// Number of the line in the hosts file (starting with 0) when it was read, -1 for a new entry.
    /// </summary>
    public int LineNumber { get; init; } = -1;

    /// <summary>
    /// Host for the "Open in" menu: the IP address and the first hostname.
    /// </summary>
    public OpenInTarget OpenInTarget => OpenInTarget.FromHost(Hostname.Split(' ')[0]) with { IPAddress = IPAddress };

    /// <summary>
    /// Compares the IP addresses of two entries by their value (not as text), e.g. to sort them. Invalid ones are first.
    /// </summary>
    public static int CompareIPAddresses(HostsFileEntry x, HostsFileEntry y)
    {
        var isXValid = System.Net.IPAddress.TryParse(x.IPAddress, out var xIPAddress);
        var isYValid = System.Net.IPAddress.TryParse(y.IPAddress, out var yIPAddress);

        if (isXValid && isYValid)
            return IPAddressHelper.CompareIPAddresses(xIPAddress, yIPAddress);

        return isXValid == isYValid
            ? string.CompareOrdinal(x.IPAddress, y.IPAddress)
            : isXValid.CompareTo(isYValid);
    }

    /// <summary>
    /// Creates a new instance of <see cref="HostsFileEntry" />.
    /// </summary>
    public HostsFileEntry()
    {

    }

    /// <summary>
    /// Creates a new instance of <see cref="HostsFileEntry" /> with parameters.
    /// </summary>
    /// <param name="isEnabled">Indicates whether the entry is enabled or not.</param>
    /// <param name="ipAddress">IP address of the host.</param>
    /// <param name="hostname">Host name(s) of the host.</param>
    /// <param name="comment">Comment of the host.</param>
    public HostsFileEntry(bool isEnabled, string ipAddress, string hostname, string comment)
    {
        IsEnabled = isEnabled;
        IPAddress = ipAddress;
        Hostname = HostsFileContent.NormalizeHostnames(hostname);
        Comment = comment?.Trim();

        var line = isEnabled ? "" : "# ";

        line += $"{ipAddress}    {Hostname}";

        if (!string.IsNullOrEmpty(Comment))
            line += $"        # {Comment}";

        Line = line;
    }

    /// <summary>
    /// Creates a new instance of <see cref="HostsFileEntry" /> with parameters.
    /// </summary>
    /// <param name="isEnabled">Indicates whether the entry is enabled or not.</param>
    /// <param name="ipAddress">IP address of the host.</param>
    /// <param name="hostname">Host name(s) of the host.</param>
    /// <param name="comment">Comment of the host.</param>
    /// <param name="line">Line of the entry in the hosts file.</param>
    /// <param name="lineNumber">Number of the line in the hosts file (starting with 0).</param>
    public HostsFileEntry(bool isEnabled, string ipAddress, string hostname, string comment, string line,
        int lineNumber = -1)
    {
        IsEnabled = isEnabled;
        IPAddress = ipAddress;
        Hostname = hostname;
        Comment = comment;
        Line = line;
        LineNumber = lineNumber;
    }

    /// <summary>
    /// Overrides the ToString method to return the line of the entry in the hosts file.
    /// </summary>
    /// <returns>Line of the entry in the hosts file.</returns>
    public override string ToString()
    {
        return Line;
    }
}
