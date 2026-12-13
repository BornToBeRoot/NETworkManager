---
sidebar_position: 7
description: "Query DNS servers for A, AAAA, CNAME, MX, NS, PTR, and other record types. NETworkManager DNS Lookup supports custom and predefined DNS server profiles."
keywords:
  [
    NETworkManager,
    DNS lookup,
    DNS query,
    DNS records,
    name resolution,
    MX record,
    A record,
    DNS tool,
  ]
---

# DNS Lookup

With the **DNS Lookup** you can query DNS servers for various resource records.

:::info

DNS (Domain Name System) is a hierarchical naming system for computers, services, and other resources connected to the internet or a private network. It translates human-readable hostnames into IP addresses and supports various record types such as A (IPv4), AAAA (IPv6), MX (mail), CNAME (alias), NS (name server), and PTR (reverse lookup).

:::

![DNS Lookup](../img/dns-lookup.png)

### Example inputs

| Host                         | Type    | Description                                                          |
| ---------------------------- | ------- | -------------------------------------------------------------------- |
| `server-01.borntoberoot.net` | `A`     | To get the IPv4 address of the hostname.                             |
| `server-01.borntoberoot.net` | `AAAA`  | To get the IPv6 address of the hostname.                             |
| `server.borntoberoot.net`    | `CNAME` | To get the canonical name of the hostname.                           |
| `borntoberoot.net`           | `MX`    | To get the mail exchange servers for the domain.                     |
| `borntoberoot.net`           | `NS`    | To get the name servers for the domain.                              |
| `10.0.0.1`                   | `PTR`   | To get the hostname associated with the IP address (reverse lookup). |

| DNS server             | Description                                                                |
| ---------------------- | -------------------------------------------------------------------------- |
| `[Windows DNS]`        | Uses the DNS server configured in Windows.                                 |
| `Cloudflare` (profile) | Uses Cloudflare's public DNS servers from a predefined profile.            |
| `1.1.1.1:53` (input)   | Uses the custom DNS server `1.1.1.1` on port `53` from the input directly. |
| `ns3.inwx.eu` (input)  | Uses the custom DNS server `ns3.inwx.eu` from the input directly.          |
| `Google Public DNS; Cloudflare; 9.9.9.9` | Uses the DNS servers of both profiles and `9.9.9.9`.         |

:::note

Multiple inputs (host, DNS server) can be combined with a semicolon (`;`).

Example: `server-01.borntoberoot.net; 10.0.0.1`

:::

:::note

`PTR` can only be looked up for IP addresses. Hostnames are skipped with a message.

:::

The DNS server can be selected from a list of configured servers or you can enter a custom DNS server in the format `<hostname>|<ipaddress>:<port>` (`<port>` is optional, to use a custom port with IPv6 enclose the address in square brackets: `[<ipv6address>]:53`). Names of configured DNS servers (case-insensitive) and custom DNS servers can be combined with a semicolon (e.g. `Google Public DNS; Cloudflare; 9.9.9.9`), every DNS server is queried once. `[Windows DNS]` together with other DNS servers adds the DNS servers configured in Windows. The list shows the recently used DNS servers (history, a single configured DNS server is not added) and the configured DNS servers (name, with the IP addresses below). `Tab` completes the name of a configured DNS server that is being typed (e.g. `google; cl` → `google; Cloudflare`), `Tab` again shows the next match.

A pasted URL (e.g. `https://borntoberoot.net/docs`) is converted to its host.

A host selected from the history gets the DNS server and type it was last looked up with (a DNS server that was renamed or deleted since keeps the current one).

A running lookup can be canceled with **Cancel** or `Esc`.

The records are grouped by DNS server and host, in the order of the input; the records of a host are in the order of the answer (e.g. a `CNAME` before the addresses it points to). A click on a column header sorts the records of each host. The number of records and errors is shown next to **Result**, the search filters the records by domain name, type, result, host or DNS server.

The header of a DNS server shows how many queries it answered and the average and maximum response time (e.g. `3/3 answered · avg 12 ms · max 20 ms`). The header of a host shows the status, the type, the response code and the response time (e.g. `A · NOERROR · 12 ms`). A host without records (e.g. `NXDOMAIN`, a timeout) is shown with a row that tells why. The response time includes retries.

:::tip

A recursive DNS server (e.g. `1.1.1.1`) answers from its cache, so the response time and a changed record show the state of this DNS server. To see the records of the domain itself, query its name servers (`NS` records) with [Recursion](#recursion) turned off.

:::

### Changes since the last query

A lookup is compared with the previous lookup of the same input (host, DNS server and type) in this tab. The column **Since last query** shows records that are `New` or `Gone` (a gone record is shown again with its last values), and hosts without records whose status `Changed` (e.g. `NXDOMAIN` or a timeout instead of records). The TTL is ignored. The number of changes is shown next to **Result** and in the export (`Change`). A timeout doesn't make records gone.

### Repeat the lookup

**Query every** right of the **Result** header repeats the lookup after the selected interval (`15 s` to `1 h`), e.g. to wait until a changed DNS record is propagated. The repetition starts with the next completed lookup; the header shows the countdown and the time of the last query. A repeated lookup replaces the rows when it is completed (collapsed groups stay) and isn't added to the history again.

The repetition stops when a lookup is canceled, the host, DNS server or type is changed or the tab is closed. The checkbox is per tab and not saved, the interval is saved. Changes of a repeated lookup can be shown as a notification, see [Show notification popup on changes](#show-notification-popup-on-changes).

### Context menu

| Action        | Description                                      |
| ------------- | ------------------------------------------------ |
| **Port Scanner**, **Ping Monitor**, **Traceroute**, **DNS Lookup**, **IP geolocation**, **RDAP**, **Remote Desktop**, **PowerShell**, **PuTTY**, **TigerVNC**, **Web Console** | Opens the host the record points to in the tool (the remote tools with the connect dialog, the Web Console with `https://<host>/`): the IP address of an `A` / `AAAA` record, the name of a `CNAME` / `NS` / `PTR` record, the mail server of an `MX` record or the target of an `SRV` record |
| **Copy**      | Copies a value of the selected record to the clipboard; with several records selected the domain names or results (one per line) |
| **Export...** | Exports the results shown (all or the selected ones) to a file in the order shown, see [Export format](../faq/export-format.md) |

The header of a DNS server copies its IP address or hostname, the header of a host copies the host.

## Run command

Open the tool with `dnslookup`, `dns` or `nslookup`. Add hosts (validated like the input), optionally followed by the DNS server and / or the type (in any order):

- **DNS server:** the name of a configured [DNS server](#dns-server-2) (case-insensitive, e.g. `cloudflare`) or a custom DNS server (an IP address or a host with a domain, with an optional port, e.g. `1.1.1.1`, `dns.google:53`), also several separated by `;` (e.g. `"Google Public DNS";cloudflare;9.9.9.9`, a name with spaces in quotes). Without a DNS server, the one selected in the tool is used.
- **Type:** the record type (`a`, `aaaa`, `any`, `caa`, `cname`, `dnskey`, `ds`, `mx`, `naptr`, `ns`, `ptr`, `soa`, `srv`, `sshfp`, `tlsa`, `txt`). Without a type, IP addresses are looked up with `ptr` and other hosts with the type selected in the tool.

The configured DNS servers (also after a `;`) and the types are suggested after the host:

```text
dns borntoberoot.net
dns 1.1.1.1
dns borntoberoot.net mx
dns borntoberoot.net cloudflare aaaa
dns borntoberoot.net "Google Public DNS";9.9.9.9 txt
dns @server-01
```

Every command opens a new tab, a lookup running in another tab continues. With `Shift+Enter` (only fill in), the values are filled in without starting the lookup. A profile (`@profile`) looks up its host with its DNS server(s) and type.

## Profile

### Inherit host from general

Inherit the host from the general settings.

**Type:** `Boolean`

**Default:** `Enabled`

:::note

If this option is enabled, the [Host](#host) is overwritten by the host from the general settings and the [Host](#host) is disabled.

:::

### Host

Hostname or IP address (or any other resource record) to query.

**Type:** `String`

**Default:** `Empty`

**Example:**

- `server-01.borntoberoot.net` (`A` record)
- `1.1.1.1` (`PTR` record)

### DNS server

Use this DNS server instead of the [DNS server of the group](#dns-server-1) or, if not set there, the DNS server selected in the DNS lookup: names of [DNS servers](#dns-server-2) and / or custom DNS servers, separated by `;` (selectable in the list, `Tab` completes a name).

**Type:** `String`

**Default:** `Disabled` / `Empty`

**Example:**

- `Cloudflare`
- `Google Public DNS; 9.9.9.9`

:::note

A configured DNS server is referenced by the profile, so changes to it apply to the profile, also if it is renamed. Its IP addresses are saved with the profile as well: if the DNS server can't be found (it was deleted, or the profile file is shared from another computer - DNS servers are saved in the settings of each computer), the saved IP addresses are used and a note is shown. `[Windows DNS]` always uses the DNS servers of the computer.

:::

### Type

Record type to query instead of the automatic type: `PTR` for IP addresses, otherwise the [type of the group](#type-1) or `A`.

**Type:** `QueryType`

**Default:** `Disabled` / `A`

:::note

`PTR` can only be looked up for IP addresses: if the [Host](#host) contains a hostname, the profile can't be saved.

:::

## Group

### DNS server

DNS server for the profiles of the group that don't set their own [DNS server](#dns-server-2), like the DNS server of a profile. If neither the profile nor the group has a DNS server, the DNS server selected in the DNS lookup is used.

**Type:** `String`

**Default:** `Disabled` / `Empty`

**Example:**

- `Cloudflare`
- `10.1.0.53; 10.1.0.54`

### Type

Record type for the profiles of the group with hostnames that don't set their own [type](#type). Profiles with IP addresses are looked up with `PTR`, so `PTR` can't be selected.

**Type:** `QueryType`

**Default:** `Disabled` / `A`

## Settings

### DNS server

List of DNS server profiles. A profile can contain one or more DNS servers with IP address and port.

**Type:** `List<NETworkManager.Models.Network.DNSServerConnectionInfoProfile>`

**Default:**

| Name              | Server 1          | Server 2          |
| ----------------- | ----------------- | ----------------- |
| Cloudflare        | `1.1.1.1:53`      | `1.0.0.1:53`      |
| DNS.Watch         | `84.200.69.80:53` | `84.200.70.40:53` |
| Google Public DNS | `8.8.8.8:53`      | `8.8.4.4:53`      |
| Level3            | `209.244.0.3:53`  | `209.244.0.4:53`  |
| Quad9             | `9.9.9.9`         | `149.112.112.112` |
| Verisign          | `64.6.64.6:53`    | `64.6.65.6:53`    |

:::note

Right-click on a selected DNS server to `edit` or `delete` it.

You can also use the Hotkeys `F2` (`edit`) or `Del` (`delete`) on a selected DNS server.

:::

### Add DNS suffix (primary) to hostname

Add the primary DNS suffix to the hostname. If no primary DNS suffix is configured (e.g. the computer is not domain-joined), the connection-specific DNS suffix of the active network adapter is used instead.

**Type:** `Boolean`

**Default:** `Enabled`

### Use custom DNS suffix

Add a custom DNS suffix to the hostname.

**Type:** `Boolean | String`

**Default:** `Disabled | Empty`

**Example:** `Enabled | borntoberoot.net`

### Recursion

Use recursion for the DNS query.

**Type:** `Boolean`

**Default:** `Enabled`

### Query class

DNS class to use for the query.

**Type:** `String`

**Default:** `IN`

**Possible values:**

- `CS`
- `CH`
- `HS`
- `IN`

### Use only TCP

Only use TCP for the DNS query. DNS uses UDP by default.

**Type:** `Boolean`

**Default:** `Disabled`

### Retries

Number of retries for the DNS query after which the query is considered lost.

**Type:** `Integer` [Min `1`, Max `10`]

**Default:** `3`

### Timeout (s)

Timeout in seconds for the DNS query, after which the query is considered lost.

**Type:** `Integer` [Min `1`, Max `15`]

**Default:** `2`

### Show notification popup on changes

Show a notification popup when a [repeated lookup](#repeat-the-lookup) found changes since the previous lookup (see [Changes since the last query](#changes-since-the-last-query)). One notification per lookup: up to three changes, one per line with the host, the record and the change (e.g. `example.com · A 192.0.2.1 · New`), otherwise one line per counter (e.g. `5 New`). Not for a lookup that was started manually. A click opens the tab of the lookup.

**Type:** `Boolean`

**Default:** `Enabled`

### Play sound on changes

Play a system sound when a [repeated lookup](#repeat-the-lookup) found changes since the previous lookup.

**Type:** `Boolean`

**Default:** `Disabled`

### Display duration (seconds)

Seconds until the notification popup is closed.

**Type:** `Integer` [Min `3`, Max `60`]

**Default:** `10`

## Troubleshooting and limits

- A hostname without a domain (e.g. `server-01`) gets the DNS suffix appended (see [Add DNS suffix (primary) to hostname](#add-dns-suffix-primary-to-hostname)), so the result may be for `server-01.<suffix>`. Enter the full name with a trailing dot, or disable the option, to query the name as it is.
- Names that are only resolved by Windows from other sources (hosts file, mDNS, NetBIOS / LLMNR) are not found: the DNS Lookup asks the DNS server directly, not the resolver of Windows. Use [mDNS Discovery](./mdns-discovery) for `.local` names.
- A query that times out after all [retries](#retries) is shown as an error. A firewall that blocks UDP / TCP port `53` to a public DNS server (e.g. in a company network) only allows the DNS servers of the network: use `[Windows DNS]`.
- Large answers (e.g. `TXT`, `DNSKEY`) are truncated via UDP and repeated via TCP automatically, which needs TCP port `53` to the DNS server. [Use only TCP](#use-only-tcp) sends every query via TCP (e.g. if UDP is blocked).
- Many DNS servers don't answer `ANY` with all records of a name (RFC 8482). Query the record types you need instead.
- With [Recursion](#recursion) disabled, a DNS server only answers for the zones it is authoritative for - query the name server of the domain (e.g. from the `NS` records).
- A profile whose configured DNS server was deleted (or a profile file shared from another computer, DNS servers are saved in the settings) uses the DNS servers saved in the profile, and a note is shown.
