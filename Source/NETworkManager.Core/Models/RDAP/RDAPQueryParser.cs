using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace NETworkManager.Models.RDAP;

/// <summary>
///     Validates and normalizes user input into an <see cref="RDAPQuery" /> (RFC 9082).
/// </summary>
public static partial class RDAPQueryParser
{
    // Without leading zeros, IPAddress.TryParse would read such octets as octal numbers ("010" = 8).
    [GeneratedRegex(@"^(0|[1-9]\d{0,2})(\.(0|[1-9]\d{0,2})){3}$")]
    private static partial Regex IPv4AddressRegex();

    [GeneratedRegex(@"^(?:as)?\s*(\d+)(?:\.(\d+))?$", RegexOptions.IgnoreCase)]
    private static partial Regex ASNRegex();

    private static readonly IdnMapping IdnMapping = new() { UseStd3AsciiRules = true };

    /// <summary>
    ///     Parses the input for the given query type.
    /// </summary>
    /// <param name="type">Type of the query. <see cref="RDAPQueryType.Auto" /> detects the type from the input.</param>
    /// <param name="input">User input.</param>
    /// <param name="query">Normalized query if the input is valid.</param>
    /// <returns><see cref="RDAPQueryParseError.None" /> if the input is valid, otherwise the error.</returns>
    public static RDAPQueryParseError TryParse(RDAPQueryType type, string input, out RDAPQuery query)
    {
        query = null;

        input = NormalizeSeparators(input);

        if (string.IsNullOrEmpty(input))
            return GetError(type);

        var parseType = type == RDAPQueryType.Auto ? DetectType(input) : type;

        query = parseType switch
        {
            RDAPQueryType.Domain => ParseDomain(input),
            RDAPQueryType.Nameserver => ParseNameserver(input),
            RDAPQueryType.TLD => ParseTLD(input),
            RDAPQueryType.IPAddress => ParseIPAddress(input),
            RDAPQueryType.ASN => ParseASN(input),
            RDAPQueryType.Entity => ParseEntity(input),
            _ => null
        };

        return query == null ? GetError(type) : RDAPQueryParseError.None;
    }

    /// <summary>
    ///     Detects the query type of an input without a type (e.g. data redirected from another tool): IP address or
    ///     CIDR, AS number ("AS15169", "15169", "1.10"), TLD (single label), entity handle (single label with a hyphen,
    ///     e.g. "ORG-RIEN1-RIPE"), otherwise domain. The detected type is not validated, use
    ///     <see cref="TryParse" /> for that.
    /// </summary>
    /// <param name="input">User input.</param>
    /// <returns>Detected query type.</returns>
    public static RDAPQueryType DetectType(string input)
    {
        input = NormalizeSeparators(input) ?? string.Empty;

        if (ParseIPAddress(input) != null)
            return RDAPQueryType.IPAddress;

        // Digits only or with "AS" prefix. Asdot ("1.10") is also numeric, a TLD is never numeric.
        if (ASNRegex().IsMatch(input))
            return RDAPQueryType.ASN;

        var label = input.Trim('.');

        if (!label.Contains('.'))
            return label.Contains('-') && !label.StartsWith("xn--", StringComparison.OrdinalIgnoreCase)
                ? RDAPQueryType.Entity
                : RDAPQueryType.TLD;

        return RDAPQueryType.Domain;
    }

    /// <summary>
    ///     Trims the input and replaces the other label separators of internationalized domain names (RFC 3490 3.1:
    ///     ideographic, fullwidth and halfwidth full stop) with a dot.
    /// </summary>
    private static string NormalizeSeparators(string input)
    {
        return input?.Trim().Replace('\u3002', '.').Replace('\uFF0E', '.').Replace('\uFF61', '.');
    }

    private static RDAPQueryParseError GetError(RDAPQueryType type)
    {
        return type switch
        {
            RDAPQueryType.Auto => RDAPQueryParseError.InvalidQuery,
            RDAPQueryType.Domain => RDAPQueryParseError.InvalidDomain,
            RDAPQueryType.Nameserver => RDAPQueryParseError.InvalidNameserver,
            RDAPQueryType.TLD => RDAPQueryParseError.InvalidTLD,
            RDAPQueryType.IPAddress => RDAPQueryParseError.InvalidIPAddress,
            RDAPQueryType.ASN => RDAPQueryParseError.InvalidASN,
            _ => RDAPQueryParseError.InvalidEntity
        };
    }

    /// <summary>
    ///     Converts a domain name (A-labels or U-labels) to its lowercase A-label form.
    ///     The whole name is converted, since RFC 9082 3.1.3 discourages mixing A-labels and U-labels.
    /// </summary>
    private static string ToALabel(string domain)
    {
        try
        {
            return IdnMapping.GetAscii(domain).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    ///     A top-level domain is never all-numeric (RFC 3696 2), so inputs like "8.8.8.8" or "13335" are rejected as
    ///     domain or TLD.
    /// </summary>
    private static bool HasNumericTLD(string domain)
    {
        return domain[(domain.LastIndexOf('.') + 1)..].All(char.IsAsciiDigit);
    }

    /// <summary>
    ///     Hosts and service names below a registered domain may contain underscores (e.g. "_dmarc.example.com"), the
    ///     registered domain itself may not.
    /// </summary>
    private static string ToALabelWithUnderscores(string domain)
    {
        // Same length and separators, so the domain is only invalid because of something else.
        if (ToALabel(domain.Replace('_', 'a')) == null)
            return null;

        var labels = domain.Split('.').Select(x => x.Contains('_') ? x.ToLowerInvariant() : ToALabel(x)).ToList();

        if (labels.Any(x => x == null || x.Any(c => !char.IsAscii(c))))
            return null;

        var name = string.Join('.', labels);

        return PublicSuffixList.GetRegisteredDomain(name)?.Contains('_') == false ? name : null;
    }

    private static RDAPQuery ParseDomain(string input)
    {
        var name = input.Trim('.');
        var domain = name.Contains('_') ? ToALabelWithUnderscores(name) : ToALabel(name);

        if (string.IsNullOrEmpty(domain) || HasNumericTLD(domain))
            return null;

        // A single label is a TLD, which is only served by the IANA root zone RDAP server.
        if (!domain.Contains('.'))
            return CreateTLDQuery(domain);

        return new RDAPQuery
        {
            Type = RDAPQueryType.Domain,
            Value = domain,
            DomainName = domain,
            PathSegment = $"domain/{domain}"
        };
    }

    /// <summary>
    ///     Gets the query for the registered domain of a domain query, if the domain is a subdomain (e.g. "bbc.co.uk" for
    ///     "www.bbc.co.uk", see <see cref="PublicSuffixList" />). Registries only know registered domains and answer a
    ///     subdomain with 404 (e.g. Verisign, Nominet) or 400 (e.g. PIR, Identity Digital, SWITCH, auDA).
    /// </summary>
    /// <param name="query">Domain query.</param>
    /// <returns>Query for the registered domain, or null if the domain is a registered domain or a public suffix.</returns>
    public static RDAPQuery GetRegisteredDomain(RDAPQuery query)
    {
        if (query.Type != RDAPQueryType.Domain)
            return null;

        // Reverse zones are registered at any level.
        if (query.DomainName.EndsWith(".arpa", StringComparison.Ordinal))
            return null;

        // .name domains are also registered at the third level (e.g. "john.smith.name"), see GetSecondLevelNameDomain.
        if (query.DomainName.EndsWith(".name", StringComparison.Ordinal))
        {
            var labels = query.DomainName.Split('.');

            return labels.Length > 3 ? ParseDomain(string.Join('.', labels[^3..])) : null;
        }

        var registeredDomain = PublicSuffixList.GetRegisteredDomain(query.DomainName);

        return registeredDomain == null || registeredDomain == query.DomainName ? null : ParseDomain(registeredDomain);
    }

    /// <summary>
    ///     Gets the query for the second level of a third-level .name domain (e.g. "example.name" for
    ///     "www.example.name"). Only the registry knows which of them is registered, so it is queried if the third level
    ///     isn't found.
    /// </summary>
    /// <param name="query">Domain query.</param>
    /// <returns>Query for the second level, or null for all other domains.</returns>
    public static RDAPQuery GetSecondLevelNameDomain(RDAPQuery query)
    {
        return query.Type == RDAPQueryType.Domain && query.DomainName.Split('.') is [_, var name, "name"]
            ? ParseDomain($"{name}.name")
            : null;
    }

    /// <summary>
    ///     Gets the network of a reverse zone, e.g. 192.0.2.0/24 for "2.0.192.in-addr.arpa".
    /// </summary>
    /// <param name="domain">Domain name in lowercase A-label form.</param>
    /// <param name="address">Network address.</param>
    /// <param name="prefixLength">Prefix length.</param>
    /// <returns>True if the domain is a reverse zone of a network.</returns>
    public static bool TryParseReverseZone(string domain, out IPAddress address, out int prefixLength)
    {
        address = null;
        prefixLength = 0;

        var labels = domain.Split('.');

        if (labels.Length < 3 || labels[^1] != "arpa" || labels[^2] is not ("in-addr" or "ip6"))
            return false;

        var isIPv4 = labels[^2] == "in-addr";
        var bytes = new byte[isIPv4 ? 4 : 16];
        var bitsPerLabel = isIPv4 ? 8 : 4;

        // The labels are in reverse order. Labels below the address (e.g. "0-127" of a delegated part) are ignored.
        foreach (var label in labels[..^2].Reverse())
        {
            if (prefixLength == bytes.Length * 8 ||
                !byte.TryParse(label, isIPv4 ? NumberStyles.None : NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out var value) ||
                !isIPv4 && label.Length != 1)
                break;

            bytes[prefixLength / 8] |= (byte)(isIPv4 || prefixLength % 8 != 0 ? value : value << 4);
            prefixLength += bitsPerLabel;
        }

        if (prefixLength == 0)
            return false;

        address = new IPAddress(bytes);

        return true;
    }

    /// <summary>
    ///     Parses a nameserver (host name with at least two labels, RFC 9082 3.1.4).
    /// </summary>
    private static RDAPQuery ParseNameserver(string input)
    {
        var name = ToALabel(input.Trim('.'));

        if (string.IsNullOrEmpty(name) || !name.Contains('.') || HasNumericTLD(name))
            return null;

        return new RDAPQuery
        {
            Type = RDAPQueryType.Nameserver,
            Value = name,
            DomainName = name,
            PathSegment = $"nameserver/{name}"
        };
    }

    private static RDAPQuery ParseTLD(string input)
    {
        // rdap.iana.org returns 400 for ".de", so the leading dot must be removed.
        var tld = ToALabel(input.Trim('.'));

        if (string.IsNullOrEmpty(tld) || tld.Contains('.') || HasNumericTLD(tld))
            return null;

        return CreateTLDQuery(tld);
    }

    private static RDAPQuery CreateTLDQuery(string tld)
    {
        return new RDAPQuery
        {
            Type = RDAPQueryType.TLD,
            Value = tld,
            DomainName = tld,
            PathSegment = $"domain/{tld}"
        };
    }

    private static RDAPQuery ParseIPAddress(string input)
    {
        var parts = input.Split('/');

        if (parts.Length > 2)
            return null;

        // Zone IDs (e.g. fe80::1%eth0) must not be sent in RDAP queries (RFC 9082 3.1.1). They are only meaningful on
        // the local host and irrelevant for the registration data, so they are removed instead of rejecting the input
        // (link-local addresses are often copied with a zone ID, e.g. from ipconfig).
        var addressPart = parts[0].Split('%')[0];

        // IPAddress.TryParse also accepts shortened IPv4 forms like "1" or "1.2", which are not valid here.
        if (!addressPart.Contains(':') && !IPv4AddressRegex().IsMatch(addressPart))
            return null;

        if (!IPAddress.TryParse(addressPart, out var ipAddress))
            return null;

        var isMapped = ipAddress.IsIPv4MappedToIPv6;

        if (isMapped)
            ipAddress = ipAddress.MapToIPv4();

        int? prefixLength = null;

        if (parts.Length == 2)
        {
            if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var length))
                return null;

            // The first 96 bits of an IPv4-mapped address (::ffff:0:0/96) are not part of the IPv4 address.
            if (isMapped)
                length -= 96;

            if (length < 0 || length > (ipAddress.AddressFamily == AddressFamily.InterNetwork ? 32 : 128))
                return null;

            prefixLength = length;
            ipAddress = GetNetworkAddress(ipAddress, length);
        }

        var value = prefixLength == null ? ipAddress.ToString() : $"{ipAddress}/{prefixLength}";

        return new RDAPQuery
        {
            Type = RDAPQueryType.IPAddress,
            Value = value,
            IPAddress = ipAddress,
            PrefixLength = prefixLength,
            // CIDR is sent as two literal path segments, not as one URL-encoded token (RFC 9082 3.1.1).
            PathSegment = $"ip/{value}"
        };
    }

    /// <summary>
    ///     Clears all host bits of the address for the given prefix length.
    /// </summary>
    private static IPAddress GetNetworkAddress(IPAddress ipAddress, int prefixLength)
    {
        var bytes = ipAddress.GetAddressBytes();

        for (var i = 0; i < bytes.Length; i++)
        {
            var bits = Math.Clamp(prefixLength - i * 8, 0, 8);

            bytes[i] &= (byte)(0xFF << (8 - bits));
        }

        return new IPAddress(bytes);
    }

    private static RDAPQuery ParseASN(string input)
    {
        // RFC 9082 3.1.2 requires asplain. "AS" prefixes and asdot notation are converted.
        var match = ASNRegex().Match(input);

        if (!match.Success)
            return null;

        uint asn;

        if (match.Groups[2].Success)
        {
            if (!ushort.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture,
                    out var high) ||
                !ushort.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture,
                    out var low))
                return null;

            asn = (uint)high * 65536 + low;
        }
        else if (!uint.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out asn))
        {
            return null;
        }

        var value = asn.ToString(CultureInfo.InvariantCulture);

        return new RDAPQuery
        {
            Type = RDAPQueryType.ASN,
            Value = value,
            ASN = asn,
            PathSegment = $"autnum/{value}"
        };
    }

    /// <summary>
    ///     An entity can only be resolved via its service provider tag after the last hyphen (RFC 8521), so a handle
    ///     without a tag (e.g. "8.8.8.8") is rejected.
    /// </summary>
    private static RDAPQuery ParseEntity(string input)
    {
        var index = input.LastIndexOf('-');

        if (input.Any(char.IsWhiteSpace) || input.Contains('/') || index <= 0 || index == input.Length - 1)
            return null;

        return new RDAPQuery
        {
            Type = RDAPQueryType.Entity,
            Value = input,
            Handle = input,
            PathSegment = $"entity/{Uri.EscapeDataString(input)}"
        };
    }
}
