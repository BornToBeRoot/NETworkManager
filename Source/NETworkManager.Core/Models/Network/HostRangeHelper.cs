using NETworkManager.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace NETworkManager.Models.Network;

/// <summary>
///     Helper class to interact with host ranges.
///     E.g. Parse inputs, resolve hostnames and ip ranges.
/// </summary>
public static class HostRangeHelper
{
    /// <summary>
    ///     Number of addresses after which a range expansion checks for cancellation.
    /// </summary>
    private const int CancellationCheckInterval = 65536;

    /// <summary>
    ///     Prefix of an input that excludes IP addresses from the other inputs (e.g. "10.0.0.0/24; !10.0.0.1").
    /// </summary>
    public const char ExclusionPrefix = '!';

    /// <summary>
    ///     Checks if an input excludes IP addresses (e.g. "!10.0.0.1"), see <see cref="ExclusionPrefix" />.
    /// </summary>
    /// <param name="host">Input like "10.0.0.1" or "!10.0.0.1" (see <see cref="CreateListFromInput" />).</param>
    /// <returns>True if the input is an exclusion.</returns>
    public static bool IsExclusion(string host)
    {
        return host.StartsWith(ExclusionPrefix);
    }

    /// <summary>
    ///     Create a list of hosts from a string input like "10.0.0.1; example.com; 10.0.0.0/24".
    ///     Inputs can also be separated by newlines (e.g. pasted from Excel, one host/range per line).
    ///     Spaces are removed around an input and its separators (e.g. "10.0.0.1 - 10.0.0.5"). Others are kept, so the
    ///     input is invalid: "10.0.0.1 2" is not "10.0.0.12" and "server1 server2" is not "server1server2".
    /// </summary>
    /// <param name="hosts">Hosts like "10.0.0.1; example.com; 10.0.0.0/24" or newline-separated lines</param>
    /// <returns>List of hosts.</returns>
    public static IEnumerable<string> CreateListFromInput(string hosts)
    {
        return hosts
            .Split([';', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => Regex.Replace(x, @"\s*([-/,!\[\]])\s*", "$1"))
            .ToArray();
    }

    /// <summary>
    ///     Parses a host input (without <see cref="ExclusionPrefix" />) into its format and values - the only place that
    ///     knows the formats, used for the hosts to scan, the exclusions, the host count and the validation.
    /// </summary>
    /// <param name="host">Input like "10.0.0.1", "10.0.0.0/24", "10.0.0.1-100", "10.0.[0-10].1" or "example.com".</param>
    /// <returns>Format and values of the input, <see cref="HostRangeInputKind.Invalid" /> if it is not valid (also a
    /// range whose start is after its end).</returns>
    public static HostRangeInput Parse(string host)
    {
        switch (host)
        {
            // 192.168.0.1 (leading zeros are decimal, see TryParseIPv4Address)
            case var _ when IPAddressHelper.TryParseIPv4Address(host, out var ipv4Address):
                return new HostRangeInput(HostRangeInputKind.IPAddress, IPAddress: ipv4Address);

            // 2001:db8:85a3::8a2e:370:7334
            case var _ when Regex.IsMatch(host, RegexHelper.IPv6AddressRegex):
                // The regex also matches addresses that can't be parsed (e.g. a zone id that is not an interface).
                // No exception: the validation of the input calls this on every key press.
                return IPAddress.TryParse(host, out var ipAddress)
                    ? new HostRangeInput(HostRangeInputKind.IPAddress, IPAddress: ipAddress)
                    : new HostRangeInput(HostRangeInputKind.Invalid);

            // 192.168.0.0/24 or 192.168.0.0/255.255.255.0
            case var _ when RegexHelper.IPv4AddressCidrRegex().IsMatch(host):
            case var _ when RegexHelper.IPv4AddressSubnetmaskRegex().IsMatch(host):
                return IPAddressHelper.TryParseSubnet(host, out var network)
                    ? CreateIPv4Range(network.Network, network.Broadcast)
                    : new HostRangeInput(HostRangeInputKind.Invalid);

            // 192.168.0.1-100
            case var _ when RegexHelper.IPv4AddressShortRangeRegex().IsMatch(host):
                var shortRange = host.Split('-');
                var shortBase = shortRange[0][..shortRange[0].LastIndexOf('.')];

                return CreateIPv4Range(shortRange[0], $"{shortBase}.{shortRange[1]}");

            // 192.168.0.0 - 192.168.0.100
            case var _ when RegexHelper.IPv4AddressRangeRegex().IsMatch(host):
                var range = host.Split('-');

                return CreateIPv4Range(range[0], range[1]);

            // 192.168.[50-100].1
            case var _ when RegexHelper.IPv4AddressSpecialRangeRegex().IsMatch(host):
                var octets = GetIPv4SpecialRangeOctets(host);

                return octets == null
                    ? new HostRangeInput(HostRangeInputKind.Invalid)
                    : new HostRangeInput(HostRangeInputKind.IPv4SpecialRange, Octets: octets);

            // example.com
            case var _ when RegexHelper.HostnameOrDomainRegex().IsMatch(host):
                return new HostRangeInput(HostRangeInputKind.Hostname, Hostname: host);

            // example.com/24 or example.com/255.255.255.128
            case var _ when Regex.IsMatch(host, RegexHelper.HostnameOrDomainWithCidrRegex):
            case var _ when Regex.IsMatch(host, RegexHelper.HostnameOrDomainWithSubnetmaskRegex):
                var hostAndSubnet = host.Split('/');

                return new HostRangeInput(HostRangeInputKind.HostnameWithSubnet, Hostname: hostAndSubnet[0],
                    Subnet: hostAndSubnet[1]);

            default:
                return new HostRangeInput(HostRangeInputKind.Invalid);
        }
    }

    /// <summary>
    ///     Creates the parsed input of an IPv4 range from its first and last address (leading zeros are decimal).
    /// </summary>
    private static HostRangeInput CreateIPv4Range(string start, string end)
    {
        return IPAddressHelper.TryParseIPv4Address(start, out var startAddress) &&
               IPAddressHelper.TryParseIPv4Address(end, out var endAddress)
            ? CreateIPv4Range(startAddress, endAddress)
            : new HostRangeInput(HostRangeInputKind.Invalid);
    }

    /// <summary>
    ///     Creates the parsed input of an IPv4 range, invalid if the start is after the end.
    /// </summary>
    private static HostRangeInput CreateIPv4Range(IPAddress start, IPAddress end)
    {
        return IPv4Address.ToUInt32(start) > IPv4Address.ToUInt32(end)
            ? new HostRangeInput(HostRangeInputKind.Invalid)
            : new HostRangeInput(HostRangeInputKind.IPv4Range, Start: start, End: end);
    }

    /// <summary>
    ///     Adds every IPv4 address in the inclusive range [<paramref name="start" />, <paramref name="end" />] to
    ///     <paramref name="hosts" /> (in ascending order). Iterates using the unsigned IPv4 value widened to
    ///     <see cref="long" /> so the inclusive upper bound stays representable even for the last address in the
    ///     32-bit space (255.255.255.255), which would otherwise overflow <see cref="int" /> arithmetic.
    /// </summary>
    private static void AddIPv4Range(IPAddress start, IPAddress end,
        List<(IPAddress ipAddress, string hostname)> hosts, CancellationToken ct)
    {
        long from = IPv4Address.ToUInt32(start);
        long to = IPv4Address.ToUInt32(end);

        // Allocate the list once instead of growing it step by step (e.g. 65536 entries for a /16)
        if (hosts.Count == 0 && to >= from && to - from + 1 <= Array.MaxLength)
            hosts.Capacity = (int)(to - from + 1);

        for (var i = from; i <= to; i++)
        {
            if ((i - from) % CancellationCheckInterval == 0)
                ct.ThrowIfCancellationRequested();

            hosts.Add((IPv4Address.FromInt32(unchecked((int)i)), string.Empty));
        }
    }

    /// <summary>
    ///     Adds every IPv4 address of a special range like "192.168.[50-100,200].1" to <paramref name="hosts" />.
    /// </summary>
    private static void AddIPv4SpecialRange(List<List<byte>> octets, List<(IPAddress ipAddress, string hostname)> hosts,
        CancellationToken ct)
    {
        // Build the new ipv4
        var count = 0;

        foreach (var i in octets[0])
        foreach (var j in octets[1])
        foreach (var k in octets[2])
        foreach (var h in octets[3])
        {
            if (count++ % CancellationCheckInterval == 0)
                ct.ThrowIfCancellationRequested();

            hosts.Add((new IPAddress([i, j, k, h]), string.Empty));
        }
    }

    /// <summary>
    ///     Gets the numbers of each octet of a special range like "192.168.[50-100,200].1", null if a range of an octet
    ///     starts after its end (e.g. "[100-50]").
    /// </summary>
    private static List<List<byte>> GetIPv4SpecialRangeOctets(string host)
    {
        var octets = new List<List<byte>>();

        foreach (var octet in host.Split('.'))
        {
            var numbers = new List<byte>();

            // Create a range for each octet
            if (Regex.IsMatch(octet, RegexHelper.SpecialRangeRegex))
                foreach (var numberOrRange in octet[1..^1].Split(','))
                    // 50-100
                    if (numberOrRange.Contains('-'))
                    {
                        var rangeNumbers = numberOrRange.Split('-');

                        if (int.Parse(rangeNumbers[0]) > int.Parse(rangeNumbers[1]))
                            return null;

                        for (var i = int.Parse(rangeNumbers[0]); i <= int.Parse(rangeNumbers[1]); i++)
                            numbers.Add((byte)i);
                    } // 200
                    else
                    {
                        numbers.Add(byte.Parse(numberOrRange));
                    }
            else
                numbers.Add(byte.Parse(octet));

            octets.Add(numbers);
        }

        return octets;
    }

    /// <summary>
    ///     Gets the number of IP addresses of the inputs without expanding the ranges or resolving the hostnames
    ///     (a hostname counts as 1, overlapping inputs are counted multiple times, exclusions are ignored). Used to warn
    ///     about (or refuse) very large scans before any memory is allocated.
    /// </summary>
    /// <param name="hosts">Inputs like "10.0.0.1", "example.com", "10.0.0.0/24" (see <see cref="CreateListFromInput" />).</param>
    /// <returns>Number of IP addresses.</returns>
    public static long GetHostCount(IEnumerable<string> hosts)
    {
        long count = 0;

        foreach (var host in hosts)
        {
            // Every address of the other inputs is expanded before the exclusions are applied
            if (IsExclusion(host))
                continue;

            var input = Parse(host);

            switch (input.Kind)
            {
                // 192.168.0.1, 2001:db8::1 or example.com
                case HostRangeInputKind.IPAddress:
                case HostRangeInputKind.Hostname:
                    count++;
                    break;

                // 192.168.0.0/24, 192.168.0.1-100, 192.168.0.0 - 192.168.0.100
                case HostRangeInputKind.IPv4Range:
                    count += GetIPv4RangeCount(input.Start, input.End);
                    break;

                // 192.168.[50-100].1
                case HostRangeInputKind.IPv4SpecialRange:
                    count += input.Octets.Aggregate(1L, (product, octet) => product * octet.Count);
                    break;

                // example.com/24 or example.com/255.255.255.128
                case HostRangeInputKind.HostnameWithSubnet:
                    count += (long)IPNetwork2.Parse($"0.0.0.0/{input.Subnet}").Total;
                    break;

                // Not a valid input (rejected by the validation) - nothing is scanned
                case HostRangeInputKind.Invalid:
                    break;
            }
        }

        return count;
    }

    /// <summary>
    ///     Gets the number of IPv4 addresses in the inclusive range [<paramref name="start" />, <paramref name="end" />].
    /// </summary>
    private static long GetIPv4RangeCount(IPAddress start, IPAddress end)
    {
        long from = IPv4Address.ToUInt32(start);
        long to = IPv4Address.ToUInt32(end);

        return Math.Max(to - from + 1, 0);
    }

    /// <summary>
    ///     Resolves the inputs (IP addresses, ranges, subnets, hostnames) into a list of hosts. The list is sorted
    ///     by IP address and contains every IP address only once (e.g. overlapping ranges), see
    ///     <see cref="SortAndRemoveDuplicates" />. IP addresses of an exclusion (e.g. "!10.0.0.1", "!10.0.0.0/28",
    ///     "!server.example.com", see <see cref="ExclusionPrefix" />) are removed - exclusions are not expanded, so a
    ///     large excluded range doesn't need any memory.
    /// </summary>
    /// <param name="hosts">Inputs like "10.0.0.1", "example.com", "10.0.0.0/24" (see <see cref="CreateListFromInput" />).</param>
    /// <param name="dnsResolveHostnamePreferIPv4">
    ///     Prefer the A record over the AAAA record for hostnames (an excluded hostname excludes all its addresses).
    /// </param>
    /// <param name="keepAllHostnames">
    ///     Keep one entry per hostname for an IP address entered with different hostnames (e.g. the Ping Monitor shows
    ///     the hostname of the input). Otherwise every IP address is returned once, with the first hostname (e.g. the
    ///     IP Scanner and the Port Scanner resolve the hostname themselves, a second entry would be scanned again).
    /// </param>
    /// <param name="cancellationToken">Token to monitor for cancellation requests.</param>
    /// <returns>
    ///     Sorted, distinct list of hosts, the hostnames that could not be resolved (also invalid inputs)
    ///     and the number of hosts removed by the exclusions (e.g. to show that every IP address is excluded, also if a hostname could not be resolved).
    ///     No hosts if an exclusion is invalid or its hostname could not be resolved (its IP addresses would be scanned).
    /// </returns>
    public static async Task<(List<(IPAddress ipAddress, string hostname)> hosts, List<string> hostnamesNotResolved,
            int excludedCount)>
        ResolveAsync(IEnumerable<string> hosts, bool dnsResolveHostnamePreferIPv4, bool keepAllHostnames,
            CancellationToken cancellationToken)
    {
        var allInputs = hosts.ToList();

        var inputs = allInputs.Where(x => !IsExclusion(x)).ToList();
        var exclusionInputs = allInputs.Where(IsExclusion).Select(x => x[1..]).ToList();

        // Results per input (index = position in the input) to keep the input order
        var hostsPerInput = new List<(IPAddress ipAddress, string hostname)>[inputs.Count];
        var hostnameNotResolvedPerInput = new string[inputs.Count];

        await Parallel.ForEachAsync(Enumerable.Range(0, inputs.Count),
            new ParallelOptions { CancellationToken = cancellationToken },
            async (index, ct) =>
        {
            var input = Parse(inputs[index]);
            var list = new List<(IPAddress ipAddress, string hostname)>();

            hostsPerInput[index] = list;

            switch (input.Kind)
            {
                // 192.168.0.1 or 2001:db8:85a3::8a2e:370:7334
                case HostRangeInputKind.IPAddress:
                    list.Add((input.IPAddress, string.Empty));

                    break;

                // 192.168.0.0/24, 192.168.0.1-100, 192.168.0.0 - 192.168.0.100
                case HostRangeInputKind.IPv4Range:
                    AddIPv4Range(input.Start, input.End, list, ct);

                    break;

                // 192.168.[50-100].1
                case HostRangeInputKind.IPv4SpecialRange:
                    AddIPv4SpecialRange(input.Octets, list, ct);

                    break;

                // example.com
                case HostRangeInputKind.Hostname:
                    var dnsResult = await DNSClientHelper.ResolveAorAaaaAsync(input.Hostname, dnsResolveHostnamePreferIPv4)
                        .WaitAsync(ct).ConfigureAwait(false);

                    if (!dnsResult.HasError)
                        list.Add((IPAddress.Parse($"{dnsResult.Value}"), input.Hostname));
                    else
                        hostnameNotResolvedPerInput[index] = input.Hostname;

                    break;

                // example.com/24 or example.com/255.255.255.128
                case HostRangeInputKind.HostnameWithSubnet:
                    // Only support IPv4
                    var dnsResultWithSubnet = await DNSClientHelper.ResolveAorAaaaAsync(input.Hostname, true)
                        .WaitAsync(ct).ConfigureAwait(false);

                    // Only support IPv4 for ranges for now
                    if (!dnsResultWithSubnet.HasError &&
                        dnsResultWithSubnet.Value.AddressFamily == AddressFamily.InterNetwork)
                    {
                        var network = IPNetwork2.Parse($"{dnsResultWithSubnet.Value}/{input.Subnet}");

                        AddIPv4Range(network.Network, network.Broadcast, list, ct);
                    }
                    else
                    {
                        hostnameNotResolvedPerInput[index] = input.Hostname;
                    }

                    break;

                // TODO (2028): Remove (with its test cases): an old profile can have a space in a host, which
                // was accepted before PR #3825. Reported, so the user can fix it
                case HostRangeInputKind.Invalid:
                    hostnameNotResolvedPerInput[index] = inputs[index];

                    break;
            }
        }).ConfigureAwait(false);

        // Exclusions as checks (index = position in the input), null if the hostname could not be resolved
        var exclusions = new Func<IPAddress, bool>[exclusionInputs.Count];
        var exclusionHostnameNotResolved = new string[exclusionInputs.Count];

        await Parallel.ForEachAsync(Enumerable.Range(0, exclusionInputs.Count),
            new ParallelOptions { CancellationToken = cancellationToken },
            async (index, ct) =>
            {
                exclusions[index] = await CreateExclusionAsync(exclusionInputs[index], ct).ConfigureAwait(false);

                if (exclusions[index] == null)
                    exclusionHostnameNotResolved[index] = exclusionInputs[index].Split('/')[0];
            }).ConfigureAwait(false);

        var hostnamesNotResolved = hostnameNotResolvedPerInput.Concat(exclusionHostnameNotResolved)
            .Where(x => x != null).ToList();

        // The IP addresses of an exclusion that could not be resolved are not known - nothing is scanned instead of
        // scanning the hosts that should be excluded (e.g. a printer that must not get any packets)
        if (exclusions.Any(x => x == null))
            return ([], hostnamesNotResolved, 0);

        var result = SortAndRemoveDuplicates(hostsPerInput, keepAllHostnames);

        var excludedCount = 0;

        if (exclusions.Length > 0)
        {
            var count = result.Count;

            result = [.. result.Where(host => !exclusions.Any(isExcluded => isExcluded(host.ipAddress)))];

            excludedCount = count - result.Count;
        }

        return (result, hostnamesNotResolved, excludedCount);
    }

    /// <summary>
    ///     Creates the check of an exclusion (input without <see cref="ExclusionPrefix" />): IP address, subnet, range or
    ///     hostname. A hostname excludes all its IPv4 and IPv6 addresses (A and AAAA records) - an inclusion resolves
    ///     only one of them (depending on the IPv4 / IPv6 preference), the exclusion must match it in any case. An IPv6
    ///     address without scope id also excludes the address with any scope id (e.g. "fe80::1" excludes "fe80::1%3").
    /// </summary>
    /// <param name="host">Input like "10.0.0.1", "10.0.0.0/28", "10.0.0.200-254" or "server.example.com".</param>
    /// <param name="cancellationToken">Token to monitor for cancellation requests.</param>
    /// <returns>Check if an IP address is excluded, null if the hostname could not be resolved or the input is
    /// invalid.</returns>
    private static async Task<Func<IPAddress, bool>> CreateExclusionAsync(string host,
        CancellationToken cancellationToken)
    {
        var input = Parse(host);

        switch (input.Kind)
        {
            // 192.168.0.1 or 2001:db8:85a3::8a2e:370:7334
            case HostRangeInputKind.IPAddress:
                return CreateIPAddressExclusion(input.IPAddress);

            // 192.168.0.0/24, 192.168.0.1-100, 192.168.0.0 - 192.168.0.100
            case HostRangeInputKind.IPv4Range:
                return CreateIPv4RangeExclusion(input.Start, input.End);

            // 192.168.[50-100].1
            case HostRangeInputKind.IPv4SpecialRange:
                var octets = input.Octets.Select(x => x.ToHashSet()).ToArray();

                return ipAddress =>
                {
                    if (ipAddress.AddressFamily != AddressFamily.InterNetwork)
                        return false;

                    var bytes = ipAddress.GetAddressBytes();

                    return octets[0].Contains(bytes[0]) && octets[1].Contains(bytes[1]) &&
                           octets[2].Contains(bytes[2]) && octets[3].Contains(bytes[3]);
                };

            // example.com (all IPv4 and IPv6 addresses)
            case HostRangeInputKind.Hostname:
                var ipAddresses = await DNSClient.GetInstance().ResolveAllAAndAaaaAsync(input.Hostname)
                    .WaitAsync(cancellationToken).ConfigureAwait(false);

                // A failed query (e.g. the A query timed out, the AAAA query returned records) - not all addresses
                // of the host are known, an address that should be excluded could be scanned
                if (ipAddresses == null || ipAddresses.Count == 0)
                    return null;

                var ipAddressExclusions = ipAddresses.Select(CreateIPAddressExclusion).ToList();

                return ipAddress => ipAddressExclusions.Any(isExcluded => isExcluded(ipAddress));

            // example.com/24 or example.com/255.255.255.128 (only IPv4, like the inputs)
            case HostRangeInputKind.HostnameWithSubnet:
                var dnsResultWithSubnet = await DNSClientHelper.ResolveAorAaaaAsync(input.Hostname, true)
                    .WaitAsync(cancellationToken).ConfigureAwait(false);

                if (dnsResultWithSubnet.HasError ||
                    dnsResultWithSubnet.Value.AddressFamily != AddressFamily.InterNetwork)
                    return null;

                var network = IPNetwork2.Parse($"{dnsResultWithSubnet.Value}/{input.Subnet}");

                return CreateIPv4RangeExclusion(network.Network, network.Broadcast);

            // Not a valid input (e.g. of a saved profile, which is not validated) - unknown which IP addresses are excluded
            default:
                return null;
        }
    }

    /// <summary>
    ///     Creates the check of an excluded IP address. An IPv6 address without scope id also excludes the address
    ///     with any scope id.
    /// </summary>
    private static Func<IPAddress, bool> CreateIPAddressExclusion(IPAddress excludedIPAddress)
    {
        if (excludedIPAddress.AddressFamily == AddressFamily.InterNetworkV6 && excludedIPAddress.ScopeId == 0)
            return ipAddress => IPAddressHelper.WithoutScopeId(ipAddress).Equals(excludedIPAddress);

        return ipAddress => ipAddress.Equals(excludedIPAddress);
    }

    /// <summary>
    ///     Creates the check of an excluded IPv4 range [<paramref name="start" />, <paramref name="end" />].
    /// </summary>
    private static Func<IPAddress, bool> CreateIPv4RangeExclusion(IPAddress start, IPAddress end)
    {
        var from = IPv4Address.ToUInt32(start);
        var to = IPv4Address.ToUInt32(end);

        return ipAddress =>
        {
            if (ipAddress.AddressFamily != AddressFamily.InterNetwork)
                return false;

            var value = IPv4Address.ToUInt32(ipAddress);

            return value >= from && value <= to;
        };
    }

    /// <summary>
    ///     Merges the hosts of all inputs into one list sorted by IP address, with every IP address only once
    ///     (e.g. overlapping ranges). If the same IP address was entered with different hostnames (e.g. two names of
    ///     one server), every hostname is kept once with <paramref name="keepAllHostnames" />, otherwise only the
    ///     first one; an entry without hostname is only kept if there is no entry with a hostname. Entries with the same IP address keep the input order (stable sort), so the result is
    ///     the same on every run. IPv6 addresses with a different scope id (e.g. "fe80::1%3" and "fe80::1%7",
    ///     two devices on different interfaces) are different hosts.
    /// </summary>
    private static List<(IPAddress ipAddress, string hostname)> SortAndRemoveDuplicates(
        List<(IPAddress ipAddress, string hostname)>[] hostsPerInput, bool keepAllHostnames)
    {
        var hosts = hostsPerInput.Length == 1 ? hostsPerInput[0] : [.. hostsPerInput.SelectMany(x => x)];

        // The common case (a single range or subnet) is already sorted and distinct - one cheap check
        // instead of sorting millions of entries again
        var isSortedAndDistinct = true;

        for (var i = 1; i < hosts.Count; i++)
        {
            if (CompareHosts(hosts[i - 1].ipAddress, hosts[i].ipAddress) < 0)
                continue;

            isSortedAndDistinct = false;
            break;
        }

        if (isSortedAndDistinct)
            return hosts;

        // Stable sort (OrderBy), entries with the same IP address keep the input order
        var sortedHosts = hosts.OrderBy(x => x.ipAddress, Comparer<IPAddress>.Create(CompareHosts)).ToList();

        var distinctHosts = new List<(IPAddress ipAddress, string hostname)>(sortedHosts.Count);

        for (var start = 0; start < sortedHosts.Count;)
        {
            // All entries with the same IP address
            var end = start + 1;

            while (end < sortedHosts.Count &&
                   CompareHosts(sortedHosts[start].ipAddress, sortedHosts[end].ipAddress) == 0)
                end++;

            var entriesWithHostname = sortedHosts.GetRange(start, end - start)
                .Where(x => !string.IsNullOrEmpty(x.hostname))
                .DistinctBy(x => x.hostname, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (entriesWithHostname.Count > 0)
                distinctHosts.AddRange(keepAllHostnames ? entriesWithHostname : [entriesWithHostname[0]]);
            else
                distinctHosts.Add(sortedHosts[start]);

            start = end;
        }

        return distinctHosts;
    }

    /// <summary>
    ///     Compares two IP addresses like <see cref="IPAddressHelper.CompareIPAddresses" />, IPv6 addresses with the
    ///     same bytes are compared by their scope id.
    /// </summary>
    private static int CompareHosts(IPAddress x, IPAddress y)
    {
        var result = IPAddressHelper.CompareIPAddresses(x, y);

        // Same bytes -> same address family
        if (result != 0 || x.AddressFamily != AddressFamily.InterNetworkV6)
            return result;

        return x.ScopeId.CompareTo(y.ScopeId);
    }
}