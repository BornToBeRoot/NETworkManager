---
sidebar_position: 5
description: "Monitor the reachability of one or multiple hosts with continuous ICMP echo requests, TCP connections to a port or HTTP(S) requests to a URL. NETworkManager Ping Monitor tracks uptime and latency in real time."
keywords: [NETworkManager, ping monitor, ICMP ping, TCP ping, TCP port monitor, HTTP monitor, website monitor, URL monitor, host monitoring, network uptime, latency monitor, continuous ping]
---

# Ping Monitor

With the **Ping Monitor** you can monitor one or multiple hosts with continuous ICMP echo requests, TCP connections to a port or HTTP(S) requests to a URL: every host shows whether it is up or down, the response time as a chart and statistics, and a notification can be shown when it goes down or up again.

:::info

ICMP (Internet Control Message Protocol) is a network-layer protocol for diagnostic and control messages. An ICMP echo request (ping) asks a host to send back an echo reply, confirming it is reachable.

A TCP check opens a connection (three-way handshake) to one port of the host and closes it again: an open port shows that the host and the service on the port are up, also if the host blocks ICMP; a refused connection (reset) means that the port is closed.

An HTTP(S) check requests a URL (e.g. `https://borntoberoot.net/health`) like a browser: the web server, its certificate and (optionally) the content of the page are checked, e.g. to notice a maintenance page or an error of the application behind a reachable server.

:::

![Ping Monitor](../img/ping-monitor.png)

### Example inputs

| Host                             | Description                                                                                |
| -------------------------------- | ------------------------------------------------------------------------------------------ |
| `10.0.0.1`                       | Single IP address (`10.0.0.1`)                                                             |
| `10.0.0.100 - 10.0.0.199`        | All IP addresses in a given range (`10.0.0.100`, `10.0.0.101`, ..., `10.0.0.199`)          |
| `10.0.0.100-199`                 | All IP addresses in a given range, shorthand for the last octet (`10.0.0.100`, ..., `10.0.0.199`) |
| `10.0.0.0/23`                    | All IP addresses in a subnet (`10.0.0.0`, ..., `10.0.1.255`)                               |
| `10.0.0.0/255.255.254.0`         | All IP addresses in a subnet (`10.0.0.0`, ..., `10.0.1.255`)                               |
| `10.0.[0-9,20].[1-2]`            | Multiple IP addresses like (`10.0.0.1`, `10.0.0.2`, `10.0.1.1`, ...,`10.0.9.2`, `10.0.20.1`) |
| `borntoberoot.net`               | Single IP address resolved from a host (`10.0.0.1`)                                        |
| `borntoberoot.net/24`            | All IP addresses in a subnet resolved from a host (`10.0.0.0`, ..., `10.0.0.255`)          |
| `borntoberoot.net/255.255.255.0` | All IP addresses in a subnet resolved from a host (`10.0.0.0`, ..., `10.0.0.255`)          |
| `!10.0.0.1`                      | Excludes an IP address (also a range, subnet or host, e.g. `!10.0.0.0/28`) from the other inputs|

:::note

Multiple inputs can be combined with a semicolon (`;`). A column pasted from Excel (one entry per line) is converted to the semicolon-separated form automatically, a pasted URL (e.g. `https://borntoberoot.net/docs`) to its host - except with the protocol `HTTP(S)`, which takes URLs (see [Protocol and port](#protocol-and-port)).

An input starting with `!` excludes its IP addresses from the other inputs, e.g. `10.0.0.0/24; !10.0.0.1; !10.0.0.200-254` (a hostname excludes all its IPv4 and IPv6 addresses). At least one input without `!` is required. If the hostname of an exclusion can't be resolved, nothing is added.

Every IP address is added as its own host (a `/24` adds 256 hosts) to the group **Hosts**, or to the group of the profile. A host that is already monitored in the same group (same IP address, protocol and port) is skipped. More than `256` hosts must be confirmed, more than `4,096` can't be added at once (counted without the exclusions and the skipped hosts).

:::

### Monitored hosts

The header above the hosts:

| Element | Description |
| ------- | ----------- |
| **Up** / **Down** / **Paused** | Shows only the hosts with the checked status, e.g. only **Down** (updated when a host changes its status) |
| **Search** | Shows only the hosts whose title, IP address, hostname, group or check (e.g. `443/tcp`) contains the text |
| **⋮** | **Resume all** / **Pause all**, **Expand all** / **Collapse all** (charts of the shown hosts), **Close all** |

Below the header and in every group header: `12 Hosts · ● 10 Up · ● 1 Down · ● 1 Paused`. The filter only hides hosts: hidden hosts keep being pinged and notified, and the summaries count all hosts. If nothing matches, click **Nothing found!** to clear the filter.

The **⋮** of a group header (or a right-click on it) opens the same actions for the group: **Start group**, **Pause group**, **Expand all** / **Collapse all**, **Close group**.

### Protocol and port {#protocol-and-port}

The **Protocol** drop-down of the input row selects how the added hosts are checked:

| Protocol | Up | Down |
| -------- | -- | ---- |
| `ICMP` (default) | Echo reply, the time is the round-trip time | No reply or an error |
| `TCP` | The port is open, the time is the time to connect | The port is closed (**Port closed** in the tooltip of the status icon) or doesn't answer (timeout, filtered port, host unreachable) |
| `HTTP(S)` | The status code is one of the [success status codes](#settings-http-success-status-codes) (default `200-399`) and the [content check](#settings-http-content-check) passes, the time is the time to the response headers | Another status code (e.g. `HTTP 503 Service Unavailable` in the tooltip of the status icon), the content check fails, no response within the [timeout](#settings-http-timeout), or an error (name not resolved, connection refused, certificate error - error icon with the reason) |

For HTTP(S), the input takes one or more URLs (`http://` or `https://`, e.g. `https://borntoberoot.net/health; http://10.0.0.1:8080`); the port is part of the URL. A `;` separates the URLs, also within a URL; only a parameter with a value stays part of the URL (e.g. `https://borntoberoot.net/cart;jsessionid=1`), write any other `;` in a URL as `%3B`. The URL is the title of the host (shortened if there is not enough space, e.g. `https://borntoberoot.net/…/health`, the full URL in its tooltip) and the tag is `https` or `http`. The tooltip of the status icon shows the status code of the last response and the check (e.g. `GET · 200-399 · Follow redirects`). The options of the checks are set in the [settings](#settings-http), or per [profile](#http-options) / [group](#group-http-options). The name of a URL is resolved by the request (on every new connection, with the system proxy), not when it is added; the tooltip of the title shows the IP address of the connection that answered the last check (e.g. the load balancer; after a redirect the one of its target; the proxy if one is used), which is also exported per check and copied with **Copy > IP address**. The connection is kept open between the checks, so the first check (with the TCP and TLS setup) takes longer than the next ones; with `GET`, a page larger than 1 MB closes it (every check connects again), use `HEAD` for large pages. A URL that is already monitored in the same group is skipped. The export of an HTTP(S) host has the columns `Url`, `HttpStatusCode`, `HttpReasonPhrase` and `ContentCheckFailed` instead of `TTL` and `Bytes`.

Switching the protocol converts the input if every entry can be converted: hosts become URLs (`server-01` -> `https://server-01`, from TCP port `80` -> `http://`; another TCP port is not used, e.g. `22` of SSH), URLs become their hosts (and the port of the URLs for TCP). Ranges, subnets and exclusions can't be URLs and are kept.

For TCP, the **Port** input takes one port (`443` or `443/tcp`) or the name of a [port profile](#settings-port-profiles), with the recently used ports and `Tab` to complete a name. One port per host: to check several ports of a host, add it once per port. The tag of a host shows its check (`icmp` or `443/tcp`); the export of a TCP host has a `Port` column instead of `TTL` and `Bytes`. A profile without a [protocol](#protocol) uses the protocol of the input: with TCP the port of its [TCP options](#tcp-options) (or the ones of its group, otherwise the port of the input), with HTTP(S) its [URL](#url).

The last protocol and port are the defaults of the next input; a host picked from the history gets the protocol and port it was last added with.

### Host view

The header of a host shows:

| Element | Description |
| ------- | ----------- |
| Status icon | Green = up, red = down, gray = paused or pending (just added / resumed, until the [Success threshold](#success-threshold) / [Failure threshold](#failure-threshold) is reached), error icon = the last ping failed with an error (e.g. no network). Hover to see the time of the last status change or the error. |
| Counters | Received, lost, packet loss. Hover to see the minimum, average and maximum round-trip time and the jitter since the host was started. |
| Time | Round-trip time of the last ping (`-/-` without reply, `<1 ms` below one millisecond) |
| **Pause** / **Resume**, **Close** | Pauses / resumes or removes the host |

Click the header to show the chart (default: the last 2 minutes, see [Chart time (seconds)](#chart-time-seconds)). **Mouse wheel** zooms, **left mouse button + drag** pans, **right mouse button + drag** zooms into a section. Then the chart stops scrolling; **Live** returns to the current time.

### Context menu

Right-click a host (not the chart):

| Action | Description |
| ------ | ----------- |
| **Pause** / **Resume**, **Close** | Pauses / resumes or removes the host |
| **Port Scanner**, **Traceroute**, **DNS Lookup**, **Remote Desktop**, **PowerShell**, **PuTTY**, **TigerVNC** | Opens the host (hostname, otherwise IP address) in the tool (the Port Scanner with the port of a TCP host or of the URL) |
| **Web Console** | Opens the URL of an HTTP(S) host in the Web Console |
| **Copy** | Copies a value to the clipboard (also the URL of an HTTP(S) host, minimum, average, maximum time and jitter) |
| **Export...** | Exports the pings of the host (see [History (hours)](#history-hours)) to a file, see [Export format](../faq/export-format.md) |

### Notifications

When a host goes down or up again (after the [Failure threshold](#failure-threshold) / [Success threshold](#success-threshold)), a popup is shown in the bottom-right corner of the primary screen (optionally with a sound), like in the [IP Scanner](./ip-scanner#show-notification-popup-on-changes):

- One host: the hostname (the URL for HTTP(S)) as title and a line like `10.0.0.1 · Down`.
- Several hosts within one second (e.g. an uplink outage): one popup, one line per host (`10.0.0.5 (server) · Down`, down first); more than six as `(+47 more) · Down`. The title is the group, or **Ping Monitor** for several groups.
- The first status after a host was added, and a host that changes back within the second, are not notified.
- A click opens the Ping Monitor, **×** closes the popup. It closes after the [Display duration (seconds)](#display-duration-seconds).

## Run command

Open the tool with `pingmonitor` or `ping`, optionally with hosts (like the input, also ranges, subnets and exclusions), URLs or a profile, a port and a protocol (`icmp`, `tcp`, `http`, `https`):

```text
ping 10.0.0.1
ping 10.0.0.1; 10.0.0.2; server-01
ping 10.0.0.0/29; !10.0.0.1
ping @server-01
ping 10.0.0.1 443
ping 10.0.0.1 ssh
ping 10.0.0.1 "WinRM (HTTPS)"
ping https://borntoberoot.net/health
ping https://borntoberoot.net/health; http://10.0.0.1:8080
ping borntoberoot.net https
ping proxmox-01.internal https 8006
ping https://borntoberoot.net/docs icmp
ping https://borntoberoot.net tcp
```

The hosts are added and checked; `Shift+Enter` only fills in the input. Without a protocol it follows from the input:

| Input | Protocol |
| ----- | -------- |
| Hosts | ICMP |
| Hosts and a port (`443` or `443/tcp`) or the name of a [port profile](#settings-port-profiles) (in quotes if it has spaces) | TCP |
| http(s) URLs (the port is part of the URL) | HTTP(S) |

Hosts and URLs can't be mixed without a protocol. A protocol sets it:

| Protocol | Description |
| -------- | ----------- |
| `icmp` | The hosts of URLs are pinged (e.g. a pasted link), no port |
| `tcp` | The hosts of URLs with the port (or the port of the URLs, e.g. `https://borntoberoot.net` = `443`) |
| `http` / `https` | Hosts become URLs with the scheme and the port (e.g. `proxmox-01.internal https 8006` = `https://proxmox-01.internal:8006`), URLs get the scheme (path and port are kept). Ranges, subnets and exclusions can't be URLs |

The protocols are matched before the port profiles: `https` is the protocol, not the port profile `HTTPS` (use `443`, `tcp 443` or `tcp https` for a TCP check - after `tcp`, `http` / `https` are the port profiles). The port profiles and protocols are suggested after the host, and the values are shown below the input as they are checked (e.g. `Hosts: 10.0.0.1 · Port: 443 · Protocol: tcp`, `ping proxmox-01 https 8006` → `URL: https://proxmox-01:8006 · Protocol: https`). Port profiles named like a protocol (e.g. `HTTPS`) are only suggested after `tcp`. A profile (`@profile`) uses the [protocol](#protocol) of the profile or of its [group](#group), otherwise the one of the input; with TCP the port of the [TCP options](#tcp-options) of the profile or group, otherwise the port of the input.

## Profile

### Inherit host from general

Inherit the host from the general settings.

**Type:** `Boolean`

**Default:** `Enabled`

:::note

If this option is enabled, the [Host](#host) is overwritten by the host from the general settings and the [Host](#host) is disabled.

:::

### Host

Hostname, IP address or range to ping (same formats as the [input](#example-inputs)). For `HTTP(S)`, the host of the [URL](#url) (`{{Host}}`).

**Type:** `String`

**Default:** `Empty`

**Example:**

- `server-01.borntoberoot.net`
- `1.1.1.1`

### URL

URL of the HTTP(S) checks: used if the [protocol](#protocol) of the profile or its group is `HTTP(S)`, or if no protocol is set and the input is `HTTP(S)` (also when the input is switched to `HTTP(S)` after the profile was selected). `{{Host}}` can be used to insert the [Host](#host) (with [Inherit host from general](#inherit-host-from-general) the host from the general settings), e.g. `https://{{Host}}:8006/api/health`; a host with several entries (`server-01; server-02`) adds one URL per host.

**Type:** `String`

**Default:** `https://{{Host}}`

**Example:**

- `https://{{Host}}:8006`
- `https://borntoberoot.net/health`

### Protocol

Protocol of the checks. Only used if the checkbox is enabled, otherwise the [protocol of the group](#protocol-1) is used (if set there), otherwise the protocol of the input. For TCP, the port comes from the [TCP options](#tcp-options).

**Type:** `NETworkManager.Models.Network.HostMonitorMethod`

**Default:** `ICMP`

**Possible values:**

- `ICMP`
- `TCP`
- `HTTP(S)`

### TCP options {#tcp-options}

**Port** of the TCP checks of the profile: a port (`443` or `443/tcp`) or the name of a [port profile](#settings-port-profiles) (selectable in the list). Used if the host is checked with `TCP`, independent of the [protocol](#protocol) of the profile (e.g. no protocol and the input is `TCP`, or the protocol of the group is `TCP`). Only used if the checkbox is enabled (then the port is required), otherwise the [TCP options of the group](#group-tcp-options) are used (if set there), otherwise the port of the input.

**Type:** `String`

**Default:** `Empty`

**Example:**

- `443`
- `22/tcp`
- `HTTPS`

:::note

A port profile is referenced by the profile, so changes to the port profile apply to the profile, also if it is renamed. Its port is saved with the profile as well: if the port profile can't be found (it was deleted, or the profile file is shared from another computer - port profiles are saved in the settings of each computer), the saved port is used and a note is shown.

:::

### HTTP options {#http-options}

Options of the HTTP(S) checks of the profile. Used if the host is checked with `HTTP(S)`, independent of the [protocol](#protocol) of the profile. Only used if the checkbox is enabled, otherwise the [HTTP options of the group](#group-http-options) are used (if set there), otherwise the [settings](#settings-http) are used. The options are used as a whole (not merged with the ones of the group or the settings). The fields are the same as in the [settings](#settings-http): **Request method**, **Success status codes**, **Follow redirects**, **Ignore certificate errors** and the **Content check** (**Must contain** / **Must not contain** and **Body** / **Headers**, the text below).

**Default:** `Disabled` (`GET`, `200-399`, follow redirects, no content check)

## Group

### Protocol

Protocol of the checks for the profiles of the group that don't override it. If neither the profile nor the group overrides the protocol, the protocol of the input is used. For TCP, the port comes from the [TCP options](#group-tcp-options).

**Type:** `NETworkManager.Models.Network.HostMonitorMethod`

**Default:** `ICMP`

**Possible values:**

- `ICMP`
- `TCP`
- `HTTP(S)`

### TCP options {#group-tcp-options}

**Port** of the TCP checks for the profiles of the group that don't set their own [TCP options](#tcp-options): a port or the name of a [port profile](#settings-port-profiles). Used if the host is checked with `TCP`, independent of the [protocol of the group](#protocol-1) (e.g. a group with `ICMP` and a profile with `TCP`). Only used if the checkbox is enabled (then the port is required), otherwise the port of the input.

**Type:** `String`

**Default:** `Empty`

**Example:**

- `22`
- `RDP`

### HTTP options {#group-http-options}

Options of the HTTP(S) checks of the profiles of the group that don't override them, independent of the protocol of the group (e.g. a group with `TCP` and a profile with `HTTP(S)`). Only used if the checkbox is enabled, otherwise the [settings](#settings-http) are used. The options are used as a whole (not merged with the ones of the settings). The fields are the same as in the [settings](#settings-http): **Request method**, **Success status codes**, **Follow redirects**, **Ignore certificate errors** and the **Content check** (**Must contain** / **Must not contain** and **Body** / **Headers**, the text below).

**Default:** `Disabled` (`GET`, `200-399`, follow redirects, no content check)

## Settings

:::note

The settings (timeout, wait time, buffer, TTL, don't fragment, HTTP(S) options) apply when a host is added or resumed. The help icons next to the timeout and the wait time of each protocol show the range and a recommendation.

:::

### Timeout (ms) for ICMP {#settings-icmp-timeout}

Time in milliseconds to wait for a reply, after which the ping counts as lost.

**Type:** `Integer` [Min `100`, Max `15000`]

**Default:** `4000`

### Buffer

Buffer size of the ICMP packet.

**Type:** `Integer` [Min `1`, Max `65500`]

**Default:** `32`

### TTL

Time to live of the ICMP packet.

**Type:** `Integer` [Min `1`, Max `255`]

**Default:** `64`

### Don't fragment

Don't fragment the ICMP packet.

**Type:** `Boolean`

**Default:** `Enabled`

### Time (ms) to wait between each ping for ICMP {#settings-icmp-wait-time}

Time in milliseconds to wait between each ping (ICMP). With many hosts, a short time sends many packets (e.g. 256 hosts every 100 ms = 2,560 pings per second).

**Type:** `Integer` [Min `100`, Max `15000`]

**Default:** `1000`

### Timeout (ms) for TCP {#settings-tcp-timeout}

Time in milliseconds to wait for the connection of a TCP check. A port that does not answer within this time is down.

**Type:** `Integer` [Min `100`, Max `15000`]

**Default:** `4000`

### Time (ms) to wait between each TCP check {#settings-tcp-wait-time}

Time in milliseconds to wait between each TCP check. Every check opens a connection: frequent connections can be logged or blocked as a port scan by security systems, so use `5000` or more for servers of others.

**Type:** `Integer` [Min `100`, Max `15000`]

**Default:** `1000`

### Port profiles {#settings-port-profiles}

Named ports of the TCP checks (e.g. `HTTPS` = `443/tcp`), one port each. A port profile can be entered by its name instead of a port (case-insensitive) in the port input, the profiles, the groups and the run command, so the name must be unique and must not be a port (e.g. `443` or `443/tcp`). Profiles and groups refer to a port profile by an internal ID, so they still find it after a rename.

Add a port profile with **Add...**, edit it with the context menu, `F2` or a double-click, and delete one or several with the context menu or `Del`.

**Default:** `DNS` (53), `HTTP` (80), `HTTPS` (443), `SSH` (22), `Telnet` (23), `SMTP` (25), `LDAP` (389), `LDAPS` (636), `SMB` (445), `RDP` (3389), `WinRM` (5985), `WinRM (HTTPS)` (5986)

### HTTP(S) {#settings-http}

Options of the HTTP(S) checks. A [profile](#http-options) or [group](#group-http-options) can override the request method, status codes, redirects, certificate and content check.

#### Timeout (s) for HTTP(S) {#settings-http-timeout}

Time in seconds to wait for the response (and the body of a content check), after which the check counts as lost.

**Type:** `Integer` [Min `1`, Max `60`]

**Default:** `10`

#### Time (s) to wait between each HTTP(S) check {#settings-http-wait-time}

Time in seconds to wait between each HTTP(S) check. Keep it high for servers of others: web servers, CDNs and firewalls can limit or block frequent requests (rate limit, e.g. `HTTP 429 Too Many Requests`), use `30` or more.

**Type:** `Integer` [Min `1`, Max `3600`]

**Default:** `10`

#### Request method {#settings-http-request-method}

`GET` requests the page like a browser (the whole page is transferred, its body is only checked with a content check of the body). `HEAD` only requests the headers (less traffic for large pages), but some servers reject it (e.g. `405 Method Not Allowed`) although the page works, and the body can't be checked.

**Type:** `NETworkManager.Models.Network.HttpCheckMethod`

**Default:** `GET`

**Possible values:**

- `GET`
- `HEAD`

#### Success status codes {#settings-http-success-status-codes}

Status codes of the response that count as up: codes and ranges separated by `;`. With [Follow redirects](#settings-http-follow-redirects), the status code of the final response is checked.

**Type:** `String`

**Default:** `200-399`

**Example:**

- `200-299` (only success, no redirect)
- `200-399; 401` (also a page that requires a login)

#### Follow redirects {#settings-http-follow-redirects}

Follow redirects (e.g. `http://` -> `https://`, at most 10, not from https to http) and check the final response. A redirect that is not followed (more than 10, e.g. a loop, or from https to http) is down. Disabled, the redirect itself is checked: with the success status codes `200-299` an unexpected redirect (e.g. to a maintenance or login page) is down.

**Type:** `Boolean`

**Default:** `Enabled`

#### Ignore certificate errors {#settings-http-ignore-certificate-errors}

Accept an invalid certificate (self-signed, expired, wrong name), e.g. of a device in the local network. Disabled, a certificate error is down with the reason in the tooltip of the error icon.

**Type:** `Boolean`

**Default:** `Disabled`

#### Content check {#settings-http-content-check}

Searches the body (`GET` only, the first MB) or the headers (`Name: Value`) of the response for a text, case-insensitive: **Must contain** or **Must not contain**. Only checked if the status code is a success status code. Leave the text empty to not check the content.

**Type:** `String` (text), `NETworkManager.Models.Network.HttpContentMode` (`Contains`, `NotContains`), `NETworkManager.Models.Network.HttpContentTarget` (`Body`, `Headers`)

**Default:** `Empty` (`Must contain`, `Body`)

**Example:**

- Body must not contain `Maintenance` (a proxy returns a maintenance page with status `200`)
- Body must contain `"status":"ok"`
- Headers must not contain `X-Maintenance`

### Chart time (seconds)

Time range of the chart in seconds.

**Type:** `Integer` [Min `30`, Max `3600`]

**Default:** `120`

### Expand host view

Show the chart of a host when it is added (the default for new hosts; **Expand all** / **Collapse all** change the shown hosts only).

**Type:** `Boolean`

**Default:** `Disabled`

### History (hours)

Hours the pings of a host are kept for the export (and the chart when returning to live mode). Older pings are removed; the counters and statistics include all pings since the host was started.

**Type:** `Integer` [Min `1`, Max `168`]

**Default:** `12`

### Show notification popup on status change

Show a notification popup when a host goes up or down, see [Notifications](#notifications).

**Type:** `Boolean`

**Default:** `Enabled`

### Play sound on status change

Play a system sound when a host goes up or down. Independent of the [popup](#show-notification-popup-on-status-change).

**Type:** `Boolean`

**Default:** `Disabled`

### Success threshold

Consecutive successful pings before a host is shown as up and an **Up** notification is shown. Higher values reduce noise from flapping hosts.

**Type:** `Integer` [Min `1`, Max `10`]

**Default:** `1`

### Failure threshold

Consecutive failed pings before a host is shown as down and a **Down** notification is shown. Higher values reduce noise from flapping hosts.

**Type:** `Integer` [Min `1`, Max `10`]

**Default:** `3`

### Display duration (seconds)

Time in seconds the notification popup is shown before it closes automatically.

**Type:** `Integer` [Min `3`, Max `60`]

**Default:** `10`

## Troubleshooting and limits

- A host that blocks ICMP (e.g. Windows with the firewall enabled, many cloud servers) is shown as down although it is reachable. Check it with [TCP](#protocol-and-port) on a port it answers (e.g. `RDP` (3389) or `HTTPS` (443)), or find its open ports with the [Port Scanner](./port-scanner).
- A TCP check of a port that a firewall drops (no answer) is down after the [TCP timeout](#settings-tcp-timeout); a closed port (the host answers with a reset) is down at once and shown as **Port closed**.
- A hostname is resolved once when it is added (see [preferred protocol](../settings/network.md#preffered-protocol-when-resolving-hostnames)); a later DNS change is not noticed - add the host again. The hostname is shown as entered; the DNS name (PTR) is only looked up for an IP address.
- A ping that fails with an error (e.g. the network adapter is disabled) counts as lost; the host keeps being pinged.
- An HTTP(S) check uses the system proxy. A name that can't be resolved is down with the error icon ("Could not resolve ip address for ..."); with a proxy, the proxy resolves it. A URL with credentials (`https://user:password@host`) is not accepted.
- An HTTP(S) check that is down because of the certificate (self-signed device) can be up with [Ignore certificate errors](#settings-http-ignore-certificate-errors) in the settings or the [profile](#http-options).
- A host on a slow link (e.g. VPN, mobile) may need a higher [timeout](#settings-icmp-timeout); brief losses only cause a notification after the [Failure threshold](#failure-threshold).
- With [Don't fragment](#dont-fragment), a [Buffer](#buffer) larger than the MTU of the path (e.g. above `1472` bytes with an MTU of `1500`) gets no reply.
- An input with more than `65,536` IP addresses (e.g. `10.0.0.0/8`) is refused before the exclusions; to find the active hosts of a network, use the [IP Scanner](./ip-scanner).
- The pings are only kept while the host is monitored and for the [History (hours)](#history-hours). Export them to keep them.
