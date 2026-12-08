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

### Example inputs

- `server-01.borntoberoot.net`
- `10.0.0.1`

A pasted URL (e.g. `https://borntoberoot.net/docs`) is converted to its host.

### Context menu

Right-clicking a hop allows forwarding it to another tool (e.g. [Port Scanner](./port-scanner), [DNS Lookup](./dns-lookup)) or querying the registration data of its IP address (e.g. the network and its owner), hostname or AS number via [RDAP](./rdap).

| Action | Description |
|--------|-------------|
| **IP Scanner** / **Port Scanner** / **Ping Monitor** | Opens the IP address of the hop in the tool |
| **DNS lookup...** > **IP address** / **Hostname** | Looks up the IP address (`PTR`) or the hostname in [DNS Lookup](./dns-lookup) |
| **RDAP...** > **IP address** / **Hostname** / **ASN** | Queries the registration data of the IP address, the registered domain of the hostname or the AS number (from the IP geolocation) in [RDAP](./rdap) |
| **Remote Desktop** / **PowerShell** / **PuTTY** / **TigerVNC** / **SNMP** | Opens the IP address of the hop in the tool |
| **Copy...** | Copies a value of the hop (hop, times, IP address, hostname, IP geolocation) to the clipboard |
| **Export...** | Exports the results shown (all or the selected ones) to a file in the order shown, see [Export format](../faq/export-format.md) |

Actions are disabled if the hop has no IP address (timed out), no hostname (no `PTR` record) or no IP geolocation. If multiple hops are selected, only **Export...** is available.

### Keyboard shortcuts

| Key      | Action                          |
| -------- | ------------------------------- |
| `Enter`  | Start the trace                 |
| `Esc`    | Cancel the running trace        |
| `Ctrl+T` | Open a new tab                  |

### Map

Below the hop list, a **Map** visualizes each resolved hop's geolocation on an offline world map. Consecutive hops are connected with curved, directional arrows showing the path the trace took. A dashed gray arrow skips hops without a geolocation (e.g. private addresses or timed out hops), so the route between them is unknown. New hops fade in while the trace runs (if animations are enabled).

:::note

The map is only shown if [Check IP geolocation](#check-ip-geolocation) and [Show map](#show-map) are both enabled — without a resolved geolocation, there is nothing to plot a hop's marker at.

:::

Hover a marker to show its details (location, ISP/ASN, hostname, IP address and average round-trip time) in the bottom-right info panel. Hovering an arrow shows just the source and destination location of that segment.

You can interact with the map:

| Action | Description |
|--------|-------------|
| **Mouse wheel** | Zoom in and out |
| **Left mouse button + drag** | Pan the map |
| **Reset** (top-right) | Resets pan/zoom to fit the current route |

Click the **Map** toggle in the top-left corner to collapse or expand the map.

## Run command

Open the tool with `traceroute`, `trace` or `tracert`. Add a host (validated like the input) to trace the route to it in a new tab:

```text
trace 1.1.1.1
trace borntoberoot.net
tracert 10.0.0.1
trace @server-01
trace 1.1.1.1 continuous
```

Every command opens a new tab, a trace running in another tab continues. With `Shift+Enter` (only fill in), the host is filled in without starting the trace. A profile (`@profile`) traces its host with its mode (or the one of its group).

Add `continuous` to monitor the route continuously, `trace` (default) traces it once - also if the last used mode in the tool is continuous.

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

Don't fragment the ICMP packet. If the [Buffer](#buffer) is larger than the MTU of a link, the router answers `Packet too big.` and the trace ends there (to find the link with the smaller MTU); disabled, the packet is fragmented and the trace continues. Only for IPv4: IPv6 routers never fragment, an IPv6 trace always ends with `Packet too big.` on such a link.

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

## Troubleshooting and limits

- Every hop is probed with three ICMP echo requests (no UDP or TCP traceroute). A hop without answer (shown as timed out) is a router that doesn't send ICMP "time exceeded" messages or rate-limits them, the trace still continues. If the target drops ICMP, the last hops time out until [Maximum hops](#maximum-hops) is reached.
- If a router or the target answers that the destination is unreachable (e.g. `Destination host unreachable.`, a firewall that rejects ICMP) or the packet can't be forwarded (e.g. `Packet too big.` if the [Buffer](#buffer) is larger than the MTU of a link and [Don't fragment](#dont-fragment) is enabled), the trace ends at this hop like `tracert` and the reason is shown below the input.
- The time of a hop is the time of its ICMP reply. Routers answer with a low priority, so a high time on one hop (but not on the following ones) is not a problem of the path.
- A hop without hostname has no `PTR` record in DNS.
- The geolocation is only looked up for public IP addresses (not for private ones). The free endpoint of `ip-api.com` allows 45 requests per minute: the lookups stop shortly before the limit and continue after it is reset, so on long or repeated traces some hops have no geolocation (and no marker on the map). It is only used if [Check IP geolocation](#check-ip-geolocation) is enabled; the request is sent via `http`.
- The route may differ for every probe (load balancing), only one address per hop is shown.
