using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using NETworkManager.Localization.Resources;
using NETworkManager.Utilities;

namespace NETworkManager.Models.RDAP;

/// <summary>
///     Values of an RDAP response (registry or registrar) as shown in the RDAP view and in the text export.
/// </summary>
public class RDAPObjectInfo
{
    /// <summary>
    ///     Number of contacts up to which their details are shown at the start.
    /// </summary>
    private const int MaxExpandedContacts = 3;

    /// <summary>
    ///     Creates the values of an RDAP result.
    /// </summary>
    /// <param name="result">RDAP result.</param>
    /// <param name="title">Title of the result (e.g. "Registry").</param>
    public RDAPObjectInfo(RDAPResult result, string title)
    {
        Title = title;
        RequestUrl = result.RequestUrl;
        FormattedJson = result.FormattedJson;

        var response = result.Response;

        AddDetails(response);

        // Broken servers may send null items in an array, so they are skipped (OfType).
        Events = response.Events?.OfType<RDAPEvent>()
            .Select(x => new RDAPEventItem(x.EventAction, RDAPDateParser.ToLocalString(x.EventDate), x.EventActor,
                RDAPDateParser.TryParse(x.EventDate, out var date) ? date : null))
            .ToList() ?? [];

        Nameservers = response.Nameservers?.OfType<RDAPObject>()
            .Select(x => new RDAPNameserverItem(
                FormatDomain(x.LdhName, x.UnicodeName),
                FormatIPAddresses(x.IPAddresses),
                CreateOpenInTarget(x)))
            .ToList() ?? [];

        DSData = response.SecureDNS?.DSData?.OfType<RDAPDSData>()
            .Select(x => new RDAPDSDataItem(x.KeyTag, x.Algorithm, x.DigestType, x.Digest))
            .ToList() ?? [];

        KeyData = response.SecureDNS?.KeyData?.OfType<RDAPKeyData>()
            .Select(x => new RDAPKeyDataItem(x.Flags, x.Protocol, x.Algorithm, x.PublicKey))
            .ToList() ?? [];

        Networks = response.Networks?.OfType<RDAPObject>()
            .Select(x => new RDAPNetworkItem(x.Handle, x.Name, FormatAddressRange(x), x.Country,
                GetSortKey(x.StartAddress ?? x.Cidrs?.OfType<RDAPCidr>().Select(c => c.V4Prefix ?? c.V6Prefix)
                    .FirstOrDefault())))
            .ToList() ?? [];

        Autnums = response.Autnums?.OfType<RDAPObject>()
            .Select(x => new RDAPAutnumItem(x.Handle, x.Name, FormatAutnumRange(x), x.Country,
                x.StartAutnum ?? x.EndAutnum))
            .ToList() ?? [];

        Contacts = [];
        AddContacts(response.Entities);

        // An entity query returns the contact itself.
        if (response.ObjectClassName == "entity")
            Contacts.Insert(0, CreateContact(response));

        // A few contacts are shown with their details, a long list stays compact.
        foreach (var contact in Contacts)
            contact.IsExpanded = Contacts.Count <= MaxExpandedContacts;

        Notices = (response.Notices ?? []).Concat(response.Remarks ?? []).OfType<RDAPNotice>()
            .Select(x => new RDAPNoticeItem(x.Title,
                string.Join(Environment.NewLine, x.Description?.Where(d => !string.IsNullOrWhiteSpace(d)) ?? []),
                GetLinks(x.Links)))
            .ToList();
    }

    #region Properties

    public string Title { get; }

    public string RequestUrl { get; }

    public string FormattedJson { get; }

    public List<RDAPDetailItem> Details { get; } = [];

    public List<RDAPEventItem> Events { get; }

    public List<RDAPNameserverItem> Nameservers { get; }

    public List<RDAPDSDataItem> DSData { get; }

    public List<RDAPKeyDataItem> KeyData { get; }

    public bool HasDNSSECData => DSData.Count > 0 || KeyData.Count > 0;

    public List<RDAPNetworkItem> Networks { get; }

    public List<RDAPAutnumItem> Autnums { get; }

    public List<RDAPContactItem> Contacts { get; }

    public List<RDAPNoticeItem> Notices { get; }

    #endregion

    #region Methods

    private void AddDetails(RDAPResponse response)
    {
        AddDetail(Strings.Server, RequestUrl, true);
        AddDetail(Strings.ObjectClass, response.ObjectClassName);
        AddDetail(Strings.Handle, response.Handle, true);
        AddDetail(response.ObjectClassName == "nameserver" ? Strings.Hostname : Strings.Domain,
            FormatDomain(response.LdhName, response.UnicodeName), true);
        AddDetail(Strings.IPAddresses, FormatIPAddresses(response.IPAddresses), true);
        AddDetail(Strings.Name, response.Name);
        AddDetail(Strings.Type, response.Type);

        AddDetail(Strings.Range, JoinValues(" - ", response.StartAddress, response.EndAddress), true);

        if (response.Cidrs is { Count: > 0 })
            AddDetail(Strings.CIDR, FormatCidrs(response.Cidrs), true);

        AddDetail(Strings.Range, FormatAutnumRange(response), true);

        AddDetail(Strings.Country, response.Country);
        AddDetail(Strings.ParentHandle, response.ParentHandle, true);

        if (response.Status is { Count: > 0 })
            AddDetail(Strings.Status, string.Join(", ", response.Status));

        if (response.SecureDNS?.DelegationSigned != null)
            AddDetail(Strings.DelegationSigned, response.SecureDNS.DelegationSigned.Value ? Strings.Yes : Strings.No);

        if (response.PublicIds is { Count: > 0 })
            AddDetail(Strings.PublicIDs, FormatPublicIds(response.PublicIds));

        AddDetail(Strings.Port43, response.Port43, true);

        if (response.RDAPConformance is { Count: > 0 })
            AddDetail(Strings.Conformance, string.Join(", ", response.RDAPConformance));
    }

    private void AddDetail(string name, string value, bool isTechnical = false)
    {
        if (!string.IsNullOrWhiteSpace(value))
            Details.Add(new RDAPDetailItem(name, value, isTechnical));
    }

    /// <summary>
    ///     Adds all entities, including nested ones (e.g. the abuse contact of a registrar).
    /// </summary>
    /// <param name="entities">Entities to add.</param>
    /// <param name="parent">Name of the contact the entities belong to, null for contacts of the queried object.</param>
    private void AddContacts(List<RDAPObject> entities, string parent = null)
    {
        foreach (var entity in entities?.OfType<RDAPObject>() ?? [])
        {
            var contact = CreateContact(entity, parent);

            Contacts.Add(contact);
            AddContacts(entity.Entities, new[] { contact.Name, contact.Organization, contact.Handle, contact.Roles }
                .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)));
        }
    }

    private static RDAPContactItem CreateContact(RDAPObject entity, string parent = null)
    {
        var contact = JCardParser.Parse(entity.VCardArray) ?? new RDAPContact();

        static string FormatValues(IEnumerable<RDAPContactValue> values)
        {
            return string.Join(Environment.NewLine, values.Select(x =>
                x.Types.Any(t => t.Equals("fax", StringComparison.OrdinalIgnoreCase)) ? $"{x.Value} ({Strings.Fax})" : x.Value));
        }

        var email = FormatValues(contact.Emails);

        var websites = contact.Urls;

        // Redacted contacts are often only reachable via a web form or an anonymized URI (RFC 8605).
        if (string.IsNullOrEmpty(email))
            email = string.Join(Environment.NewLine, contact.ContactUris);
        else
            websites = [.. contact.ContactUris, .. websites];

        var roles = string.Join(", ", entity.Roles ?? []);

        return new RDAPContactItem
        {
            Roles = parent == null ? roles : $"{roles} ({parent})".TrimStart(),
            Handle = entity.Handle,
            Name = string.IsNullOrWhiteSpace(contact.Name) ? null : contact.Name,
            Organization = contact.Organization,
            JobTitle = contact.Title,
            Email = email,
            Phone = FormatValues(contact.Phones),
            Address = string.Join(Environment.NewLine + Environment.NewLine,
                contact.Addresses.Select(x => string.Join(Environment.NewLine, x))),
            Website = string.Join(Environment.NewLine, websites),
            PublicIds = FormatPublicIds(entity.PublicIds),
            Status = string.Join(", ", entity.Status ?? []),
            // E.g. the reason why values are redacted
            Remarks = string.Join(Environment.NewLine, (entity.Remarks ?? []).OfType<RDAPNotice>()
                .SelectMany(x => new[] { x.Title }.Concat(x.Description ?? []))
                .Where(x => !string.IsNullOrWhiteSpace(x)))
        };
    }

    private static string FormatPublicIds(List<RDAPPublicId> publicIds)
    {
        return string.Join(", ", (publicIds ?? []).OfType<RDAPPublicId>()
            .Select(x => JoinValues(": ", x.Type, x.Identifier)).Where(x => x.Length > 0));
    }

    /// <summary>
    ///     Gets the links of a notice or remark (e.g. terms of service, privacy policy, inaccuracy report). The URLs are
    ///     sent by the RDAP server and therefore untrusted: only absolute HTTP(S) URLs are used, in their normalized
    ///     form (<see cref="Uri.AbsoluteUri" /> escapes characters like "|", "^" or "%"), so they can be opened safely.
    /// </summary>
    private static List<RDAPLinkItem> GetLinks(List<RDAPLink> links)
    {
        return links?.OfType<RDAPLink>()
            .Where(x => !string.Equals(x.Rel, "self", StringComparison.OrdinalIgnoreCase))
            .Select(x => Uri.TryCreate(x.Href, UriKind.Absolute, out var uri) &&
                         (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
                ? new RDAPLinkItem(string.IsNullOrWhiteSpace(x.Title) ? uri.AbsoluteUri : x.Title, uri.AbsoluteUri)
                : null)
            .Where(x => x != null)
            .DistinctBy(x => x.Url)
            .ToList() ?? [];
    }

    /// <summary>
    ///     Creates the target of a nameserver for the "Open in" menu.
    /// </summary>
    private static OpenInTarget CreateOpenInTarget(RDAPObject nameserver)
    {
        var ipAddress = (nameserver.IPAddresses?.V4 ?? []).Concat(nameserver.IPAddresses?.V6 ?? []).FirstOrDefault();
        var hostname = (nameserver.LdhName ?? nameserver.UnicodeName)?.TrimEnd('.');

        return string.IsNullOrWhiteSpace(hostname)
            ? OpenInTarget.FromHost(ipAddress)
            : OpenInTarget.FromHost(hostname) with { IPAddress = ipAddress };
    }

    /// <summary>
    ///     Gets a text to sort addresses by their value: IPv4 before IPv6, then the bytes.
    /// </summary>
    private static string GetSortKey(string address)
    {
        return IPAddress.TryParse(address, out var ipAddress)
            ? $"{ipAddress.GetAddressBytes().Length:00}{Convert.ToHexString(ipAddress.GetAddressBytes())}"
            : null;
    }

    private static string FormatIPAddresses(RDAPIPAddresses ipAddresses)
    {
        return string.Join(", ", (ipAddresses?.V4 ?? []).Concat(ipAddresses?.V6 ?? []));
    }

    private static string FormatCidrs(List<RDAPCidr> cidrs)
    {
        return string.Join(", ", cidrs.OfType<RDAPCidr>()
            .Where(x => !string.IsNullOrWhiteSpace(x.V4Prefix ?? x.V6Prefix))
            .Select(x => JoinValues("/", x.V4Prefix ?? x.V6Prefix, x.Length?.ToString(CultureInfo.InvariantCulture))));
    }

    /// <summary>
    ///     Formats the address range of an IP network, preferably as CIDR (cidr0 extension).
    /// </summary>
    private static string FormatAddressRange(RDAPObject network)
    {
        var cidrs = FormatCidrs(network.Cidrs ?? []);

        return cidrs.Length > 0 ? cidrs : JoinValues(" - ", network.StartAddress, network.EndAddress);
    }

    private static string FormatAutnumRange(RDAPObject autnum)
    {
        return string.Join(" - ", new[] { autnum.StartAutnum, autnum.EndAutnum }.Where(x => x != null).Distinct()
            .Select(x => FormattableString.Invariant($"AS{x}")));
    }

    /// <summary>
    ///     Joins the values that are available.
    /// </summary>
    private static string JoinValues(string separator, params string[] values)
    {
        return string.Join(separator, values.Where(x => !string.IsNullOrWhiteSpace(x)));
    }

    /// <summary>
    ///     Formats a domain name with its Unicode form (if different) and without a trailing dot.
    /// </summary>
    private static string FormatDomain(string ldhName, string unicodeName)
    {
        ldhName = ldhName?.TrimEnd('.');
        unicodeName = unicodeName?.TrimEnd('.');

        if (string.IsNullOrEmpty(unicodeName) ||
            string.Equals(ldhName, unicodeName, StringComparison.OrdinalIgnoreCase))
            return ldhName;

        return string.IsNullOrEmpty(ldhName) ? unicodeName : $"{unicodeName} ({ldhName})";
    }

    /// <summary>
    ///     Formats the result as text for the export.
    /// </summary>
    /// <returns>Result as text.</returns>
    public string ToText()
    {
        var text = new StringBuilder();

        if (!string.IsNullOrEmpty(Title))
            text.AppendLine($"# {Title}").AppendLine();

        foreach (var detail in Details)
            text.AppendLine($"{detail.Name}: {detail.Value}");

        if (Events.Count > 0)
        {
            text.AppendLine().AppendLine($"## {Strings.Events}");

            foreach (var e in Events)
                text.AppendLine(
                    $"{JoinValues(": ", e.Action, e.Date)}{(string.IsNullOrEmpty(e.Actor) ? "" : $" ({e.Actor})")}");
        }

        if (Nameservers.Count > 0)
        {
            text.AppendLine().AppendLine($"## {Strings.Nameservers}");

            foreach (var ns in Nameservers)
                text.AppendLine(string.IsNullOrEmpty(ns.IPAddresses) ? ns.Name : $"{ns.Name} ({ns.IPAddresses})");
        }

        if (HasDNSSECData)
        {
            text.AppendLine().AppendLine($"## {Strings.DNSSEC}");

            foreach (var ds in DSData)
                text.AppendLine(
                    $"{Strings.KeyTag}: {ds.KeyTag}, {Strings.Algorithm}: {ds.Algorithm}, {Strings.DigestType}: {ds.DigestType}, {Strings.Digest}: {ds.Digest}");

            foreach (var key in KeyData)
                text.AppendLine(
                    $"{Strings.Flags}: {key.Flags}, {Strings.Protocol}: {key.Protocol}, {Strings.Algorithm}: {key.Algorithm}, {Strings.PublicKey}: {key.PublicKey}");
        }

        if (Networks.Count > 0)
        {
            text.AppendLine().AppendLine($"## {Strings.Networks}");

            foreach (var network in Networks)
                text.AppendLine(FormatListItem(network.Range, network.Name, network.Handle, network.Country));
        }

        if (Autnums.Count > 0)
        {
            text.AppendLine().AppendLine($"## {Strings.ASNumbers}");

            foreach (var autnum in Autnums)
                text.AppendLine(FormatListItem(autnum.Range, autnum.Name, autnum.Handle, autnum.Country));
        }

        if (Contacts.Count > 0)
        {
            text.AppendLine().AppendLine($"## {Strings.Contacts}");

            foreach (var c in Contacts)
            {
                text.AppendLine();
                AppendValue(text, Strings.Roles, c.Roles);
                AppendValue(text, Strings.Handle, c.Handle);
                AppendValue(text, Strings.Name, c.Name);
                AppendValue(text, Strings.Organization, c.Organization);
                AppendValue(text, Strings.JobTitle, c.JobTitle);
                AppendValue(text, Strings.Email, c.Email);
                AppendValue(text, Strings.Phone, c.Phone);
                AppendValue(text, Strings.Address, c.Address);
                AppendValue(text, Strings.Website, c.Website);
                AppendValue(text, Strings.PublicIDs, c.PublicIds);
                AppendValue(text, Strings.Status, c.Status);
                AppendValue(text, Strings.Remarks, c.Remarks);
            }
        }

        if (Notices.Count > 0)
        {
            text.AppendLine().AppendLine($"## {Strings.Notices}");

            foreach (var notice in Notices)
            {
                text.AppendLine();

                if (!string.IsNullOrEmpty(notice.Title))
                    text.AppendLine(notice.Title);

                text.AppendLine(notice.Description);

                foreach (var link in notice.Links)
                    text.AppendLine(link.Url);
            }
        }

        return text.ToString();
    }

    /// <summary>
    ///     Formats a network or AS number for the text export, e.g. "192.0.2.0/24 EXAMPLE-NET (NET-192-0-2-0-1, US)".
    ///     The handle is left out if it is the range (e.g. RIPE uses the prefix as handle).
    /// </summary>
    private static string FormatListItem(string range, string name, string handle, string country)
    {
        if (string.Equals(handle, range, StringComparison.OrdinalIgnoreCase))
            handle = null;

        var details = JoinValues(", ", handle, country);

        return JoinValues(" ", range, name, details.Length > 0 ? $"({details})" : null);
    }

    private static void AppendValue(StringBuilder text, string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            text.AppendLine($"{name}: {JoinValues("; ", value.Split(Environment.NewLine))}");
    }

    #endregion
}

/// <summary>
///     Value of the queried object.
/// </summary>
/// <param name="Name">Name of the value.</param>
/// <param name="Value">Value.</param>
/// <param name="IsTechnical">Address, name or handle, shown in the monospaced font.</param>
public record RDAPDetailItem(string Name, string Value, bool IsTechnical);

// Rows of the tables are classes: with records, equal rows would be the same item for the selection of a grid.

/// <param name="action">Event (e.g. "registration").</param>
/// <param name="date">Date as shown.</param>
/// <param name="actor">Actor.</param>
/// <param name="sortDate">Date to sort by, null if it can't be parsed.</param>
public class RDAPEventItem(string action, string date, string actor, DateTimeOffset? sortDate)
{
    public string Action { get; } = action;
    public string Date { get; } = date;
    public string Actor { get; } = actor;
    public DateTimeOffset? SortDate { get; } = sortDate;
}

public class RDAPNameserverItem(string name, string ipAddresses, OpenInTarget openInTarget)
{
    public string Name { get; } = name;
    public string IPAddresses { get; } = ipAddresses;
    public OpenInTarget OpenInTarget { get; } = openInTarget;
}

public class RDAPDSDataItem(long? keyTag, int? algorithm, int? digestType, string digest)
{
    public long? KeyTag { get; } = keyTag;
    public int? Algorithm { get; } = algorithm;
    public int? DigestType { get; } = digestType;
    public string Digest { get; } = digest;
}

public class RDAPKeyDataItem(int? flags, int? protocol, int? algorithm, string publicKey)
{
    public int? Flags { get; } = flags;
    public int? Protocol { get; } = protocol;
    public int? Algorithm { get; } = algorithm;
    public string PublicKey { get; } = publicKey;
}

/// <param name="handle">Handle.</param>
/// <param name="name">Name.</param>
/// <param name="range">Range as shown (CIDR or first and last address).</param>
/// <param name="country">Country.</param>
/// <param name="sortRange">Text to sort the range by the value of its first address.</param>
public class RDAPNetworkItem(string handle, string name, string range, string country, string sortRange)
{
    public string Handle { get; } = handle;
    public string Name { get; } = name;
    public string Range { get; } = range;
    public string Country { get; } = country;
    public string SortRange { get; } = sortRange;
}

/// <param name="handle">Handle.</param>
/// <param name="name">Name.</param>
/// <param name="range">Range as shown.</param>
/// <param name="country">Country.</param>
/// <param name="sortRange">First AS number to sort the range by.</param>
public class RDAPAutnumItem(string handle, string name, string range, string country, long? sortRange)
{
    public string Handle { get; } = handle;
    public string Name { get; } = name;
    public string Range { get; } = range;
    public string Country { get; } = country;
    public long? SortRange { get; } = sortRange;
}

/// <summary>
///     Contact (entity) of a response.
/// </summary>
public class RDAPContactItem : PropertyChangedBase
{
    /// <summary>
    ///     Gets or sets whether the details are shown in the list (state of the view).
    /// </summary>
    public bool IsExpanded
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsDetailsVisible));
        }
    }

    /// <summary>
    ///     Whether there are values that are not shown in the row.
    /// </summary>
    public bool HasDetails => new[] { Handle, JobTitle, Phone, Address, Website, PublicIds, Status, Remarks }
        .Any(x => !string.IsNullOrWhiteSpace(x));

    public bool IsDetailsVisible => IsExpanded && HasDetails;

    /// <summary>
    ///     Roles of the contact, for nested contacts with the name of the parent (e.g. "abuse (Registrar Inc.)").
    /// </summary>
    public string Roles { get; init; }

    public string Handle { get; init; }

    public string Name { get; init; }

    public string Organization { get; init; }

    public string JobTitle { get; init; }

    /// <summary>
    ///     Email addresses, or the URIs to contact a redacted contact.
    /// </summary>
    public string Email { get; init; }

    public string Phone { get; init; }

    public string Address { get; init; }

    public string Website { get; init; }

    /// <summary>
    ///     Public IDs, e.g. the IANA registrar ID.
    /// </summary>
    public string PublicIds { get; init; }

    public string Status { get; init; }

    public string Remarks { get; init; }
}

public record RDAPNoticeItem(string Title, string Description, IReadOnlyList<RDAPLinkItem> Links);

/// <summary>
///     Link of a notice or remark.
/// </summary>
/// <param name="Text">Text to display (title of the link or the URL).</param>
/// <param name="Url">Validated absolute HTTP(S) URL.</param>
public record RDAPLinkItem(string Text, string Url);