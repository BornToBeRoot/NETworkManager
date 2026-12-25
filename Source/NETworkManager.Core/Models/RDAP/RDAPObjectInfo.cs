using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using NETworkManager.Localization.Resources;

namespace NETworkManager.Models.RDAP;

/// <summary>
///     Values of an RDAP response (registry or registrar) as shown in the RDAP view and in the text export.
/// </summary>
public class RDAPObjectInfo
{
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
            .Select(x => new RDAPEventItem(x.EventAction, RDAPDateParser.ToLocalString(x.EventDate), x.EventActor))
            .ToList() ?? [];

        Nameservers = response.Nameservers?.OfType<RDAPObject>()
            .Select(x => new RDAPNameserverItem(
                FormatDomain(x.LdhName, x.UnicodeName),
                FormatIPAddresses(x.IPAddresses)))
            .ToList() ?? [];

        DSData = response.SecureDNS?.DSData?.OfType<RDAPDSData>()
            .Select(x => new RDAPDSDataItem(x.KeyTag?.ToString(CultureInfo.InvariantCulture),
                x.Algorithm?.ToString(CultureInfo.InvariantCulture),
                x.DigestType?.ToString(CultureInfo.InvariantCulture), x.Digest))
            .ToList() ?? [];

        KeyData = response.SecureDNS?.KeyData?.OfType<RDAPKeyData>()
            .Select(x => new RDAPKeyDataItem(x.Flags?.ToString(CultureInfo.InvariantCulture),
                x.Protocol?.ToString(CultureInfo.InvariantCulture),
                x.Algorithm?.ToString(CultureInfo.InvariantCulture), x.PublicKey))
            .ToList() ?? [];

        Networks = response.Networks?.OfType<RDAPObject>()
            .Select(x => new RDAPNetworkItem(x.Handle, x.Name, FormatAddressRange(x), x.Country))
            .ToList() ?? [];

        Autnums = response.Autnums?.OfType<RDAPObject>()
            .Select(x => new RDAPAutnumItem(x.Handle, x.Name, FormatAutnumRange(x), x.Country))
            .ToList() ?? [];

        Contacts = [];
        AddContacts(response.Entities);

        // An entity query returns the contact itself.
        if (response.ObjectClassName == "entity")
            Contacts.Insert(0, CreateContact(response));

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

    public List<RDAPNetworkItem> Networks { get; }

    public List<RDAPAutnumItem> Autnums { get; }

    public List<RDAPContactItem> Contacts { get; }

    public List<RDAPNoticeItem> Notices { get; }

    #endregion

    #region Methods

    private void AddDetails(RDAPResponse response)
    {
        AddDetail(Strings.Server, RequestUrl);
        AddDetail(Strings.ObjectClass, response.ObjectClassName);
        AddDetail(Strings.Handle, response.Handle);
        AddDetail(response.ObjectClassName == "nameserver" ? Strings.Hostname : Strings.Domain,
            FormatDomain(response.LdhName, response.UnicodeName));
        AddDetail(Strings.IPAddresses, FormatIPAddresses(response.IPAddresses));
        AddDetail(Strings.Name, response.Name);
        AddDetail(Strings.Type, response.Type);

        AddDetail(Strings.Range, JoinValues(" - ", response.StartAddress, response.EndAddress));

        if (response.Cidrs is { Count: > 0 })
            AddDetail(Strings.CIDR, FormatCidrs(response.Cidrs));

        AddDetail(Strings.Range, FormatAutnumRange(response));

        AddDetail(Strings.Country, response.Country);
        AddDetail(Strings.ParentHandle, response.ParentHandle);

        if (response.Status is { Count: > 0 })
            AddDetail(Strings.Status, string.Join(", ", response.Status));

        if (response.SecureDNS?.DelegationSigned != null)
            AddDetail(Strings.DelegationSigned, response.SecureDNS.DelegationSigned.Value ? Strings.Yes : Strings.No);

        if (response.PublicIds is { Count: > 0 })
            AddDetail(Strings.PublicIDs, FormatPublicIds(response.PublicIds));

        AddDetail(Strings.Port43, response.Port43);

        if (response.RDAPConformance is { Count: > 0 })
            AddDetail(Strings.Conformance, string.Join(", ", response.RDAPConformance));
    }

    private void AddDetail(string name, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            Details.Add(new RDAPDetailItem(name, value));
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

        if (DSData.Count > 0 || KeyData.Count > 0)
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

public record RDAPDetailItem(string Name, string Value);

public record RDAPEventItem(string Action, string Date, string Actor);

public record RDAPNameserverItem(string Name, string IPAddresses);

public record RDAPDSDataItem(string KeyTag, string Algorithm, string DigestType, string Digest);

public record RDAPKeyDataItem(string Flags, string Protocol, string Algorithm, string PublicKey);

public record RDAPNetworkItem(string Handle, string Name, string Range, string Country);

public record RDAPAutnumItem(string Handle, string Name, string Range, string Country);

/// <summary>
///     Contact (entity) of a response.
/// </summary>
public class RDAPContactItem
{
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
