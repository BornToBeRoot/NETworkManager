---
sidebar_position: 5
description: "Monitor the reachability of one or multiple hosts with continuous ICMP echo requests or TCP connections to a port. NETworkManager Ping Monitor tracks uptime and latency in real time."
keywords: [NETworkManager, ping monitor, ICMP ping, TCP ping, TCP port monitor, host monitoring, network uptime, latency monitor, continuous ping]
---

# Ping Monitor

With the **Ping Monitor** you can monitor one or multiple hosts with continuous ICMP echo requests: every host shows whether it is up or down, the round-trip time as a chart and statistics, and a notification can be shown when it goes down or up again.

:::info

ICMP (Internet Control Message Protocol) is a network-layer protocol for diagnostic and control messages. An ICMP echo request (ping) asks a host to send back an echo reply, confirming it is reachable.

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

Multiple inputs can be combined with a semicolon (`;`). A column pasted from Excel (one entry per line) is converted to the semicolon-separated form automatically.

An input starting with `!` excludes its IP addresses from the other inputs, e.g. `10.0.0.0/24; !10.0.0.1; !10.0.0.200-254` (a hostname excludes all its IPv4 and IPv6 addresses). At least one input without `!` is required. If the hostname of an exclusion can't be resolved, nothing is added.

Every IP address is added as its own host (a `/24` adds 256 hosts) to the group **Hosts**, or to the group of the profile. A host that is already monitored in the same group (same IP address) is skipped. More than `256` hosts must be confirmed, more than `4,096` can't be added at once (counted without the exclusions and the skipped hosts).

:::

### Monitored hosts

The header above the hosts:

| Element | Description |
| ------- | ----------- |
| **Up** / **Down** / **Paused** | Shows only the hosts with the checked status, e.g. only **Down** (updated when a host changes its status) |
| **Search** | Shows only the hosts whose title, IP address, hostname or group contains the text |
| **⋮** | **Resume all** / **Pause all**, **Expand all** / **Collapse all** (charts of the shown hosts), **Close all** |

Below the header and in every group header: `12 Hosts · ● 10 Up · ● 1 Down · ● 1 Paused`. The filter only hides hosts: hidden hosts keep being pinged and notified, and the summaries count all hosts. If nothing matches, click **Nothing found!** to clear the filter.

The **⋮** of a group header (or a right-click on it) opens the same actions for the group: **Start group**, **Pause group**, **Expand all** / **Collapse all**, **Close group**.

### Protocol and port {#protocol-and-port}

The **Protocol** drop-down next to the host input selects how the hosts are checked:

- **ICMP** (default): an echo request (ping), like the `ping` command.
- **TCP**: a connection to a port, for hosts that block ICMP or to check a service. The **Port** input (only shown for TCP) takes one port (`443` or `443/tcp`) or the name of a [port profile](#settings-port-profiles) (e.g. `HTTPS`), with the recently used ports and `Tab` to complete the name of a port profile.

One port per host - the Ping Monitor shows whether a host (or service) is up, it is not a port scanner. To check several ports of a host, add it once per port; the same host with another port (or with ICMP) is another entry. The tag of a host shows its check (`icmp` or `443/tcp`).

A connection to an open port is up, the time shown is the time to connect. A closed port (the host refused the connection) is down and the tooltip of the status icon shows **Port closed**. No answer (timeout, filtered port, host unreachable) is down too.

The protocol and the port used to add the hosts are the defaults of the next input (`443` until a port was used). A host selected from the history gets the protocol and port it was last added with; a typed host keeps the current ones.

The export of a TCP host has the columns `Timestamp`, `IPAddress`, `Hostname`, `Port`, `Status` and `Time` (no `TTL` and `Bytes` - there is no ICMP packet), the export of an ICMP host is unchanged.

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
| **Port Scanner**, **Traceroute**, **DNS Lookup**, **Remote Desktop**, **PowerShell**, **PuTTY**, **TigerVNC** | Opens the host (hostname, otherwise IP address) in the tool |
| **Copy** | Copies a value to the clipboard (also minimum, average, maximum time and jitter) |
| **Export...** | Exports the pings of the host (see [History (hours)](#history-hours)) to a file, see [Export format](../faq/export-format.md) |

### Notifications

When a host goes down or up again (after the [Failure threshold](#failure-threshold) / [Success threshold](#success-threshold)), a popup is shown in the bottom-right corner of the primary screen (optionally with a sound), like in the [IP Scanner](./ip-scanner#show-notification-popup-on-changes):

- One host: the hostname as title and a line like `10.0.0.1 · Down`.
- Several hosts within one second (e.g. an uplink outage): one popup, one line per host (`10.0.0.5 (server) · Down`, down first); more than six as `(+47 more) · Down`. The title is the group, or **Ping Monitor** for several groups.
- The first status after a host was added, and a host that changes back within the second, are not notified.
- A click opens the Ping Monitor, **×** closes the popup. It closes after the [Display duration (seconds)](#display-duration-seconds).

## Run command

Open the tool with `pingmonitor` or `ping`, optionally with hosts (like the input, also ranges, subnets and exclusions) or a profile:

```text
ping 10.0.0.1
ping 10.0.0.1; 10.0.0.2; server-01
ping 10.0.0.0/29; !10.0.0.1
ping @server-01
ping 10.0.0.1 443
ping 10.0.0.1 443/tcp
ping 10.0.0.1; server-01 https
ping 10.0.0.1 "WinRM (HTTPS)"
```

The hosts are added and pinged; `Shift+Enter` only fills in the input. A profile (`@profile`) adds its host with the [protocol](#protocol) and port of the profile or of its [group](#group), otherwise with the protocol and port of the input.

Without a port the hosts are checked with ICMP. A port (`443`, `443/tcp`) or the name of a [port profile](#settings-port-profiles) after the hosts is checked with TCP (case-insensitive, a name with spaces in quotes); the port profiles are suggested after the host.

## Profile

### Inherit host from general

Inherit the host from the general settings.

**Type:** `Boolean`

**Default:** `Enabled`

:::note

If this option is enabled, the [Host](#host) is overwritten by the host from the general settings and the [Host](#host) is disabled.

:::

### Host

Hostname, IP address or range to ping (same formats as the [input](#example-inputs)).

**Type:** `String`

**Default:** `Empty`

**Example:**

- `server-01.borntoberoot.net`
- `1.1.1.1`

### Protocol

Protocol of the checks. Only used if the checkbox is enabled (then also the [port](#port) for TCP), otherwise the [protocol and port of the group](#protocol-1) are used (if set there), otherwise the protocol and port of the input.

**Type:** `NETworkManager.Models.Network.HostMonitorMethod`

**Default:** `ICMP`

**Possible values:**

- `ICMP`
- `TCP`

### Port

Port of the TCP check: a port (`443` or `443/tcp`) or the name of a [port profile](#settings-port-profiles) (selectable in the list). Only used if the protocol is overridden and is `TCP` (then the port is required).

**Type:** `String`

**Default:** `Empty`

**Example:**

- `443`
- `22/tcp`
- `HTTPS`

:::note

A port profile is referenced by the profile, so changes to the port profile apply to the profile, also if it is renamed. Its port is saved with the profile as well: if the port profile can't be found (it was deleted, or the profile file is shared from another computer - port profiles are saved in the settings of each computer), the saved port is used and a note is shown.

:::

## Group

### Protocol

Protocol of the checks for the profiles of the group that don't override it (with the [port](#port-1) for TCP). If neither the profile nor the group overrides the protocol, the protocol and port of the input are used.

**Type:** `NETworkManager.Models.Network.HostMonitorMethod`

**Default:** `ICMP`

**Possible values:**

- `ICMP`
- `TCP`

### Port

Port of the TCP check for the profiles of the group, like the [port of a profile](#port): a port or the name of a [port profile](#settings-port-profiles). Only used if the protocol is overridden and is `TCP` (then the port is required).

**Type:** `String`

**Default:** `Empty`

**Example:**

- `22`
- `RDP`

## Settings

:::note

The settings of the ping (timeout, buffer, TTL, don't fragment, wait time of the protocol) apply when a host is added or resumed.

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

### Timeout (ms) for TCP {#settings-tcp-timeout}

Time in milliseconds to wait for the connection of a TCP check. A port that does not answer within this time is down.

**Type:** `Integer` [Min `100`, Max `15000`]

**Default:** `4000`

### Time (ms) to wait between each ping for ICMP {#settings-icmp-wait-time}

Time in milliseconds to wait between each ping (ICMP).

### Time (ms) to wait between each TCP check {#settings-tcp-wait-time}

Time in milliseconds to wait between each TCP check. The default is 1000 ms; a shorter wait is fine for hosts you run, but a web service receives one connection per check.

**Type:** `Integer` [Min `100`, Max `15000`]

**Default:** `1000`

### Port profiles {#settings-port-profiles}

Named ports of the TCP checks (e.g. `HTTPS` = `443/tcp`), one port each. A port profile can be entered by its name instead of a port (case-insensitive) in the port input, the profiles, the groups and the run command, so the name must be unique and must not be a port (e.g. `443` or `443/tcp`). Profiles and groups refer to a port profile by an internal ID, so they still find it after a rename.

Add a port profile with **Add...**, edit it with the context menu, `F2` or a double-click, and delete one or several with the context menu or `Del`.

**Default:** `DNS` (53), `HTTP` (80), `HTTPS` (443), `SSH` (22), `Telnet` (23), `SMTP` (25), `LDAP` (389), `LDAPS` (636), `SMB` (445), `RDP` (3389), `WinRM` (5985), `WinRM (HTTPS)` (5986)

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
- A host on a slow link (e.g. VPN, mobile) may need a higher [timeout](#timeout-ms); brief losses only cause a notification after the [Failure threshold](#failure-threshold).
- With [Don't fragment](#dont-fragment), a [Buffer](#buffer) larger than the MTU of the path (e.g. above `1472` bytes with an MTU of `1500`) gets no reply.
- An input with more than `65,536` IP addresses (e.g. `10.0.0.0/8`) is refused before the exclusions; to find the active hosts of a network, use the [IP Scanner](./ip-scanner).
- The pings are only kept while the host is monitored and for the [History (hours)](#history-hours). Export them to keep them.
