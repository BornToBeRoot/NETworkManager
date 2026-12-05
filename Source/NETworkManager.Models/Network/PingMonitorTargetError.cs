namespace NETworkManager.Models.Network;

/// <summary>
///     Error of <see cref="PingMonitorTarget.TryResolve" />.
/// </summary>
public enum PingMonitorTargetError
{
    /// <summary>Resolved.</summary>
    None,

    /// <summary>Hosts and URLs without a type (one protocol per command).</summary>
    MixedHostsAndUrls,

    /// <summary>An http(s) URL that is not valid for the HTTP check (e.g. with credentials).</summary>
    InvalidUrl,

    /// <summary>A port with a URL: the port is part of the URL.</summary>
    PortIsPartOfUrl,

    /// <summary>A port with the type icmp.</summary>
    IcmpHasNoPort,

    /// <summary>The type tcp without a port (and no URL with one).</summary>
    MissingPort,

    /// <summary>The port of http / https is not a port or port profile.</summary>
    InvalidPort,

    /// <summary>A range, subnet or exclusion with http / https.</summary>
    HostCantBeUrl,

    /// <summary>An entry with http / https that is neither a host nor a URL (e.g. "server-01:8006").</summary>
    InvalidHost,

    /// <summary>Not a type of <see cref="PingMonitorTarget.Types" />.</summary>
    UnknownType
}
