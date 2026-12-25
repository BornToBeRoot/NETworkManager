---
sidebar_position: 21
description: "Look up registration data for domains, IP addresses, AS numbers and entities via RDAP (Registration Data Access Protocol) using NETworkManager. Structured, JSON-based successor of Whois."
keywords: [NETworkManager, RDAP, Registration Data Access Protocol, domain lookup, IP lookup, ASN lookup, AS number, registrar, registry, Whois alternative]
---

# RDAP

With **RDAP** (Registration Data Access Protocol) you can retrieve registration data for domains, nameservers, top-level domains, IP addresses and networks, AS numbers and entities (e.g. organizations or contacts) from the responsible registry.

RDAP is the standardized successor of Whois ([RFC 7480](https://www.rfc-editor.org/rfc/rfc7480), [RFC 9082](https://www.rfc-editor.org/rfc/rfc9082), [RFC 9083](https://www.rfc-editor.org/rfc/rfc9083), [RFC 9224](https://www.rfc-editor.org/rfc/rfc9224)). Unlike Whois, it uses HTTPS and returns structured JSON, so the result is shown in a structured view with details, status, events (in local time), nameservers, DNSSEC, networks and AS numbers (of an organization), contacts and notices. Links of notices (e.g. terms of service, privacy policy or the form to report inaccurate data) can be opened in the browser. The raw JSON response can be shown and exported as well.

:::info

The RDAP server for a query is determined using the bootstrap files published by IANA at [data.iana.org/rdap](https://data.iana.org/rdap/). They are downloaded with the first query, cached locally and refreshed automatically once a week. If `data.iana.org` cannot be reached, the cached files are used and the update is retried after an hour (at most 3 times, then with the next weekly update). Files that have not been downloaded yet (or can't be read) are downloaded with the next query, after a failed download again after a minute. See [Settings](#settings).

- **Domains** and **nameservers** are resolved via the registry of their top-level domain. Registries only know registered domains, not their subdomains: for a hostname like `www.borntoberoot.net` or `www.bbc.co.uk`, the registered domain (`borntoberoot.net`, `bbc.co.uk`) is queried. It is determined with the [Public Suffix List](https://publicsuffix.org/), which is included in NETworkManager. Some registries (e.g. `.de`, `.ch`, `.li`, `.io`) run an RDAP server that is not (yet) listed by IANA; these are included in NETworkManager. Reverse zones (e.g. `2.0.192.in-addr.arpa`) are resolved via the registry of their IP network.
- **Top-level domains** (e.g. `de`) are queried at the IANA root zone RDAP server (`rdap.iana.org`).
- **IP addresses** and **AS numbers** are resolved via the Regional Internet Registries (RIRs). Private and reserved ranges (e.g. `10.0.0.0/8`, `fe80::/10`) are queried at ARIN, which returns the IANA reservation.
- **Entities** can only be resolved if their handle ends with a service provider tag registered at IANA (e.g. `ORG-RIEN1-RIPE`, `-ARIN`).

:::

![RDAP](../img/rdap.png)

A running query can be canceled with **Cancel** (or `Esc`). If the registry has already answered, its result is shown without the data of the registrar.

IP addresses and hostnames (with a domain, e.g. `server01.borntoberoot.net`) in the results of other tools can be queried with **Open in** in their context menu, e.g. in the [IP Scanner](./ip-scanner.md), [DNS Lookup](./dns-lookup.md) or [Traceroute](./traceroute.md) (also the AS number of a hop).

The arrow in front of a contact shows its details (e.g. phone, address, IDs, status and remarks). They are already open if there are up to three contacts.

### Toolbar

| Action           | Description                                                                                  |
| ---------------- | -------------------------------------------------------------------------------------------- |
| **Raw JSON**     | Shows the response(s) of the server(s) as JSON                                               |
| **Expand all**   | Shows the details of all contacts (actions menu **⋮**)                                       |
| **Collapse all** | Hides the details of all contacts (actions menu **⋮**)                                       |
| **Export...**    | Exports the result to a file, see [Export](#export) (actions menu **⋮**)                      |

### Example inputs

With the type **Auto** (default), the type is detected from the query: IP address or CIDR, AS number (e.g. `AS13335`, `13335` or `1.10`), top-level domain (a single label, e.g. `de`), entity handle (a single label with a service provider tag, e.g. `ORG-RIEN1-RIPE`), otherwise domain. Select a type to override the detection, e.g. to query a nameserver (detected as domain).

| Type       | Query            | Description                                                         |
| ---------- | ---------------- | ------------------------------------------------------------------- |
| Domain     | `borntoberoot.net` | Query a domain at the registry of the top-level domain              |
| Nameserver | `a.iana-servers.net` | Query a nameserver at the registry of its top-level domain        |
| TLD        | `de`             | Query a top-level domain at the IANA root zone                      |
| IP address | `1.1.1.1`        | Query the network that contains the IP address                      |
| IP address | `2001:db8::/32`  | Query the network that contains the CIDR prefix                     |
| ASN        | `AS13335`        | Query an AS number (`13335`, `AS13335` and asdot like `1.10` work)  |
| Entity     | `ORG-RIEN1-RIPE` | Query an entity (organization, contact) by its handle. For an organization, some registries (e.g. RIPE) also return its networks and AS numbers |

A pasted URL (e.g. `https://borntoberoot.net/docs`) is converted to its host.

### Export

The result can be exported with **Export...** in the actions menu (**⋮**) above the result or in the context menu (right-click).

| Format   | Description                                                                                                       |
| -------- | ----------------------------------------------------------------------------------------------------------------- |
| **JSON** | Exports the response exactly as returned by the server. If the referral was followed, both responses as an array. |
| **TXT**  | Exports the query, warnings and the structured view as text.                                                      |

### Context menu

Right-click a row in one of the tables (events, nameservers, DNSSEC, networks, AS numbers, contacts).

| Action        | Description                                                          |
| ------------- | -------------------------------------------------------------------- |
| **Open in**   | Opens a nameserver in another tool (the remote tools with the connect dialog) |
| **Copy**      | Copies a value of the selected rows (e.g. the email of the contacts) |
| **Export...** | Exports the result to a file (see [Export](#export))                 |

## Run command

Open the tool with `rdap`. Add a query (validated like the input), optionally followed by the type: `domain`, `nameserver`, `tld`, `ip`, `asn` or `entity`. Without a type, it is detected from the query (**Auto**, see [Example inputs](#example-inputs)); the query must match the type (e.g. `1.10` as `asn`). The types are suggested after the query:

```text
rdap borntoberoot.net
rdap 1.1.1.1
rdap AS13335
rdap 1.10 asn
rdap a.iana-servers.net nameserver
rdap @borntoberoot.net
```

Every command opens a new tab, a query running in another tab continues. With `Shift+Enter` (only fill in), the query and type are filled in without starting the query. A profile (`@profile`) queries its query with its type.

## Profile

### Inherit host from general

Inherit the host from the general settings.

**Type:** `Boolean`

**Default:** `Enabled`

:::note

If this option is enabled, the [query](#query) is overwritten by the host from the general settings and the [query](#query) is disabled. The host must be valid for the selected [type](#type) (e.g. an IP address can't be queried as a domain); with `Auto`, the type is detected from the host.

:::

### Query

Domain, top-level domain, IP address, AS number or entity handle to query.

**Type:** `String`

**Default:** `Empty`

**Example:** `borntoberoot.net`

### Type

Type of the query. `Auto` detects the type from the query (see [Example inputs](#example-inputs)).

**Type:** `Auto`, `Domain`, `Nameserver`, `TLD`, `IP address`, `ASN`, `Entity`

**Default:** `Auto`

## Settings

### Bootstrap files

Status of the IANA bootstrap files (`dns.json`, `ipv4.json`, `ipv6.json`, `asn.json`, `object-tags.json`) that are used to find the RDAP server for a query. **Update now** checks for new versions immediately. **Open location** opens the folder where the files are cached.

:::note

The files are stored in `%LocalAppData%\NETworkManager\RDAP_Cache`.

:::

### Follow referral to registrar

For many domains (e.g. `.com` and `.net`), the registry only returns basic data and refers to the RDAP server of the registrar for details (e.g. the contacts). If enabled, the RDAP server of the registrar is queried as well and both results are shown. Only applies to domain queries.

:::note

For security reasons, a referral is only followed if it uses HTTPS and does not point to a local or private address (e.g. `192.168.0.0/16`). Otherwise, a message is shown and only the result of the registry is displayed. If a proxy is configured in Windows and the host name of the referral can't be resolved locally (e.g. only the proxy resolves public names), the referral is followed without this check.

:::

**Type:** `Boolean`

**Default:** `Enabled`

### Timeout (s)

Timeout in seconds for each request to an RDAP server, after which the request is considered lost. The IANA bootstrap files are downloaded with a fixed timeout of 30 seconds.

**Type:** `Integer` [Min `1`, Max `60`]

**Default:** `10`

## Troubleshooting and limits

- Not every registry offers RDAP. Many country code top-level domains (e.g. `.ru`, `.jp`) still only provide Whois: a message is shown that no RDAP server is known, and the domain can be opened in [Whois](./whois.md) with a single click.
- Registration data of personal contacts is usually redacted for privacy reasons (GDPR), the same as with Whois. For `.com` / `.net`, the contacts are only returned by the registrar, see [Follow referral to registrar](#follow-referral-to-registrar).
- **Not found** (HTTP 404): the registry has no data for the query, e.g. a domain that is not registered, or a subdomain that is not a registered domain under a public suffix.
- The firewall must allow outgoing HTTPS connections (TCP port `443`) to `data.iana.org` and to the RDAP server of the registry. Some registries only offer RDAP via HTTP (TCP port `80`). Without the bootstrap files (never downloaded and `data.iana.org` not reachable), no query is possible.
- Registries limit the number of queries (HTTP 429). Wait a moment before querying again; the time to wait is shown if the server sends it.
- A referral to the registrar is only followed via HTTPS and not to a local or private address, otherwise only the result of the registry is shown with a message.
- Entities can only be queried if their handle ends with a service provider tag registered at IANA (e.g. `-RIPE`, `-ARIN`).
