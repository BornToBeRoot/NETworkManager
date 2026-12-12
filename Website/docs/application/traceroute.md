---
sidebar_position: 6
description: "Trace the route packets take to reach a destination host using ICMP. NETworkManager Traceroute visualizes network hops and response times."
keywords: [NETworkManager, traceroute, network hops, route tracing, network path, ICMP trace, network diagnostics]
---

# Traceroute

With the **Traceroute** you can trace the route to a host using ICMP echo requests to determine the network path and each intermediate hop.

:::info

Traceroute works by sending ICMP packets with incrementally increasing TTL (Time to Live) values. Each router along the path decrements the TTL by one; when it reaches zero, the router discards the packet and sends back an ICMP "time exceeded" message, revealing its address. This process repeats until the destination is reached.

:::

![Traceroute](../img/traceroute.png)

## Modes

Select the **Mode** next to the host. A new tab uses the last used mode; a host from the history gets the mode it was last traced with.

| Mode | Description |
|------|-------------|
| **Trace** | Traces the route once with three pings per hop (like `tracert`) and shows their times. The hops are probed in parallel (up to 10 at a time, 50 ms apart); a hop is shown as soon as its pings are back, hostname and geolocation follow. |
| **Continuous** | Monitors the route until **Stop** (like `mtr`): discovers the hops with one ping per hop, then pings each hop every [Time (ms) to wait between each ping](#time-ms-to-wait-between-each-ping) and shows its statistics since the start. |

The header shows when the last trace ended, or since when the continuous mode runs (green dot) and when it stopped.

### Continuous mode

| Column | Description |
|--------|-------------|
| **Packet loss** | Lost pings in percent |
| **Sent** / **Received** | Pings sent to / answered by the hop |
| **Last** / **Average time** / **Minimum** / **Maximum** | Round-trip times |
| **Jitter** | Average difference between consecutive round-trip times |

The dot of a hop shows its state (details in the tooltip):

| State | Description |
|-------|-------------|
| Green | No packet loss |
| Gray | Loss **only on this hop** (a following hop has none): the router limits or drops its ICMP replies but forwards the traffic - not a problem |
| Orange | Loss that continues to the following hops (also if they lose less) - the problem starts here |
| Red | No replies, also not from the following hops, or only error replies (e.g. unreachable): the path ends here |

:::note

The route is discovered once at the start: a changed route shows up as more addresses in the details of a hop; **Stop** and **Start** discovers it again. If the destination doesn't reply, the hops up to the last one that replied are monitored. Each hop is pinged on its own: 30 hops send about 30 pings per second (default wait time), spread over the second.

:::

### Hop list

Click a hop to select it (`Ctrl` / `Shift` or drag for several); `Ctrl+C` copies the selected hops as tab-separated lines. Selected hops are highlighted on the [Map](#map).

A row shows the round-trip times as a small chart in the continuous mode ([Chart time](#chart-time-seconds), hover for the values), and location (continent › country, **Local** for private addresses), ISP and AS number with [Check IP geolocation](#check-ip-geolocation). The arrow at the start of a row opens its details: the IP geolocation and, in the continuous mode, all addresses that answered (only for hops with an IP geolocation or several addresses).

Click a column header to sort (again to reverse; statistics sort the highest first, hops without reply before all others). The sort is per tab, not saved; **Hop** is the route order.

The menu (`⋮`) next to **Route**:

| Action | Description |
|--------|-------------|
| **Expand all** / **Collapse all** | Shows or hides the details of all hops |
| **Export...** | Exports all or the selected hops in the order shown (the continuous mode: the statistics), see [Export format](../faq/export-format.md) |

### Example inputs

- `server-01.borntoberoot.net`
- `10.0.0.1`

A pasted URL (e.g. `https://borntoberoot.net/docs`) is converted to its host.

### Context menu

| Action | Description |
|--------|-------------|
| **IP Scanner** / **Port Scanner** / **Ping Monitor** | Opens the IP address of the hop in the tool |
| **DNS lookup...** > **IP address** / **Hostname** | Looks up the IP address (`PTR`) or the hostname in [DNS Lookup](./dns-lookup) |
| **RDAP...** > **IP address** / **Hostname** / **ASN** | Queries the registration data (e.g. network and owner) of the IP address, the domain of the hostname or the AS number in [RDAP](./rdap) |
| **Remote Desktop** / **PowerShell** / **PuTTY** / **TigerVNC** / **SNMP** | Opens the IP address of the hop in the tool |
| **Copy...** | Copies a value of the hop (hop, times, IP address, hostname, IP geolocation) |
| **Export...** | Exports all or the selected hops in the order shown, see [Export format](../faq/export-format.md) |

Actions are disabled without IP address (timed out), hostname (no `PTR` record) or IP geolocation. With several hops selected, only **Copy** (`Ctrl+C`) and **Export...** are available.

### Keyboard shortcuts

| Key      | Action                                    |
| -------- | ----------------------------------------- |
| `Enter`  | Start the trace / the continuous mode     |
| `Esc`    | Cancel the trace / stop the continuous mode |
| `Ctrl+C` | Copy the selected hops                    |
| `Ctrl+T` | Open a new tab                            |

### Map

The **Map** below the hop list shows the geolocation of each hop on an offline world map, connected by arrows in the order of the route. A dashed gray arrow skips hops without geolocation (private or timed out). New hops fade in (if animations are enabled), selected hops have a ring.

:::note

Only shown if [Check IP geolocation](#check-ip-geolocation) and [Show map](#show-map) are both enabled.

:::

Hover a marker for its details (location, ISP/ASN, hostname, IP address, average round-trip time) in the bottom-right panel, or an arrow for the locations it connects.

| Action | Description |
|--------|-------------|
| **Mouse wheel** | Zoom |
| **Left mouse button + drag** | Pan |
| **Reset** (top-right) | Fits the map to the route |

The **Map** toggle (top-left) collapses or expands the map.

## Run command

Open the tool with `traceroute`, `trace` or `tracert`. Add a host (validated like the input) to trace the route to it in a new tab:

```text
trace 1.1.1.1
trace borntoberoot.net
tracert 10.0.0.1
trace @server-01
trace 1.1.1.1 continuous
```

Every command opens a new tab; a trace in another tab continues. `Shift+Enter` only fills in the host. `continuous` monitors the route, `trace` (default) traces it once, regardless of the last used mode. A profile (`@profile`) uses its mode (or its group's).

## Profile

### Inherit host from general

Inherit the host from the general settings.

**Type:** `Boolean`

**Default:** `Enabled`

:::note

If this option is enabled, the [Host](#host) is overwritten by the host from the general settings and the [Host](#host) is disabled.

:::

### Host

Hostname or IP address to trace the route to.

**Type:** `String`

**Default:** `Empty`

**Example:**

- `server-01.borntoberoot.net`
- `1.1.1.1`

### Mode {#profile-mode}

Mode of the profile instead of the one of its group or the last used one (**Override default settings**).

**Type:** `NETworkManager.Models.Network.TracerouteMode`

**Default:** `Trace`

**Possible values:**

- `Trace`
- `Continuous`

## Group

### Mode {#group-mode}

Mode for the profiles of the group that don't set their own, instead of the last used one (**Override default settings**).

**Type:** `NETworkManager.Models.Network.TracerouteMode`

**Default:** `Trace`

**Possible values:**

- `Trace`
- `Continuous`

## Settings

### Maximum hops

Maximum number of hops to search for the target.

**Type:** `Integer` [Min `1`, Max `255`]

**Default:** `30`

### Timeout (ms)

Timeout in milliseconds for each ICMP packet, after which the packet is considered lost.

**Type:** `Integer` [Min `100`, Max `15000`]

**Default:** `4000`

### Buffer

Buffer size of the ICMP packet.

**Type:** `Integer` [Min `1`, Max `65500`]

**Default:** `32`

### Don't fragment

Don't fragment the ICMP packet: if the [Buffer](#buffer) is larger than the MTU of a link, the trace ends there with `Packet too big.` (finds the link with the smaller MTU); disabled, the packet is fragmented and the trace continues. IPv4 only: IPv6 routers never fragment.

**Type:** `Boolean`

**Default:** `Enabled`

### Resolve hostname

Resolve the hostname of the IP address (PTR lookup) for each hop.

**Type:** `Boolean`

**Default:** `Enabled`

### Check IP geolocation

Enables or disables the resolution of the IP geolocation for each hop via [`ip-api.com`](https://ip-api.com/). `ip-api.com` receives the IP addresses of the public hops (`http`, not encrypted).

:::note

The free API endpoint is limited to 45 requests per minute, supports only the `http` protocol and is available for non-commercial use only.

:::

**Type:** `Boolean`

**Default:** `Disabled`

### Show map

Shows the [Map](#map) below the hop list.

:::note

Only takes effect if [Check IP geolocation](#check-ip-geolocation) is also enabled — without it, no hop has a resolved geolocation to plot.

:::

**Type:** `Boolean`

**Default:** `Enabled`

### Time (ms) to wait between each ping

Continuous mode: time in milliseconds to wait after a ping of a hop before its next ping. Routers limit their ICMP replies, a short time shows more loss on hops that are not a problem.

**Type:** `Integer` [Min `500`, Max `15000`]

**Default:** `1000`

### Chart time (seconds)

Continuous mode: time range of the chart in the row of a hop in seconds. A change applies to the next start.

**Type:** `Integer` [Min `30`, Max `3600`]

**Default:** `120`

### Expand hop view

Show the details of a hop (IP geolocation, addresses) when it is added. **Expand all** / **Collapse all** change the shown hops only.

**Type:** `Boolean`

**Default:** `Disabled`

## Troubleshooting and limits

- ICMP only (no UDP or TCP traceroute). A hop that times out doesn't send (or rate-limits) ICMP "time exceeded" messages; the trace continues. If the target drops ICMP, the last hops time out until [Maximum hops](#maximum-hops).
- An "unreachable" reply (e.g. `Destination host unreachable.`, a firewall rejecting ICMP) or `Packet too big.` (the [Buffer](#buffer) exceeds the MTU of a link with [Don't fragment](#dont-fragment)) ends the trace at that hop like `tracert`; the reason is shown below the input.
- Routers answer ICMP with low priority: a high time or loss on one hop but not on the following ones is not a problem of the path (gray dot in the continuous mode).
- A hop without hostname has no `PTR` record.
- The geolocation is only looked up for public addresses, one request after the other. `ip-api.com` allows 45 requests per minute: lookups pause before the limit and continue after the reset, so on long or repeated traces some hops have no geolocation (and no marker).
- The route can differ per probe (load balancing): a trace shows one address per hop, the continuous mode lists all of them in the details.
