---
sidebar_position: 22
description: "Look up domain registration and ownership details from TLD Whois servers using NETworkManager. Retrieves registrar, creation date, and nameservers."
keywords: [NETworkManager, Whois, domain lookup, domain registration, Whois query, domain information, domain owner]
---

# Whois

With **Whois** you can retrieve Whois information for a domain directly from the Whois server associated with the top-level domain.

:::info

Whois data for a domain is publicly available and provided by the domain registrar. The Whois protocol is based on TCP and uses port 43. Data is transmitted as unencrypted plain text. Because the Whois protocol is not standardized, the format of the response may vary by registrar.

:::

![Whois](../img/whois.png)

### Example inputs

| Domain | Description |
|--------|-------------|
| `borntoberoot.net` | Query Whois information for a .net domain |
| `münchen.de` | Query an internationalized domain |

A pasted URL (e.g. `https://www.borntoberoot.net/docs`) is converted to its host. Whois servers only know registered domains, so for a subdomain like `www.borntoberoot.net` or `www.example.co.jp` the registered domain (`borntoberoot.net`, `example.co.jp`) is queried, determined with the [Public Suffix List](https://publicsuffix.org/) like in [RDAP](./rdap.md). The header of the result shows the queried domain and the Whois server.

A running query can be stopped with **Cancel** or `Esc`. If there is no Whois server for the top-level domain or it can't be queried, **Open in RDAP** queries the domain with [RDAP](./rdap.md) instead.

### Export

The result can be exported as text file via **Export...** in the actions menu (⋮) above the result or via the context menu (right-click).

### Context menu

| Action | Description |
|--------|-------------|
| **Copy** | Copies the selected information to the clipboard |
| **Export...** | Exports the whole result to a file |

## Run command

Open the tool with `whois`. Add a domain (validated like the input):

```text
whois borntoberoot.net
whois example.org
whois @borntoberoot.net
```

Every command opens a new tab, a query running in another tab continues. With `Shift+Enter` (only fill in), the domain is filled in without starting the query. A profile (`@profile`) queries its domain.

## Profile

### Inherit host from general

Inherit the host from the general settings.

**Type:** `Boolean`

**Default:** `Enabled`

:::note

If this option is enabled, the [domain](#domain) is overwritten by the host from the general settings and the [domain](#domain) is disabled.

:::

### Domain

Domain to query for Whois information.

**Type:** `String`

**Default:** `Empty`

**Example:** `borntoberoot.net`

## Settings

### Timeout (s)

Timeout in seconds for each query to a Whois server. If a part of the response was received until then, it is shown with a note. A `.name` domain with three parts may need two queries.

**Type:** `Integer` [Min `1`, Max `60`]

**Default:** `10`

## Troubleshooting and limits

- The query is sent to the Whois server of the top-level domain, from a list included in NETworkManager (updated with each release). Many registries (e.g. of `.app`, `.dev`, `.info` and `.uk`) no longer have a Whois server. Use [RDAP](./rdap.md) instead, the standardized successor of Whois.
- The firewall must allow outgoing TCP connections on port `43` to the Whois server of the top-level domain. For example, querying `borntoberoot.net` requires access to `whois.verisign-grs.com:43`.
- Only the server of the registry is queried, a referral to the Whois server of the registrar (e.g. for `.com` / `.net`) is not followed. The registry may only return the registrar and the name servers.
- For `.de` domains, DENIC only provides the name servers, the status and the date of the last change via the Whois protocol. Personal data is usually redacted (GDPR).
- Whois servers limit the number of queries per IP address; too many queries are answered with an error text, an empty response or not at all.
