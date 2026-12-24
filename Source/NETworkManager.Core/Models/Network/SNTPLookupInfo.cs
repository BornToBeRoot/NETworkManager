using System.Net;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

public class SNTPLookupInfo
{
    /// <summary>
    ///     Creates a new instance of <see cref="SNTPLookupInfo" /> with the specified parameters.
    /// </summary>
    /// <param name="server">SNTP server used for the lookup.</param>
    /// <param name="ipAddress">IP address of the SNTP server.</param>
    /// <param name="port">Port of the SNTP server.</param>
    /// <param name="dateTime">Date and time received from the SNTP server.</param>
    public SNTPLookupInfo(string server, IPAddress ipAddress, int port, SNTPDateTime dateTime)
    {
        Server = server;
        IPAddress = ipAddress;
        Port = port;
        DateTime = dateTime;
    }

    /// <summary>
    ///     SNTP server used for the lookup.
    /// </summary>
    public string Server { get; }

    /// <summary>
    ///     IP address of the SNTP server.
    /// </summary>
    public IPAddress IPAddress { get; }

    /// <summary>
    ///     Port of the SNTP server.
    /// </summary>
    public int Port { get; }

    /// <summary>
    ///     IP endpoint of the SNTP server (e.g. "1.2.3.4:123" or "[2001:db8::1]:123").
    /// </summary>
    public string IPEndPoint => new IPEndPoint(IPAddress, Port).ToString();

    /// <summary>
    ///     Date and time received from the SNTP server.
    /// </summary>
    public SNTPDateTime DateTime { get; }

    /// <summary>
    ///     Server that can be opened in another tool ("Open in" context menu).
    /// </summary>
    public OpenInTarget OpenInTarget => OpenInTarget.FromHost(Server) with { IPAddress = IPAddress.ToString() };

    /// <summary>
    ///     Compares the IP endpoints of two results: by IP address, then by port.
    /// </summary>
    /// <param name="x">First result.</param>
    /// <param name="y">Second result.</param>
    /// <returns>0 if the IP endpoints are equal, otherwise a negative or positive value.</returns>
    public static int CompareIPEndPoints(SNTPLookupInfo x, SNTPLookupInfo y)
    {
        var result = IPAddressHelper.CompareIPAddresses(x.IPAddress, y.IPAddress);

        return result != 0 ? result : x.Port.CompareTo(y.Port);
    }
}