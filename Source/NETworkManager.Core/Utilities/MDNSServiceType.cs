using System;

namespace NETworkManager.Utilities;

/// <summary>Service types accepted by the multicast DNS-SD browser (local-link discovery only).</summary>
public static class MDNSServiceType
{
    public const string Enumeration = "_services._dns-sd._udp.local.";

    /// <summary>Normalizes a service type, or * for automatic service type enumeration.</summary>
    public static bool TryNormalize(string input, out string serviceType)
    {
        serviceType = null;
        var value = input == null ? null : DNSNameComparer.ToLower(input.Trim().TrimEnd('.'));
        if (value == "*")
        {
            serviceType = value;
            return true;
        }

        if (value == null || value.Length > 90)
            return false;

        // Not only RFC 6335 service names (at most 15 characters, no underscore), devices also advertise others
        if (!RegexHelper.MDNSServiceTypeRegex().IsMatch(value))
            return false;

        serviceType = value.EndsWith(".local", StringComparison.Ordinal) ? value + "." : value + ".local.";
        return true;
    }
}
