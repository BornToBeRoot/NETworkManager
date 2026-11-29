using System;

namespace NETworkManager.Models.Network;

/// <summary>
///     Port profile of the Ping Monitor: a named port of the TCP checks (e.g. "HTTPS" = 443/tcp). The Ping Monitor
///     checks one port per host, so a port profile has one port (other than the port profiles of the Port Scanner).
/// </summary>
public class PingMonitorPortProfileInfo : INamedReference
{
    /// <summary>
    ///     Creates an empty port profile (serializer).
    /// </summary>
    public PingMonitorPortProfileInfo()
    {
    }

    /// <summary>
    ///     Creates a new port profile with a new <see cref="Id" />.
    /// </summary>
    /// <param name="name">Name of the port profile, e.g. "HTTPS".</param>
    /// <param name="port">Port, e.g. 443.</param>
    public PingMonitorPortProfileInfo(string name, int port)
    {
        Id = Guid.NewGuid();
        Name = name;
        Port = port;
    }

    /// <summary>
    ///     Internal ID of the port profile - profiles and groups reference a port profile by it, so a renamed port
    ///     profile is still found. Kept when the port profile is edited.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    ///     Name of the port profile, e.g. "HTTPS".
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    ///     Port of the TCP check (1 - 65535).
    /// </summary>
    public int Port { get; set; }
}
