using System;
using System.Collections.Generic;
using System.Linq;
using System.Management.Automation.Runspaces;
using System.Threading;
using System.Threading.Tasks;
using SMA = System.Management.Automation;
using log4net;

namespace NETworkManager.Models.Firewall;

/// <summary>
/// Provides static methods to read and modify Windows Firewall rules via PowerShell.
/// All operations share a single <see cref="Runspace"/> that is lazily initialized on
/// first use with the required execution policy and the <c>NetSecurity</c> module imported,
/// reducing per-call overhead. A <see cref="SemaphoreSlim"/> serializes access so the
/// runspace is never used concurrently.
/// </summary>
public class Firewall
{
    #region Variables

    /// <summary>
    /// The logger for this class.
    /// </summary>
    private static readonly ILog Log = LogManager.GetLogger(typeof(Firewall));

    /// <summary>
    /// Prefix applied to the <c>DisplayName</c> of every rule managed by NETworkManager.
    /// Used to scope <c>Get-NetFirewallRule</c> queries to only our own rules.
    /// </summary>
    public const string RuleIdentifier = "NETworkManager_";

    /// <summary>
    /// Ensures that only one PowerShell pipeline runs on <see cref="SharedRunspace"/> at a time.
    /// </summary>
    private static readonly SemaphoreSlim RunspaceLock = new(1, 1);

    /// <summary>
    /// Shared PowerShell runspace, see <see cref="SharedRunspace"/>.
    /// </summary>
    private static Runspace _sharedRunspace;

    /// <summary>
    /// Returns the shared runspace. It is created and configured on first access, which is the initial load
    /// of the rules when the Firewall view is opened for the first time. If the runspace could not be created
    /// (e.g. the <c>NetSecurity</c> module failed to load) or is broken, it is created again on the next access,
    /// so a temporary error doesn't break the Firewall until the application is restarted.
    /// Must only be accessed while <see cref="RunspaceLock"/> is held.
    /// </summary>
    private static Runspace SharedRunspace
    {
        get
        {
            if (_sharedRunspace?.RunspaceStateInfo.State == RunspaceState.Opened)
                return _sharedRunspace;

            _sharedRunspace?.Dispose();
            _sharedRunspace = null;

            var runspace = RunspaceFactory.CreateRunspace();

            try
            {
                runspace.Open();

                using var ps = SMA.PowerShell.Create();
                ps.Runspace = runspace;
                ps.AddScript(@"
Set-ExecutionPolicy -ExecutionPolicy Bypass -Scope Process
Import-Module NetSecurity -ErrorAction Stop").Invoke();
            }
            catch
            {
                runspace.Dispose();
                throw;
            }

            _sharedRunspace = runspace;

            return runspace;
        }
    }

    #endregion

    /// <summary>
    /// PowerShell expression that maps a rule (<c>$rule</c>) and its filters (<c>$portFilter</c>,
    /// <c>$addressFilter</c>, <c>$appFilter</c>, <c>$ifTypeFilter</c>, <c>$svcFilter</c>, <c>$ifFilter</c>, <c>$secFilter</c>)
    /// to the object parsed by <see cref="GetRulesAsync"/>.
    /// Shared by the query for rules managed by NETworkManager and the query for all rules.
    /// </summary>
    private const string RuleProjectionScript = @"[PSCustomObject]@{
        Id            = $rule.ID
        DisplayName   = $rule.DisplayName
        Enabled       = ($rule.Enabled -eq 'True')
        Description   = $rule.Description
        Direction     = [string]$rule.Direction
        Action        = [string]$rule.Action
        Protocol      = $portFilter.Protocol
        LocalPort     = ($portFilter.LocalPort   -join ',')
        RemotePort    = ($portFilter.RemotePort  -join ',')
        LocalAddress  = ($addressFilter.LocalAddress  -join ',')
        RemoteAddress = ($addressFilter.RemoteAddress -join ',')
        Profile       = [string]$rule.Profile
        InterfaceType = [string]$ifTypeFilter.InterfaceType
        Program       = [string]$appFilter.Program
        SourceType    = [string]$rule.PolicyStoreSourceType
        IcmpType      = ($portFilter.IcmpType -join ',')
        Service       = [string]$svcFilter.Service
        Package       = [string]$appFilter.Package
        InterfaceAlias = ($ifFilter.InterfaceAlias -join ',')
        LocalUser      = [string]$secFilter.LocalUser
        RemoteUser     = [string]$secFilter.RemoteUser
        RemoteMachine  = [string]$secFilter.RemoteMachine
        Authentication = [string]$secFilter.Authentication
        Encryption     = [string]$secFilter.Encryption
        DynamicTarget     = [string]$portFilter.DynamicTarget
        Owner             = [string]$rule.Owner
        PackageFamilyName = [string]$rule.PackageFamilyName
        PolicyAppId       = [string]$rule.PolicyAppId
        Platform          = ($rule.Platform -join ',')
        HasAllFilters     = ($null -notin @($portFilter, $addressFilter, $appFilter, $ifTypeFilter, $svcFilter, $ifFilter, $secFilter))
        RemoteDynamicKeywordAddresses = ($rule.RemoteDynamicKeywordAddresses -join ',')
    }";

    #region Methods

    /// <summary>
    /// Number of rules up to which the filters (ports, addresses, ...) are queried per rule. For more rules, the
    /// filters of all rules in the policy store are queried once and matched by <c>InstanceID</c>, which is faster
    /// than one query per rule and filter type, but has a fixed cost (all rules on the system, often 500+).
    /// </summary>
    private const int BulkFilterQueryThreshold = 10;

    /// <summary>
    /// Builds the PowerShell script that queries the rules and their filters and maps them with
    /// <see cref="RuleProjectionScript"/>.
    /// </summary>
    /// <param name="onlyManagedRules">
    /// <see langword="true"/> to query only rules managed by NETworkManager (local store); <see langword="false"/> to
    /// query all active rules.
    /// </param>
    private static string BuildGetRulesScript(bool onlyManagedRules)
    {
        var rulesQuery = onlyManagedRules
            ? $"Get-NetFirewallRule -DisplayName '{RuleIdentifier}*'"
            : "Get-NetFirewallRule -PolicyStore ActiveStore";

        // Get-NetFirewallRule uses the PersistentStore (local rules) by default
        var policyStore = onlyManagedRules ? "PersistentStore" : "ActiveStore";

        // All rules are always many rules, so the filters are always queried at once
        var threshold = onlyManagedRules ? BulkFilterQueryThreshold : 0;

        return $@"
$rules = @({rulesQuery})
$bulk = $rules.Count -gt {threshold}
if ($bulk) {{
    $pf = @{{}}; Get-NetFirewallPortFilter -PolicyStore {policyStore} | ForEach-Object {{ $pf[$_.InstanceID] = $_ }}
    $af = @{{}}; Get-NetFirewallAddressFilter -PolicyStore {policyStore} | ForEach-Object {{ $af[$_.InstanceID] = $_ }}
    $app = @{{}}; Get-NetFirewallApplicationFilter -PolicyStore {policyStore} | ForEach-Object {{ $app[$_.InstanceID] = $_ }}
    $if = @{{}}; Get-NetFirewallInterfaceTypeFilter -PolicyStore {policyStore} | ForEach-Object {{ $if[$_.InstanceID] = $_ }}
    $sf = @{{}}; Get-NetFirewallServiceFilter -PolicyStore {policyStore} | ForEach-Object {{ $sf[$_.InstanceID] = $_ }}
    $inf = @{{}}; Get-NetFirewallInterfaceFilter -PolicyStore {policyStore} | ForEach-Object {{ $inf[$_.InstanceID] = $_ }}
    $sec = @{{}}; Get-NetFirewallSecurityFilter -PolicyStore {policyStore} | ForEach-Object {{ $sec[$_.InstanceID] = $_ }}
    # The filters are matched by InstanceID. If an ID occurs more than once (e.g. a local and a Group Policy rule
    # with the same ID), the filters of these rules are queried per rule, so they are not mixed up.
    $count = @{{}}; foreach ($rule in $rules) {{ $count[$rule.InstanceID]++ }}
}}
$list = [System.Collections.Generic.List[PSCustomObject]]::new($rules.Count)
foreach ($rule in $rules) {{
    $id = $rule.InstanceID
    if (-not $bulk -or $count[$id] -gt 1) {{
        $portFilter    = $rule | Get-NetFirewallPortFilter
        $addressFilter = $rule | Get-NetFirewallAddressFilter
        $appFilter     = $rule | Get-NetFirewallApplicationFilter
        $ifTypeFilter  = $rule | Get-NetFirewallInterfaceTypeFilter
        $svcFilter     = $rule | Get-NetFirewallServiceFilter
        $ifFilter      = $rule | Get-NetFirewallInterfaceFilter
        $secFilter     = $rule | Get-NetFirewallSecurityFilter
    }} else {{
        $portFilter    = $pf[$id]
        $addressFilter = $af[$id]
        $appFilter     = $app[$id]
        $ifTypeFilter  = $if[$id]
        $svcFilter     = $sf[$id]
        $ifFilter      = $inf[$id]
        $secFilter     = $sec[$id]
    }}
    $list.Add({RuleProjectionScript})
}}
$list";
    }

    /// <summary>
    /// Retrieves Windows Firewall rules and maps each one to a <see cref="FirewallRule"/> object.
    /// When <paramref name="onlyManagedRules"/> is <see langword="true"/>, only rules from the local store whose display name
    /// starts with <see cref="RuleIdentifier"/> are returned; otherwise all active rules on the system are returned
    /// (including rules from Group Policy, MDM or created by Windows at runtime, see <see cref="FirewallRule.Source"/>).
    /// If the query fails completely, an exception is thrown. If only parts of it fail (e.g. a filter could not be
    /// queried or a single rule could not be parsed), the loaded rules are returned together with the errors, so the
    /// user can be told that the list may be incomplete.
    /// </summary>
    /// <param name="onlyManagedRules">
    /// <see langword="true"/> to query only rules managed by NETworkManager; <see langword="false"/> to query all system firewall rules.
    /// </param>
    /// <returns>
    /// The <see cref="FirewallRule"/> objects representing the matching rules, and the errors that occurred
    /// (empty if the rules were loaded without errors).
    /// </returns>
    /// <exception cref="Exception">
    /// Thrown when PowerShell reports errors and no rule was returned (e.g. the firewall service is not running).
    /// </exception>
    public static async Task<(List<FirewallRule> Rules, List<string> Errors)> GetRulesAsync(bool onlyManagedRules = true)
    {
        await RunspaceLock.WaitAsync();
        try
        {
            return await Task.Run(() =>
            {
                var rules = new List<FirewallRule>();

                using var ps = SMA.PowerShell.Create();
                ps.Runspace = SharedRunspace;

                ps.AddScript(BuildGetRulesScript(onlyManagedRules));

                var results = ps.Invoke();

                // No rule found (e.g. no rules managed by NETworkManager yet) is not an error. Only for the rule query:
                // a filter that is not found (e.g. the rule was deleted while loading) would show the rule as unrestricted.
                var errors = ps.Streams.Error
                    .Where(error => !(error.FullyQualifiedErrorId?.StartsWith("CmdletizationQuery_NotFound", StringComparison.Ordinal) == true &&
                                      error.InvocationInfo?.MyCommand?.Name == "Get-NetFirewallRule"))
                    .Select(error => error.ToString())
                    .ToList();

                foreach (var error in errors)
                    Log.Warn($"PowerShell error: {error}");

                if (errors.Count > 0 && results.Count == 0)
                    throw new Exception(string.Join("; ", errors));

                foreach (var result in results)
                {
                    try
                    {
                        // Use ToString() (not "as string"), because the value can be wrapped in a PSObject
                        rules.Add(FirewallRuleParser.Parse(name => result.Properties[name]?.Value?.ToString()));
                    }
                    catch (Exception ex)
                    {
                        Log.Warn($"Failed to parse firewall rule: {ex.Message}");

                        errors.Add(ex.Message);
                    }
                }

                return (rules, errors);
            });
        }
        finally
        {
            RunspaceLock.Release();
        }
    }

    /// <summary>
    /// Enables or disables the given <paramref name="rules"/> by running
    /// <c>Enable-NetFirewallRule</c> or <c>Disable-NetFirewallRule</c> against the rules'
    /// internal <see cref="FirewallRule.Id"/>. The cmdlet is run for all rules (also for rules that already
    /// seem to be in the target state, since the state may have changed outside the application).
    /// Nothing is changed if one of the rules no longer exists.
    /// </summary>
    /// <param name="rules">
    /// The firewall rules to modify.
    /// </param>
    /// <param name="enabled">
    /// <see langword="true"/> to enable the rules; <see langword="false"/> to disable them.
    /// </param>
    /// <exception cref="Exception">
    /// Thrown when a rule no longer exists or the PowerShell pipeline reports one or more errors.
    /// </exception>
    public static Task SetRulesEnabledAsync(IEnumerable<FirewallRule> rules, bool enabled)
    {
        return InvokeRuleCommandAsync(enabled ? "Enable-NetFirewallRule" : "Disable-NetFirewallRule",
            rules.Select(rule => rule.Id).ToList());
    }

    /// <summary>
    /// Permanently removes the given <paramref name="rules"/> by running
    /// <c>Remove-NetFirewallRule</c> against the rules' internal <see cref="FirewallRule.Id"/>.
    /// Nothing is deleted if one of the rules no longer exists.
    /// </summary>
    /// <param name="rules">
    /// The firewall rules to delete.
    /// </param>
    /// <exception cref="Exception">
    /// Thrown when a rule no longer exists or the PowerShell pipeline reports one or more errors.
    /// </exception>
    public static Task DeleteRulesAsync(IEnumerable<FirewallRule> rules)
    {
        return InvokeRuleCommandAsync("Remove-NetFirewallRule", rules.Select(rule => rule.Id).ToList());
    }

    /// <summary>
    /// Runs the given firewall cmdlet (e.g. <c>Enable-NetFirewallRule</c>) for all rule IDs in a
    /// single PowerShell call. It is checked first that all rules still exist, otherwise nothing is changed.
    /// This is not a transaction: if the cmdlet fails for a single rule (e.g. access denied), the other
    /// rules may already be changed.
    /// </summary>
    /// <param name="command">
    /// The cmdlet to run. Must accept the rules via the pipeline.
    /// </param>
    /// <param name="ids">
    /// The internal IDs of the rules. Nothing is done if the list is empty.
    /// </param>
    /// <exception cref="FirewallRuleNotFoundException">
    /// Thrown when a rule no longer exists.
    /// </exception>
    /// <exception cref="Exception">
    /// Thrown when the PowerShell pipeline reports one or more errors.
    /// </exception>
    private static async Task InvokeRuleCommandAsync(string command, IReadOnlyCollection<string> ids)
    {
        if (ids.Count == 0)
            return;

        await RunspaceLock.WaitAsync();
        try
        {
            await Task.Run(() =>
            {
                using var ps = SMA.PowerShell.Create();
                ps.Runspace = SharedRunspace;

                ps.AddScript($@"
{BuildGetRulesByIdScript(ids)}
$rules | {command}");
                var results = ps.Invoke();

                ThrowIfRuleNotFound(results);

                if (ps.Streams.Error.Count > 0)
                    throw new Exception(string.Join("; ", ps.Streams.Error));
            });
        }
        finally
        {
            RunspaceLock.Release();
        }
    }

    /// <summary>
    /// Builds a PowerShell script that gets the rules with the given IDs and stores them in <c>$rules</c>.
    /// If one of the rules no longer exists, <see cref="RuleNotFoundMarker"/> is returned and the script is stopped,
    /// so nothing is changed in this case (see <see cref="ThrowIfRuleNotFound"/>).
    /// The IDs of rules not created by NETworkManager can contain wildcard characters (e.g. <c>"[x64]"</c> in
    /// rules created by Windows for a program). Since <c>-Name</c> supports wildcards (including the backtick as
    /// escape character), these rules are found by comparing the names instead, otherwise a different or no rule could be changed.
    /// </summary>
    /// <param name="ids">
    /// The internal IDs of the rules.
    /// </param>
    private static string BuildGetRulesByIdScript(IReadOnlyCollection<string> ids) => $@"
$ids = {FirewallScriptBuilder.ToPsArray(ids)}
if ($ids | Where-Object {{ $_ -match '[\[\]\*\?`]' }}) {{
    $rules = @(Get-NetFirewallRule | Where-Object {{ $ids -contains $_.Name }})
}} else {{
    $rules = @(Get-NetFirewallRule -Name $ids -ErrorAction SilentlyContinue)
}}
if ($rules.Count -ne $ids.Count) {{
    return '{RuleNotFoundMarker}'
}}";

    /// <summary>
    /// Value returned by the script of <see cref="BuildGetRulesByIdScript"/> if a rule no longer exists.
    /// </summary>
    private const string RuleNotFoundMarker = "NETworkManager_FirewallRuleNotFound";

    /// <summary>
    /// Throws a <see cref="FirewallRuleNotFoundException"/> if the script of <see cref="BuildGetRulesByIdScript"/>
    /// returned <see cref="RuleNotFoundMarker"/>.
    /// </summary>
    /// <param name="results">The results of the PowerShell invocation.</param>
    private static void ThrowIfRuleNotFound(IEnumerable<SMA.PSObject> results)
    {
        if (results.Any(result => result?.BaseObject is string value && value == RuleNotFoundMarker))
            throw new FirewallRuleNotFoundException();
    }

    /// <summary>
    /// Updates the existing rule <paramref name="original"/> with the properties of <paramref name="updated"/>
    /// using <c>Set-NetFirewallRule</c>. Only changed properties are set, so properties that are not
    /// supported by NETworkManager (e.g. rule group, service or ICMP types) and the internal ID are kept.
    /// Nothing is done if no property was changed.
    /// </summary>
    /// <param name="original">
    /// The rule as it was loaded (used to identify the rule and to detect the changes).
    /// </param>
    /// <param name="updated">
    /// The rule with the new properties.
    /// </param>
    /// <exception cref="FirewallRuleNotFoundException">
    /// Thrown when the rule no longer exists.
    /// </exception>
    /// <exception cref="Exception">
    /// Thrown when the PowerShell pipeline reports one or more errors.
    /// </exception>
    public static async Task UpdateRuleAsync(FirewallRule original, FirewallRule updated)
    {
        var paramsScript = FirewallScriptBuilder.BuildUpdateParamsScript(original, updated);

        if (paramsScript == null)
            return;

        await RunspaceLock.WaitAsync();
        try
        {
            await Task.Run(() =>
            {
                using var ps = SMA.PowerShell.Create();
                ps.Runspace = SharedRunspace;

                ps.AddScript($@"
{BuildGetRulesByIdScript([original.Id])}
{paramsScript}
$rules | Set-NetFirewallRule @params");
                var results = ps.Invoke();

                ThrowIfRuleNotFound(results);

                if (ps.Streams.Error.Count > 0)
                    throw new Exception(string.Join("; ", ps.Streams.Error));
            });
        }
        finally
        {
            RunspaceLock.Release();
        }
    }

    /// <summary>
    /// Creates a new Windows Firewall rule with the properties specified in <paramref name="rule"/>.
    /// The rule's <see cref="FirewallRule.Name"/> is prefixed with <see cref="RuleIdentifier"/> so
    /// it is picked up by <see cref="GetRulesAsync"/> on the next refresh.
    /// </summary>
    /// <param name="rule">
    /// The firewall rule to create.
    /// </param>
    /// <exception cref="Exception">
    /// Thrown when the PowerShell pipeline reports one or more errors.
    /// </exception>
    public static async Task AddRuleAsync(FirewallRule rule)
    {
        await RunspaceLock.WaitAsync();
        try
        {
            await Task.Run(() =>
            {
                using var ps = SMA.PowerShell.Create();
                ps.Runspace = SharedRunspace;

                ps.AddScript(FirewallScriptBuilder.BuildAddScript(rule));
                ps.Invoke();

                if (ps.Streams.Error.Count > 0)
                    throw new Exception(string.Join("; ", ps.Streams.Error));
            });
        }
        finally
        {
            RunspaceLock.Release();
        }
    }

    #endregion
}