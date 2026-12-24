---
sidebar_position: 15
description: "Query SNTP time servers and compare network time with your local clock. NETworkManager SNTP Lookup shows time offsets for accurate synchronization."
keywords: [NETworkManager, SNTP lookup, NTP, time server, time synchronization, network time, clock offset]
---

# SNTP Lookup

With **SNTP Lookup** you can query one or more SNTP servers to get the current network time and view the offset to the local clock.

Enter one or more servers, separated by `;`: the name of an [SNTP server](#sntp-servers) profile, an IP address or a hostname, optionally with a port (e.g. `Cloudflare; 10.0.0.1; ntp.example.com:1123`). Without a port, `123` is used. `[Windows NTP]` uses the time source of Windows: the configured NTP servers, or a domain controller if the computer gets its time from the domain. **Cancel** or `Esc` stops a running query.

The **Offset** (seconds) is the time of the server minus the local time, like in NTP tools (e.g. `w32tm /stripchart`): positive if the local clock is behind, negative if it is ahead. The times are shown in UTC, or in [local time](#show-times-in-local-time-instead-of-utc).

:::info

SNTP (Simple Network Time Protocol) is a simplified version of NTP (Network Time Protocol) used for synchronizing clocks between devices on a network. It is designed for scenarios where precise timing is not critical. SNTP servers obtain their time from upstream NTP or SNTP servers and distribute it to clients. SNTP operates over UDP and uses port 123 by default. It is widely supported by operating systems and network devices.

:::

![SNTP Lookup](../img/sntp-lookup.png)

### Toolbar

The header of the result shows how many servers answered, the errors and the time of the last query. The menu on the right exports the results.

### Context menu

| Action | Description |
|--------|-------------|
| **Open in** | Opens the server in another tool (the remote tools with the connect dialog) |
| **Copy** | Copies the selected information to the clipboard; with several servers selected one per line |
| **Export...** | Exports the results shown (all or the selected ones) to a file in the order shown, see [Export format](../faq/export-format.md) |

## Run command

Open the tool with `sntplookup`, `sntp` or `ntp`. Add servers (validated like the input) to query them, e.g. `sntp 10.0.0.1` or `sntp cloudflare;"Google Public NTP"` (a name with spaces in quotes). `[Windows NTP]` and the SNTP server profiles are suggested while the servers are typed (also after a `;`). Without a server, only the tool is opened. See [Run Command](../run-command.md).

## Settings

### SNTP servers

List of SNTP server profiles. A profile can contain one or more SNTP servers with host/IP address and port.

**Type:** `List<NETworkManager.Models.Network.ServerConnectionInfoProfile>`

**Default:**

| Name              | Server(s)                                                                                                     |
| ----------------- | ------------------------------------------------------------------------------------------------------------- |
| Cloudflare        | `time.cloudflare.com:123`                                                                                     |
| Google Public NTP | `time.google.com:123; time1.google.com:123; time2.google.com:123; time3.google.com:123; time4.google.com:123` |
| Microsoft         | `time.windows.com:123`                                                                                        |
| pool.ntp.org      | `0.pool.ntp.org:123; 1.pool.ntp.org:123; 2.pool.ntp.org:123; 3.pool.ntp.org:123`                              |

:::note

Right-click on a selected SNTP server profile to `edit` or `delete` it.

You can also use the Hotkeys `F2` (`edit`) or `Del` (`delete`) on a selected SNTP server profile.

At least one SNTP server profile must exist.

:::

### Timeout (ms)

Timeout in milliseconds after which the SNTP request is canceled. Resolving the hostname of a server is not included.

**Type:** `Integer` [Min `100`, Max `15000`]

**Default:** `4000`

### Show times in local time (instead of UTC)

Show the times in the time zone of the computer. The column headers show the difference to UTC (e.g. `UTC+01:00`). The export is always in UTC.

**Type:** `Boolean`

**Default:** `Disabled`

## Troubleshooting and limits

- The SNTP servers must be reachable via UDP port `123` (or the port of the server). Many company networks only allow the internal time servers: add them as an [SNTP server](#sntp-servers) profile.
- A server that doesn't answer within the [timeout](#timeout-ms) is shown with an error, also if its hostname can't be resolved.
- A server that refuses the request (e.g. too many requests) or whose own clock is not synchronized is shown with an error instead of a wrong time.
- The offset is calculated like NTP from one request and includes the asymmetry of the network delay; on a slow or busy link (e.g. VPN, Wi-Fi), the offset varies by some milliseconds. Use a server close to you for a precise value.
- The tool only shows the time, it doesn't set the clock of the computer.
