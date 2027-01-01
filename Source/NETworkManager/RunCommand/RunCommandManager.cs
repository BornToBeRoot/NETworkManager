using DnsClient;
using NETworkManager.Localization;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Lookup;
using NETworkManager.Models.Network;
using NETworkManager.Models.RDAP;
using NETworkManager.Models.RunCommand;
using NETworkManager.Models.Terminal;
using NETworkManager.Navigation;
using NETworkManager.Profiles;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Validators;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Windows.Controls;

namespace NETworkManager.RunCommand;

/// <summary>
///     Commands of the run command dialog: definitions, profiles, validation and the request to run.
/// </summary>
public static class RunCommandManager
{
    /// <summary>
    ///     Type keywords of RDAP and their query type.
    /// </summary>
    private static readonly Dictionary<string, RDAPQueryType> RDAPTypes = new()
    {
        ["domain"] = RDAPQueryType.Domain,
        ["nameserver"] = RDAPQueryType.Nameserver,
        ["tld"] = RDAPQueryType.TLD,
        ["ip"] = RDAPQueryType.IPAddress,
        ["asn"] = RDAPQueryType.ASN,
        ["entity"] = RDAPQueryType.Entity
    };

    /// <summary>
    ///     Type keywords of the Traceroute and their mode.
    /// </summary>
    private static readonly Dictionary<string, TracerouteMode> TracerouteModeTypes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["trace"] = TracerouteMode.Trace,
            ["continuous"] = TracerouteMode.Continuous
        };

    /// <summary>
    ///     Type keywords of the Lookup and their lookup.
    /// </summary>
    private static readonly Dictionary<string, LookupType> LookupTypes = new()
    {
        ["oui"] = LookupType.OUI,
        ["port"] = LookupType.Port
    };

    /// <summary>
    ///     Applications that take a host as target (also suggested for the host of a URL).
    /// </summary>
    private static readonly ApplicationName[] HostApplications =
    [
        ApplicationName.PingMonitor, ApplicationName.Traceroute, ApplicationName.DNSLookup,
        ApplicationName.RemoteDesktop, ApplicationName.PuTTY, ApplicationName.Terminal, ApplicationName.TigerVNC,
        ApplicationName.IPGeolocation, ApplicationName.Whois, ApplicationName.RDAP, ApplicationName.SNMP,
        ApplicationName.IPScanner
    ];

    /// <summary>
    ///     Applications that are suggested for a target typed without a command, in the order they are suggested (if
    ///     they were not used with this kind of target before).
    /// </summary>
    private static readonly Dictionary<RunCommandTargetKind, ApplicationName[]> TargetApplications = new()
    {
        // The Port Scanner is not suggested, since it needs ports (or a port profile).
        [RunCommandTargetKind.Host] = HostApplications,
        // Without a domain (e.g. in a company network): no tools for public hosts (Whois, RDAP, IP Geolocation)
        [RunCommandTargetKind.Hostname] =
        [
            ApplicationName.PingMonitor, ApplicationName.Traceroute, ApplicationName.DNSLookup,
            ApplicationName.RemoteDesktop, ApplicationName.PuTTY, ApplicationName.Terminal, ApplicationName.TigerVNC,
            ApplicationName.SNMP, ApplicationName.IPScanner
        ],
        [RunCommandTargetKind.Hosts] = [ApplicationName.PingMonitor, ApplicationName.DNSLookup, ApplicationName.IPScanner],
        [RunCommandTargetKind.IPRange] = [ApplicationName.IPScanner, ApplicationName.PingMonitor],
        [RunCommandTargetKind.Subnet] =
        [
            ApplicationName.IPScanner, ApplicationName.SubnetCalculator, ApplicationName.PingMonitor,
            ApplicationName.RDAP
        ],
        [RunCommandTargetKind.MACAddress] = [ApplicationName.WakeOnLAN, ApplicationName.Lookup],
        [RunCommandTargetKind.OUI] = [ApplicationName.Lookup],
        [RunCommandTargetKind.Ports] = [ApplicationName.Lookup],
        [RunCommandTargetKind.ASN] = [ApplicationName.RDAP],
        // Followed by the tools of its host, see GetTargetApplications
        [RunCommandTargetKind.URL] = [ApplicationName.WebConsole],
        [RunCommandTargetKind.ServiceType] = [ApplicationName.MDNSDiscovery]
    };

    /// <summary>
    ///     Remote tools, which open the connect dialog for a target (instead of connecting directly).
    /// </summary>
    private static readonly HashSet<ApplicationName> ConnectDialogApplications =
    [
        ApplicationName.RemoteDesktop, ApplicationName.Terminal, ApplicationName.PuTTY, ApplicationName.TigerVNC,
        ApplicationName.WebConsole
    ];

    /// <summary>
    ///     Gets the commands of the visible applications and the settings.
    /// </summary>
    /// <returns>Available commands.</returns>
    public static IReadOnlyList<RunCommandDefinition> GetCommands()
    {
        var visibleApplications = SettingsManager.Current.General_ApplicationList.Where(x => x.IsVisible)
            .Select(x => x.Name).ToHashSet();

        // Created on each call, since the syntax is translated.
        return [.. CreateCommands().Where(x => x.Type == RunCommandType.Setting || visibleApplications.Contains(x.Application))];
    }

    /// <summary>
    ///     Gets the names of the DNS servers configured in the DNS lookup (e.g. "Cloudflare").
    /// </summary>
    /// <returns>Names of the DNS servers.</returns>
    public static IEnumerable<string> GetDNSServers()
    {
        return SettingsManager.Current.DNSLookup_DNSServers.Select(x => x.Name);
    }

    /// <summary>
    ///     Gets the type keyword of a Traceroute mode (e.g. "trace"), shown as chip when no type is entered.
    /// </summary>
    /// <param name="mode">Mode of the Traceroute.</param>
    /// <returns>Type keyword of the mode.</returns>
    public static string GetTracerouteModeType(TracerouteMode mode)
    {
        return TracerouteModeTypes.First(x => x.Value == mode).Key;
    }

    /// <summary>
    ///     Gets the protocol of a Ping Monitor command without a typed protocol, from its target and port ("icmp", "tcp",
    ///     "tcp (443/tcp)", "https" / "http" for URLs of one scheme, otherwise "http(s)"), shown below the input with the
    ///     values. Null for an invalid input (e.g. hosts mixed with URLs), the validation shows the error.
    /// </summary>
    /// <param name="target">Target (hosts or http(s) URLs).</param>
    /// <param name="port">Port argument, null if none.</param>
    /// <returns>Protocol.</returns>
    public static string GetPingMonitorProtocol(string target, string port)
    {
        if (PingMonitorTarget.TryResolve(target, port, null, SettingsManager.Current.PingMonitor_PortProfiles,
                out var resolved) != PingMonitorTargetError.None)
            return null;

        // HTTP(S): http or https of the URL(s), "http(s)" for both
        if (resolved.Method == HostMonitorMethod.HTTP)
            return HttpUrlHelper.TryParseList(resolved.Target, out var urls) &&
                   urls.Select(x => x.Scheme).Distinct().Count() == 1
                ? urls[0].Scheme
                : "http(s)";

        return PingMonitorPortProfile.GetProtocolText(resolved.Port, SettingsManager.Current.PingMonitor_PortProfiles);
    }

    /// <summary>
    ///     Gets the port profiles of the Ping Monitor (e.g. "SSH"), which can be used instead of a port. Not the ones
    ///     named like a protocol (e.g. "HTTPS"): in the run command the word is the protocol (see
    ///     <see cref="PingMonitorTarget.Types" />), so they are not suggested - except after "tcp" (see
    ///     <see cref="GetAllPingMonitorPortProfiles" />).
    /// </summary>
    /// <returns>Port profiles.</returns>
    public static IEnumerable<PingMonitorPortProfileInfo> GetPingMonitorPortProfiles()
    {
        return SettingsManager.Current.PingMonitor_PortProfiles.Where(x =>
            !PingMonitorTarget.Types.Contains(x.Name?.Trim(), StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Gets all port profiles of the Ping Monitor (to resolve a port, also the ones named like a protocol).
    /// </summary>
    /// <returns>Port profiles.</returns>
    public static IEnumerable<PingMonitorPortProfileInfo> GetAllPingMonitorPortProfiles()
    {
        return SettingsManager.Current.PingMonitor_PortProfiles;
    }

    /// <summary>
    ///     Gets the port profiles of the Port Scanner (e.g. "Webserver"), which can be used instead of ports.
    /// </summary>
    /// <returns>Port profiles.</returns>
    public static IEnumerable<PortProfileInfo> GetPortProfiles()
    {
        return SettingsManager.Current.PortScanner_PortProfiles;
    }

    /// <summary>
    ///     Gets the durations of the mDNS Discovery tool in seconds (0 = until stopped).
    /// </summary>
    /// <returns>Durations.</returns>
    public static IEnumerable<int> GetMDNSDurations()
    {
        return MDNSBrowser.Durations;
    }

    /// <summary>
    ///     Gets the translated name of the application (or settings) of a command.
    /// </summary>
    /// <param name="command">Command.</param>
    /// <returns>Translated name.</returns>
    public static string GetTranslatedName(RunCommandDefinition command)
    {
        return command.Type == RunCommandType.Setting
            ? Strings.Settings
            : ResourceTranslator.Translate(ResourceIdentifier.ApplicationName, command.Application);
    }

    /// <summary>
    ///     Gets the profiles that are enabled for the application of a command.
    /// </summary>
    /// <param name="command">Command.</param>
    /// <returns>Profiles, ordered by group and name.</returns>
    public static IEnumerable<ProfileInfo> GetProfiles(RunCommandDefinition command)
    {
        if (!command.SupportsProfile || ProfileManager.LoadedProfileFileData == null)
            return [];

        return ProfileManager.LoadedProfileFileData.Groups.SelectMany(x => x.Profiles)
            .Where(x => x.IsEnabled(command.Application))
            .OrderBy(x => x.Group).ThenBy(x => x.Name);
    }

    /// <summary>
    ///     Gets the commands that accept a target typed without a command (e.g. "ping 10.0.0.1", "trace 10.0.0.1" for
    ///     "10.0.0.1"). Only valid commands are returned (validated like the input).
    /// </summary>
    /// <param name="target">Target (e.g. "10.0.0.1").</param>
    /// <param name="commands">Available commands.</param>
    /// <param name="kind">Kind of the target if it is already known, otherwise it is detected.</param>
    /// <returns>Commands with the input to run, in the default order of the kind of the target.</returns>
    public static IEnumerable<(RunCommandDefinition Command, string Text)> GetCommandsForTarget(string target,
        IReadOnlyList<RunCommandDefinition> commands, RunCommandTargetKind? kind = null)
    {
        kind ??= RunCommandTarget.GetKind(target);

        foreach (var application in GetTargetApplications(target, kind.Value))
        {
            var command = commands.FirstOrDefault(x => x.Application == application);

            // Hidden application
            if (command == null)
                continue;

            // The shortest name (e.g. "ping" instead of "pingmonitor")
            var name = command.Aliases.FirstOrDefault() ?? command.Command;

            var text = application == ApplicationName.Lookup
                ? $"{name} {(kind == RunCommandTargetKind.Ports ? "port" : "oui")} {target}"
                : $"{name} {target}";

            if (TryCreateRequest(RunCommandParser.Parse(text, commands), null, out _) == null)
                yield return (command, text);
        }
    }

    /// <summary>
    ///     Gets the applications that are suggested for a target. A URL: the Web Console, then the applications of its
    ///     host (e.g. "trace https://borntoberoot.net/docs", see <see cref="RunCommandDefinition.TargetIsHost" />), so a
    ///     host without a domain gets no tools for public hosts.
    /// </summary>
    private static IEnumerable<ApplicationName> GetTargetApplications(string target, RunCommandTargetKind kind)
    {
        var applications = TargetApplications.GetValueOrDefault(kind, []);

        if (kind == RunCommandTargetKind.URL && InputConverter.TryGetHostFromUrl(target, out var host) &&
            TargetApplications.TryGetValue(RunCommandTarget.GetKind(host), out var hostApplications))
            return applications.Concat(hostApplications);

        return applications;
    }

    /// <summary>
    ///     Checks if the request opens a dialog, so the run command dialog must be closed: the settings or the connect
    ///     dialog of a remote tool. Messages of the applications (e.g. an error or a confirmation) close the run command
    ///     dialog when they are shown (<see cref="DialogHelper.DialogOpening" />).
    /// </summary>
    /// <param name="request">Request, or null for the settings.</param>
    /// <returns>True if the request opens a dialog.</returns>
    public static bool OpensDialog(ApplicationRequest request)
    {
        return request == null || request.Profile == null && !string.IsNullOrEmpty(request.Target) &&
            ConnectDialogApplications.Contains(request.Application);
    }

    /// <summary>
    ///     Validates the input and creates the request to run.
    /// </summary>
    /// <param name="result">Parsed input.</param>
    /// <param name="profile">
    ///     Profile selected in the suggestions. If null, the profile is looked up by its name ("@name"), which must be
    ///     unique.
    /// </param>
    /// <param name="request">Request to open the application, or null for the settings or on error.</param>
    /// <returns>Error message, or null if the input is valid.</returns>
    public static string TryCreateRequest(RunCommandParseResult result, ProfileInfo profile,
        out ApplicationRequest request)
    {
        request = null;

        // A profile selected in the suggestions is run with its settings, also if its name can't be typed (e.g. it
        // starts with a quote, which is parsed as a quoted name).
        if (profile != null && result.Command is { Type: RunCommandType.Application })
        {
            request = new ApplicationRequest(result.Command.Application) { Profile = profile };

            return null;
        }

        var error = GetParseErrorMessage(result);

        if (error != null)
            return error;

        if (result.Command.Type == RunCommandType.Setting)
            return null;

        // Profile ("@name" or selected in the suggestions)
        if (result.ProfileName != null)
        {
            if (profile == null)
            {
                // The profiles are not loaded until the (encrypted) profile file is unlocked.
                if (ConfigurationManager.Current.ProfileManagerShowUnlock)
                    return Strings.UnlockTheProfileFileMessage;

                // The name is compared like it is parsed (without surrounding whitespace and quotes).
                var profiles = GetProfiles(result.Command)
                    .Where(x => string.Equals(x.Name.Trim().Trim('"').Trim(), result.ProfileName,
                        StringComparison.OrdinalIgnoreCase))
                    .ToList();

                switch (profiles.Count)
                {
                    case 0:
                        return string.Format(Strings.ProfileXNotFound, result.ProfileName);
                    case > 1:
                        return string.Format(Strings.SeveralProfilesAreNamedXSelectOne, result.ProfileName);
                }

                profile = profiles[0];
            }

            request = new ApplicationRequest(result.Command.Application) { Profile = profile };

            return null;
        }

        // Only open the application (Lookup: show the lookup of the type)
        if (result.Target == null)
        {
            request = result.Type != null ? CreateRequest(result) : new ApplicationRequest(result.Command.Application);

            return null;
        }

        error = ValidateTarget(result);

        if (error != null)
            return error;

        request = CreateRequest(result);

        return null;
    }

    /// <summary>
    ///     Gets the message for a parse error.
    /// </summary>
    private static string GetParseErrorMessage(RunCommandParseResult result)
    {
        return result.Error switch
        {
            RunCommandParseError.None => null,
            RunCommandParseError.Empty => Strings.EnterACommand,
            RunCommandParseError.UnknownCommand => string.Format(Strings.UnknownCommandX, result.ErrorValue),
            RunCommandParseError.NoArguments => string.Format(Strings.CommandXDoesNotAcceptArguments, result.ErrorValue),
            RunCommandParseError.NoProfiles => string.Format(Strings.CommandXDoesNotSupportProfiles, result.ErrorValue),
            RunCommandParseError.MissingProfileName => Strings.EnterTheNameOfAProfileAfterAt,
            RunCommandParseError.UnknownArgument => string.Format(Strings.UnknownArgumentX, result.ErrorValue),
            RunCommandParseError.OnlyProfile => string.Format(Strings.CommandXOnlyAcceptsAProfile, result.ErrorValue),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Error, null)
        };
    }

    /// <summary>
    ///     Validates the target and the second argument with the validators of the application's input fields.
    /// </summary>
    private static string ValidateTarget(RunCommandParseResult result)
    {
        // Ping Monitor: the protocol from the input or the type, then the hosts / URLs and the port of it
        if (result.Command.Application == ApplicationName.PingMonitor && result.Target != null)
            return ValidatePingMonitorTarget(result);

        // Local console
        if (IsConsoleCommand(result.Command))
            return ValidateConsole(result.Target);

        ValidationRule targetValidator = result.Command.Application switch
        {
            ApplicationName.IPScanner or ApplicationName.PortScanner or ApplicationName.PingMonitor =>
                new MultipleHostsRangeValidator(),
            ApplicationName.Traceroute or ApplicationName.Terminal or ApplicationName.PuTTY
                or ApplicationName.TigerVNC => new IPAddressOrHostnameValidator(),
            ApplicationName.RemoteDesktop => new RemoteDesktopHostnameAndPortValidator(),
            ApplicationName.WebConsole => new HttpAndHttpsUriValidator(),
            ApplicationName.Whois => new DomainValidator(),
            ApplicationName.IPGeolocation => new IPAddressOrHostnameValidator(),
            ApplicationName.WakeOnLAN => new MACAddressValidator(),
            ApplicationName.SubnetCalculator => new IPv4IPv6SubnetValidator(),
            ApplicationName.Lookup => new NotEndWithSemicolonValidator(),
            ApplicationName.MDNSDiscovery => new MDNSServiceTypeValidator(),
            ApplicationName.SNTPLookup => new SNTPServersValidator(),
            _ => null
        };

        var error = Validate(targetValidator, result.Target);

        if (error != null)
            return error;

        // The Port Scanner needs ports (or a port profile), a new tab has none.
        if (result.Command.Argument == RunCommandArgument.Ports && result.Argument == null)
            return Strings.EnterValidPortOrPortRange;

        if (result.Argument != null)
        {
            ValidationRule argumentValidator = result.Command.Argument switch
            {
                RunCommandArgument.Ports => new PortsOrPortProfilesValidator(),
                RunCommandArgument.Port => new PingMonitorPortOrPortProfileValidator(),
                RunCommandArgument.Broadcast => new IPv4AddressValidator(),
                _ => null
            };

            error = result.Command.Argument switch
            {
                RunCommandArgument.DNSServer => ValidateDNSServer(result.Argument),
                RunCommandArgument.Subnet => ValidateSubnetArgument(result.Target, result.Argument),
                RunCommandArgument.Duration => ValidateDuration(result.Argument),
                RunCommandArgument.Console => ValidateConsole(result.Argument, true),
                _ => Validate(argumentValidator, result.Argument)
            };

            if (error != null)
                return error;
        }

        // RDAP: the query must match the type (e.g. "1.10" as ASN)
        if (result.Command.Application == ApplicationName.RDAP)
        {
            var parseError = RDAPQueryParser.TryParse(GetRDAPQueryType(result.Type), result.Target, out _);

            if (parseError != RDAPQueryParseError.None)
                return RDAPQueryValidator.GetErrorMessage(parseError);
        }

        return null;
    }

    /// <summary>
    ///     Validates the target of the Ping Monitor (see <see cref="PingMonitorTarget" />): resolved with the type, the
    ///     hosts and port like the input (ICMP / TCP) or the URLs (HTTP(S)).
    /// </summary>
    private static string ValidatePingMonitorTarget(RunCommandParseResult result)
    {
        var error = PingMonitorTarget.TryResolve(result.Target, result.Argument, result.Type,
            SettingsManager.Current.PingMonitor_PortProfiles, out var resolved);

        if (error != PingMonitorTargetError.None)
            return error switch
            {
                PingMonitorTargetError.MixedHostsAndUrls => Strings.HostsAndUrlsCannotBeMixedMessage,
                PingMonitorTargetError.InvalidUrl => Strings.EnterValidUrls,
                PingMonitorTargetError.PortIsPartOfUrl => Strings.PortIsPartOfTheUrlMessage,
                PingMonitorTargetError.IcmpHasNoPort => Strings.IcmpHasNoPortMessage,
                PingMonitorTargetError.HostCantBeUrl => Strings.HostCantBeUrlMessage,
                PingMonitorTargetError.InvalidHost => Strings.EnterValidHosts,
                PingMonitorTargetError.UnknownType => string.Format(Strings.UnknownArgumentX, result.Type),
                _ => Strings.EnterValidPortOrPortProfile
            };

        if (resolved.Method == HostMonitorMethod.HTTP)
            return HttpUrlHelper.TryParseList(resolved.Target, out _) ? null : Strings.EnterValidUrls;

        return Validate(new MultipleHostsRangeValidator(), resolved.Target) ??
               (resolved.Port == null ? null : Validate(new PingMonitorPortOrPortProfileValidator(), resolved.Port));
    }

    /// <summary>
    ///     Validates the DNS server argument: names of configured DNS servers (case-insensitive) and / or custom DNS
    ///     servers in the format of the DNS lookup (IP address or host with a domain, optional port), separated by ";"
    ///     (e.g. "google;cloudflare;9.9.9.9"). A single word that is neither (e.g. a mistyped type like "aaa") is an
    ///     unknown argument instead of a DNS server.
    /// </summary>
    private static string ValidateDNSServer(string dnsServer)
    {
        var invalidEntry = DNSServer.GetInvalidEntries(dnsServer, SettingsManager.Current.DNSLookup_DNSServers,
            hostnameNeedsDomain: true).FirstOrDefault();

        return invalidEntry == null ? null : string.Format(Strings.UnknownArgumentX, invalidEntry);
    }

    /// <summary>
    ///     Checks if the target of the command is a console (Terminal: "terminal wsl") and not a host.
    /// </summary>
    /// <param name="command">Command.</param>
    /// <returns>True if the target is a console.</returns>
    public static bool IsConsoleCommand(RunCommandDefinition command)
    {
        return command is { Application: ApplicationName.Terminal, TargetIsHost: false };
    }

    /// <summary>
    ///     Gets the consoles of the Terminal.
    /// </summary>
    /// <param name="onlyPowerShell">Only the ones that can connect to a host.</param>
    /// <returns>Consoles.</returns>
    public static IEnumerable<ConsoleInfo> GetConsoles(bool onlyPowerShell = false)
    {
        return SettingsManager.Current.Terminal_Consoles.Where(x => !onlyPowerShell || x.IsPowerShell);
    }

    /// <summary>
    ///     Validates the name of a console of the Terminal (case-insensitive).
    /// </summary>
    private static string ValidateConsole(string name, bool onlyPowerShell = false)
    {
        return ConsoleManager.Find([.. GetConsoles(onlyPowerShell)], Guid.Empty, name) != null
            ? null
            : string.Format(Strings.UnknownArgumentX, name);
    }

    /// <summary>
    ///     Validates the duration of the mDNS Discovery tool: one of the durations that can be selected in the tool
    ///     (seconds, 0 = until stopped).
    /// </summary>
    private static string ValidateDuration(string duration)
    {
        return int.TryParse(duration, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) &&
               MDNSBrowser.Durations.Contains(seconds)
            ? null
            : string.Format(Strings.MDNSDiscovery_EnterValidDuration, string.Join(", ", MDNSBrowser.Durations));
    }

    /// <summary>
    ///     Validates the second argument of the Subnet Calculator: a new subnet mask or CIDR (Subnetting), which must be
    ///     between the CIDR of the subnet and the maximum of the address family, or a second subnet of the same address
    ///     family (Supernetting).
    /// </summary>
    private static string ValidateSubnetArgument(string subnet, string argument)
    {
        if (!IPAddressHelper.TryParseSubnet(subnet, out var network))
            return Strings.EnterValidSubnet;

        if (!IsSubnetmaskOrCidr(argument))
        {
            if (!IPAddressHelper.TryParseSubnet(argument, out var network2))
                return Strings.EnterValidSubnet;

            return network.AddressFamily == network2.AddressFamily ? null : Strings.SubnetsMustBeBothIPv4OrBothIPv6;
        }

        if (Subnetmask.TryGetNewCidr(network, argument, out _))
            return null;

        var (minCidr, maxCidr) = Subnetmask.GetSubnettingCidrRange(network);

        return string.Format(Strings.EnterSubnetmaskOrCIDRBetweenXAndY, minCidr, maxCidr);
    }

    private static bool IsSubnetmaskOrCidr(string value)
    {
        return Validate(new IPv4IPv6SubnetmaskOrCIDRValidator(), value) == null;
    }

    private static string Validate(ValidationRule validator, string value)
    {
        if (validator == null)
            return null;

        var validationResult = validator.Validate(value, CultureInfo.CurrentCulture);

        return validationResult.IsValid ? null : validationResult.ErrorContent as string;
    }

    /// <summary>
    ///     Creates the request with the options of the application.
    /// </summary>
    private static ApplicationRequest CreateRequest(RunCommandParseResult result)
    {
        return result.Command.Application switch
        {
            ApplicationName.DNSLookup => new DNSLookupRequest
            {
                Target = result.Target,
                // A configured DNS server is matched by its name (case-insensitive), otherwise it's a custom server.
                DNSServer = GetDNSServers().FirstOrDefault(x =>
                    string.Equals(x, result.Argument, StringComparison.OrdinalIgnoreCase)) ?? result.Argument,
                // Without a type, the DNS lookup uses PTR for IP addresses and its selected type for hosts.
                QueryType = result.Type != null ? Enum.Parse<QueryType>(result.Type, true) : null
            },
            // Ports and / or port profiles (e.g. "webserver;8080"), resolved by the Port Scanner (shown as entered).
            ApplicationName.PortScanner => new PortScannerRequest
            {
                Target = result.Target,
                Ports = result.Argument
            },
            // Hosts (ICMP, TCP with the port) or URLs (HTTP(S)), resolved with the type; the Ping Monitor sets the
            // protocol from it (validated before)
            ApplicationName.PingMonitor => PingMonitorTarget.TryResolve(result.Target, result.Argument, result.Type,
                    SettingsManager.Current.PingMonitor_PortProfiles, out var pingMonitorTarget) ==
                PingMonitorTargetError.None
                    ? new PingMonitorRequest
                    {
                        Target = pingMonitorTarget.Target,
                        Port = pingMonitorTarget.Method == HostMonitorMethod.TCP ? pingMonitorTarget.Port : null
                    }
                    : new PingMonitorRequest { Target = result.Target, Port = result.Argument },
            ApplicationName.WakeOnLAN => new WakeOnLANRequest { Target = result.Target, Broadcast = result.Argument },
            ApplicationName.MDNSDiscovery => new MDNSDiscoveryRequest
            {
                Target = result.Target,
                Duration = result.Argument != null ? int.Parse(result.Argument, CultureInfo.InvariantCulture) : null
            },
            ApplicationName.RDAP => new RDAPRequest { Target = result.Target, QueryType = GetRDAPQueryType(result.Type) },
            ApplicationName.Traceroute => new TracerouteRequest
            {
                Target = result.Target,
                Mode = result.Type != null ? TracerouteModeTypes[result.Type] : TracerouteMode.Trace
            },
            // The argument is a new subnet mask (Subnetting) or a second subnet (Supernetting).
            ApplicationName.SubnetCalculator => SubnetCalculatorModeHelper.GetMode(result.Target, result.Argument) ==
                                                SubnetCalculatorMode.Subnetting
                ? new SubnetCalculatorRequest { Target = result.Target, NewSubnetmask = result.Argument }
                : new SubnetCalculatorRequest { Target = result.Target, Subnet2 = result.Argument },
            ApplicationName.Terminal => IsConsoleCommand(result.Command)
                ? new TerminalRequest { Console = result.Target }
                : new TerminalRequest { Target = result.Target, Console = result.Argument },
            ApplicationName.Lookup => new LookupRequest { Target = result.Target, Type = LookupTypes[result.Type] },
            _ => new ApplicationRequest(result.Command.Application) { Target = result.Target }
        };
    }

    private static RDAPQueryType GetRDAPQueryType(string type)
    {
        return type != null ? RDAPTypes[type] : RDAPQueryType.Auto;
    }

    /// <summary>
    ///     Creates the commands of all applications and the settings. Commands and aliases are lowercase English keywords
    ///     (not translated); the applications are shown with their translated name.
    /// </summary>
    private static List<RunCommandDefinition> CreateCommands()
    {
        // Parts of the syntax, e.g. "<Hosts> [Ports]"
        static RunCommandSyntaxPart Target(string name) =>
            RunCommandSyntaxPart.Required(RunCommandSyntaxPartKind.Target, name);

        static RunCommandSyntaxPart Argument(string name) =>
            RunCommandSyntaxPart.Optional(RunCommandSyntaxPartKind.Argument, name);

        var type = RunCommandSyntaxPart.Optional(RunCommandSyntaxPartKind.Type, Strings.Type);

        var commands = ApplicationManager.GetNames().Where(x => x != ApplicationName.None).Select(name => name switch
        {
            ApplicationName.IPScanner => Create(name, ["ipscan"], [Target(Strings.IPRange)]),
            ApplicationName.PortScanner => Create(name, ["portscan"],
            [
                Target(Strings.Hosts),
                RunCommandSyntaxPart.Required(RunCommandSyntaxPartKind.Argument,
                    $"{Strings.Ports} | {Strings.PortProfile}")
            ], RunCommandArgument.Ports),
            // Protocol from the input (port = TCP, http(s) URLs = HTTP(S), otherwise ICMP) or the type, see
            // PingMonitorTarget
            ApplicationName.PingMonitor => Create(name, ["ping"],
            [
                Target($"{Strings.Hosts} | {Strings.URL}"),
                RunCommandSyntaxPart.Optional(RunCommandSyntaxPartKind.Argument,
                    $"{Strings.Port} | {Strings.PortProfile}"),
                new RunCommandSyntaxPart(RunCommandSyntaxPartKind.Type, Strings.Protocol,
                    $"[{string.Join("|", PingMonitorTarget.Types)}]")
            ], RunCommandArgument.Port, [.. PingMonitorTarget.Types],
                // "ping 10.0.0.1 tcp https": after tcp, a protocol word is the port profile (e.g. HTTPS = 443)
                typesWithKeywordArgument: ["tcp"]),
            // Mode keyword, without one always a single trace (independent of the last used mode)
            ApplicationName.Traceroute => Create(name, ["trace", "tracert"],
            [
                Target(Strings.Host),
                new RunCommandSyntaxPart(RunCommandSyntaxPartKind.Type, Strings.Mode,
                    $"[{string.Join("|", TracerouteModeTypes.Keys)}]")
            ], types: [.. TracerouteModeTypes.Keys]),
            ApplicationName.DNSLookup => Create(name, ["dns", "nslookup"],
                [Target(Strings.Hosts), Argument(Strings.DNSServer), type], RunCommandArgument.DNSServer,
                [.. DNSLookup.QueryTypes.Select(x => x.ToString().ToLowerInvariant()).Order()]),
            ApplicationName.RemoteDesktop => Create(name, ["rdp", "mstsc"],
            [
                new RunCommandSyntaxPart(RunCommandSyntaxPartKind.Target, Strings.Host,
                    $"<{Strings.Host}>[:<{Strings.Port}>]")
            ]),
            ApplicationName.Terminal => Create(name, ["ps", "pwsh"], [Target(Strings.Host), Argument(Strings.Console)],
                RunCommandArgument.Console, command: "powershell"),
            ApplicationName.PuTTY => Create(name, ["ssh"], [Target(Strings.Host)]),
            ApplicationName.TigerVNC => Create(name, ["vnc"], [Target(Strings.Host)]),
            ApplicationName.WebConsole => Create(name, ["web"], [Target(Strings.URL)]),
            ApplicationName.SNMP => Create(name, [], [Target(Strings.Host)]),
            ApplicationName.RDAP => Create(name, [], [Target(Strings.Query), type], types: [.. RDAPTypes.Keys]),
            ApplicationName.Whois => Create(name, [], [Target(Strings.Domain)]),
            ApplicationName.IPGeolocation => Create(name, ["geo"], [Target(Strings.Host)]),
            // No target, but profiles: selects the profile and fills in its values (never applied, see the view model)
            ApplicationName.NetworkInterface => Create(name, [], null, supportsProfile: true),
            ApplicationName.LLDPCDPCapture => Create(name, ["lldp", "cdp"], null),
            ApplicationName.MDNSDiscovery => Create(name, ["mdns", "dnssd"],
                [Target(Strings.MDNSDiscovery_ServiceType), Argument(Strings.DurationS)], RunCommandArgument.Duration,
                supportsProfile: false),
            ApplicationName.SNTPLookup => Create(name, ["sntp", "ntp"], [Target(Strings.SNTPServer)],
                supportsProfile: false),
            ApplicationName.WakeOnLAN => Create(name, ["wol"], [Target(Strings.MACAddress), Argument(Strings.Broadcast)],
                RunCommandArgument.Broadcast),
            ApplicationName.SubnetCalculator => Create(name, ["subnet", "ipcalc"],
                [Target(Strings.Subnet), Argument($"{Strings.NewSubnetMask} | {Strings.Subnet2}")],
                RunCommandArgument.Subnet, supportsProfile: false),
            ApplicationName.Lookup => Create(name, [],
            [
                new RunCommandSyntaxPart(RunCommandSyntaxPartKind.Type, Strings.Type,
                    $"<{string.Join("|", LookupTypes.Keys)}>"),
                Target(Strings.Query)
            ], types: [.. LookupTypes.Keys], supportsProfile: false, typeBeforeTarget: true),
            _ => Create(name, [], null)
        }).ToList();

        // The Terminal has two commands: "powershell <host>" connects to a host, "terminal <console>" starts a local
        // console. The first one is suggested for a host.
        commands.Insert(commands.FindIndex(x => x.Application == ApplicationName.Terminal) + 1,
            Create(ApplicationName.Terminal, [], [Target(Strings.Console)], targetIsHost: false));

        commands.Add(new RunCommandDefinition
        {
            Type = RunCommandType.Setting,
            Application = ApplicationName.None,
            Command = "settings"
        });

        return commands;
    }

    /// <summary>
    ///     Creates the command of an application.
    /// </summary>
    /// <param name="application">Application.</param>
    /// <param name="aliases">Short forms of the command.</param>
    /// <param name="syntaxParts">Syntax of the arguments, or null if the command accepts no target.</param>
    /// <param name="argument">Second argument after the target.</param>
    /// <param name="types">Type keywords.</param>
    /// <param name="supportsProfile">The application has profiles (default: if it accepts a target).</param>
    /// <param name="typeBeforeTarget">The type keyword comes before the target.</param>
    /// <param name="typesWithKeywordArgument">Type keywords after which another one is the second argument.</param>
    /// <param name="command">Command, if it isn't the name of the application.</param>
    /// <param name="targetIsHost">Set to false if the target of a host tool isn't a host.</param>
    private static RunCommandDefinition Create(ApplicationName application, string[] aliases,
        RunCommandSyntaxPart[] syntaxParts, RunCommandArgument argument = RunCommandArgument.None,
        string[] types = null, bool? supportsProfile = null, bool typeBeforeTarget = false,
        string[] typesWithKeywordArgument = null, string command = null, bool targetIsHost = true)
    {
        var supportsTarget = syntaxParts != null;

        // Applications that accept a target support profiles, unless they have none (e.g. Subnet Calculator). Without
        // a target only if set (Network Interface: the profile is optional).
        var profile = supportsProfile ?? supportsTarget;

        return new RunCommandDefinition
        {
            Type = RunCommandType.Application,
            Application = application,
            Command = command ?? application.ToString().ToLowerInvariant(),
            Aliases = aliases,
            SupportsTarget = supportsTarget,
            // The target of the host tools (also the Port Scanner, which is not suggested for a host)
            TargetIsHost = supportsTarget && targetIsHost &&
                           (HostApplications.Contains(application) || application == ApplicationName.PortScanner),
            // The Ping Monitor checks http(s) URLs with HTTP(S)
            TargetKeepsHttpUrls = application == ApplicationName.PingMonitor,
            SupportsProfile = profile,
            Argument = argument,
            Types = types ?? [],
            TypesWithKeywordArgument = typesWithKeywordArgument ?? [],
            TypeBeforeTarget = typeBeforeTarget,
            SyntaxParts = profile
                ? supportsTarget
                    ? [.. syntaxParts, RunCommandSyntaxPart.Profile(Strings.Profile)]
                    : [RunCommandSyntaxPart.OptionalProfile(Strings.Profile)]
                : syntaxParts ?? []
        };
    }
}
