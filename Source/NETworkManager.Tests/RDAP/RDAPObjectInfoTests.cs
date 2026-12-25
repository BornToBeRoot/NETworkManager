using System;
using System.Linq;
using NETworkManager.Models.RDAP;
using Xunit;

namespace NETworkManager.Tests.RDAP;

public class RDAPObjectInfoTests
{
    private static RDAPObjectInfo Create(string json, string title = null)
    {
        return new RDAPObjectInfo(RDAPClient.CreateResult(null, "https://rdap.example/x", json), title);
    }

    private static string[] Lines(string text) =>
        text.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public void ToText_ContainsAllSections()
    {
        var text = Create("""
            {
              "objectClassName": "domain", "handle": "H-1", "ldhName": "EXAMPLE.COM.", "status": ["active", "locked"],
              "secureDNS": { "delegationSigned": true, "dsData": [{ "keyTag": 1, "algorithm": 13, "digestType": 2, "digest": "AB" }] },
              "events": [{ "eventAction": "registration", "eventDate": "not a date", "eventActor": "X" }],
              "nameservers": [{ "ldhName": "ns1.example.com", "ipAddresses": { "v4": ["192.0.2.1"], "v6": ["2001:db8::1"] } }],
              "entities": [{ "handle": "C-1", "roles": ["registrant"], "vcardArray": ["vcard", [
                ["fn", {}, "text", "Jane"], ["org", {}, "text", "Example Inc."], ["email", {}, "text", "jane@example.com"],
                ["tel", { "type": "fax" }, "uri", "tel:+1.2"], ["adr", { "label": "Street 1\nCity" }, "text", ""]]] }],
              "notices": [{ "title": "Terms", "description": ["Text"], "links": [{ "href": "https://example.com/tos" }] }]
            }
            """, "Registry").ToText();

        Assert.Equal(
        [
            "# Registry", "Server: https://rdap.example/x", "Object class: domain", "Handle: H-1", "Domain: EXAMPLE.COM",
            "Status: active, locked", "Delegation signed: Yes",
            "## Events", "registration: not a date (X)",
            "## Nameservers", "ns1.example.com (192.0.2.1, 2001:db8::1)",
            "## DNSSEC", "Key tag: 1, Algorithm: 13, Digest type: 2, Digest: AB",
            "## Contacts", "Roles: registrant", "Handle: C-1", "Name: Jane", "Organization: Example Inc.",
            "Email: jane@example.com", "Phone: +1.2 (Fax)", "Address: Street 1; City",
            "## Notices", "Terms", "Text", "https://example.com/tos"
        ], Lines(text));
    }

    [Fact]
    public void ToText_ContainsNetworksAndASNumbersOfAnEntity()
    {
        var text = Create("""
            {
              "objectClassName": "entity", "handle": "ORG-1",
              "networks": [{ "handle": "NET-1", "name": "EXAMPLE", "country": "US", "startAddress": "192.0.2.0", "endAddress": "192.0.2.255",
                             "cidr0_cidrs": [{ "v4prefix": "192.0.2.0", "length": 24 }] }],
              "autnums": [{ "handle": "AS64496", "name": "EX", "startAutnum": 64496, "endAutnum": 64496 }]
            }
            """).ToText();

        Assert.Contains("192.0.2.0/24 EXAMPLE (NET-1, US)", Lines(text));
        Assert.Contains("AS64496 EX", Lines(text));
    }

    [Fact]
    public void Contacts_ShowTheParentOfNestedContacts()
    {
        var info = Create("""
            {
              "objectClassName": "domain", "entities": [
                { "roles": ["registrar"], "vcardArray": ["vcard", [["fn", {}, "text", "Registrar Inc."]]],
                  "entities": [{ "roles": ["abuse"] }, { "handle": "X" }] },
                { "roles": ["technical"], "entities": [{ "roles": ["abuse"] }] }]
            }
            """);

        Assert.Equal(["registrar", "abuse (Registrar Inc.)", "(Registrar Inc.)", "technical", "abuse (technical)"],
            info.Contacts.Select(x => x.Roles));
    }

    [Fact]
    public void Contacts_ContainAllValues()
    {
        var info = Create("""
            {
              "objectClassName": "domain", "entities": [{
                "roles": ["registrar"], "status": ["active", "validated"],
                "publicIds": [{ "type": "IANA Registrar ID", "identifier": "292" }],
                "remarks": [{ "title": "REDACTED FOR PRIVACY", "description": ["Some data was removed."] }],
                "vcardArray": ["vcard", [["title", {}, "text", "Manager"], ["email", {}, "text", "a@example.com"],
                  ["url", {}, "uri", "https://example.com"], ["contact-uri", {}, "uri", "https://example.com/form"]]] }]
            }
            """);

        var contact = Assert.Single(info.Contacts);

        Assert.Equal("active, validated", contact.Status);
        Assert.Equal("IANA Registrar ID: 292", contact.PublicIds);
        Assert.Equal($"REDACTED FOR PRIVACY{Environment.NewLine}Some data was removed.", contact.Remarks);
        Assert.Equal("Manager", contact.JobTitle);
        Assert.Equal("a@example.com", contact.Email);
        Assert.Equal($"https://example.com/form{Environment.NewLine}https://example.com", contact.Website);

        Assert.Contains("Public IDs: IANA Registrar ID: 292", Lines(info.ToText()));
        Assert.Contains("Remarks: REDACTED FOR PRIVACY; Some data was removed.", Lines(info.ToText()));
    }

    [Fact]
    public void ToText_ContainsTheDNSSECKeyData()
    {
        var text = Create("""
            { "objectClassName": "domain", "secureDNS": { "keyData": [{ "flags": 257, "protocol": 3, "algorithm": 13, "publicKey": "AB" }] } }
            """).ToText();

        Assert.Contains("## DNSSEC", Lines(text));
        Assert.Contains("Flags: 257, Protocol: 3, Algorithm: 13, Public key: AB", Lines(text));
    }

    [Theory]
    [InlineData("\"startAutnum\": 5", "Range: AS5")]
    [InlineData("\"startAutnum\": 5, \"endAutnum\": 6", "Range: AS5 - AS6")]
    [InlineData("\"startAddress\": \"192.0.2.0\"", "Range: 192.0.2.0")]
    [InlineData("\"startAddress\": \"192.0.2.0\", \"endAddress\": \"192.0.2.255\"", "Range: 192.0.2.0 - 192.0.2.255")]
    [InlineData("\"publicIds\": [{ \"identifier\": \"1\" }, {}]", "Public IDs: 1")]
    [InlineData("\"cidr0_cidrs\": [{ \"v4prefix\": \"192.0.2.0\" }, { \"length\": 24 }]", "CIDR: 192.0.2.0")]
    [InlineData("\"events\": [{ \"eventAction\": \"expiration\" }]", "expiration")]
    public void ToText_ContainsOnlyAvailableParts(string member, string expected)
    {
        Assert.Contains(expected, Lines(Create($$"""{ "objectClassName": "x", {{member}} }""").ToText()));
    }

    [Fact]
    public void ToText_SeparatesAddressesWithoutEmptyLines()
    {
        var text = Create("""
            { "objectClassName": "entity", "vcardArray": ["vcard", [
              ["adr", { "label": "Street 1\nCity" }, "text", ""], ["adr", { "label": "Street 2" }, "text", ""]]] }
            """).ToText();

        Assert.Contains("Address: Street 1; City; Street 2", Lines(text));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void Contacts_AreExpandedIfThereAreOnlyAFew(int count, bool expected)
    {
        var entities = string.Join(',', Enumerable.Repeat("""{ "handle": "H" }""", count));
        var contacts = Create($$"""{ "objectClassName": "domain", "entities": [{{entities}}] }""").Contacts;

        Assert.All(contacts, x => Assert.Equal(expected, x.IsDetailsVisible));
    }

    [Fact]
    public void Contacts_WithoutDetailsCannotBeExpanded()
    {
        var contact = Assert.Single(Create("""{ "objectClassName": "domain", "entities": [{ "roles": ["abuse"] }] }""").Contacts);

        Assert.True(contact.IsExpanded);
        Assert.False(contact.HasDetails);
        Assert.False(contact.IsDetailsVisible);
    }

    [Fact]
    public void Rows_AreSortedByValue()
    {
        var info = Create("""
            {
              "objectClassName": "entity",
              "events": [{ "eventAction": "b", "eventDate": "2026-10-01T00:00:00Z" }, { "eventAction": "a", "eventDate": "2026-09-01T00:00:00+02:00" }],
              "networks": [{ "handle": "c", "startAddress": "2001:db8::" }, { "handle": "b", "startAddress": "100.0.0.0" },
                           { "handle": "a", "cidr0_cidrs": [{ "v4prefix": "20.0.0.0", "length": 8 }] }]
            }
            """);

        Assert.Equal(["a", "b"], info.Events.OrderBy(x => x.SortDate).Select(x => x.Action));
        Assert.Equal(["a", "b", "c"], info.Networks.OrderBy(x => x.SortRange).Select(x => x.Handle));
    }

    [Fact]
    public void Nameservers_CanBeOpenedInOtherTools()
    {
        var nameservers = Create("""
            { "objectClassName": "domain", "nameservers": [
              { "ldhName": "ns1.xn--bcher-kva.example.", "unicodeName": "ns1.bücher.example", "ipAddresses": { "v6": ["2001:db8::1"] } },
              { "ipAddresses": { "v4": ["192.0.2.1"] } }, {}, { "ldhName": " " }] }
            """).Nameservers;

        Assert.Equal("ns1.xn--bcher-kva.example", nameservers[0].OpenInTarget.Hostname);
        Assert.Equal("2001:db8::1", nameservers[0].OpenInTarget.IPAddress);
        Assert.Equal("192.0.2.1", nameservers[1].OpenInTarget.IPAddress);
        Assert.Null(nameservers[2].OpenInTarget);
        Assert.Null(nameservers[3].OpenInTarget);
    }
}
