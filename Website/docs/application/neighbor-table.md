---
sidebar_position: 29
description: "View and manage IP-to-MAC address mappings for both IPv4 (ARP) and IPv6 (NDP) with NETworkManager. Add or delete neighbor entries, filter by state, and inspect interface assignments."
keywords: [NETworkManager, neighbor table, ARP table, NDP, IPv4, IPv6, ARP cache, NDP cache, IP to MAC, MAC address, address resolution, neighbor discovery]
---

# Neighbor Table

The **Neighbor Table** shows the IP-to-MAC address mappings that the operating system has cached for both IPv4 (ARP) and IPv6 (NDP). It lists all devices on the local network with which the computer has recently communicated.

:::info

**IPv4 – ARP (Address Resolution Protocol)** is a layer-2 protocol that maps IPv4 addresses to MAC addresses. When a device needs to send data to an IPv4 address, it first checks the ARP cache. If no entry is found it broadcasts an ARP request; the target replies with its MAC address and the entry is added to the cache.

**IPv6 – NDP (Neighbor Discovery Protocol)** fulfills the same purpose for IPv6. Instead of broadcasts, NDP uses ICMPv6 Neighbor Solicitation and Advertisement messages sent to a solicited-node multicast address.

Both protocols are susceptible to spoofing/poisoning attacks that can manipulate the cached mappings, which can lead to man-in-the-middle scenarios.

:::

:::warning[Administrator privileges required]

Without administrator privileges, the view is read-only. Use the **Restart as administrator** button to relaunch the application with elevated rights.

:::

![Neighbor Table](../img/neighbor-table.png)

### Toolbar

| Button | Description |
|--------|-------------|
| **Add entry...** | Opens a dialog to add a permanent static neighbor entry |
| **Delete table** | Removes all dynamic entries (permanent entries are preserved) |

### Context menu

| Action | Description |
|--------|-------------|
| **Wake on LAN** | Sends a magic packet to the MAC address of the entry with [Wake on LAN](./wake-on-lan.md). For IPv6 addresses, only the MAC address is filled in |
| **Copy** | Copies the selected information to the clipboard |
| **Export...** | Exports the results shown (all or the selected ones) to a file in the order shown, see [Export format](../faq/export-format.md) |
| **Delete** | Removes the selected entry |

### Keyboard shortcuts

| Key | Action |
|-----|--------|
| `F5` | Refresh |

## Columns

| Column | Description |
| --- | --- |
| **IP Address** | IPv4 or IPv6 address of the cached neighbor. |
| **Interface** | Human-readable name of the network interface the entry belongs to (e.g. `Ethernet`, `Wi-Fi`). |
| **MAC Address** | Link-layer (MAC) address associated with the IP address. |
| **State** | Current reachability state of the entry (see [States](#states) below). |
| **Multicast** | Indicates whether the IP address is a multicast address. |

## States

| State | Description |
| --- | --- |
| `Unreachable` | The neighbor is no longer reachable and the entry is about to be removed. |
| `Incomplete` | An ARP/NDP request has been sent but no reply has been received yet. |
| `Probe` | The system is actively probing the neighbor to verify reachability. |
| `Delay` | Waiting for an upper-layer protocol to confirm reachability before sending a probe. |
| `Stale` | The entry exists but has not been recently confirmed; will be verified on next use. |
| `Reachable` | The neighbor has been confirmed reachable within the last reachability timeout. |
| `Permanent` | A static entry that was manually added and will not expire. |

## Run command

Open the tool with `neighbortable`. The command accepts no target and no profile, see [Run Command](../run-command.md).

## Add entry

The **Add entry** dialog opens by clicking the **Add entry...** button. It creates a new permanent static neighbor entry that maps an IP address to a MAC address.

![Add entry](../img/neighbor-table-entry.png)

### IP address

IPv4 or IPv6 address of the device.

**Type:** `String`

**Default:** `Empty`

**Example:** `10.0.0.10`, `2001:db8::1`

:::note

Both IPv4 and IPv6 addresses are accepted. The field is required and validated for the correct address format.

:::

### MAC address

MAC address of the device the [IP address](#ip-address) should be mapped to.

**Type:** `String`

**Default:** `Empty`

**Example:**

- `00:1A:2B:3C:4D:5E`
- `00-1A-2B-3C-4D-5E`

:::note

The field is required and validated for a correct MAC address format.

:::

### Interface

The network interface on which the entry is created.

**Type:** `Dropdown`

**Default:** Last used interface, or the first available interface.

:::note

Adding a static entry requires administrator privileges. Internally, NETworkManager uses `New-NetNeighbor` (PowerShell `NetTCPIP` module) to create the entry with state `Permanent`.

:::

## Troubleshooting and limits

- Without administrator privileges, entries can't be added or deleted.
- The table only contains devices in the subnets of the local network adapters that the computer communicated with recently. Devices behind a router are never in the table (the MAC address of the router is used for them). To fill the table for a subnet, scan it with the [IP Scanner](./ip-scanner.md).
- Entries that are not used expire after a short time (dynamic entries), static entries stay until they are deleted.
- Several IP addresses with the same MAC address can be a router (proxy ARP), a host with several IP addresses or a spoofing attack.
