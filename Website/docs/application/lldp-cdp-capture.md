---
sidebar_position: 18
description: "Capture LLDP and CDP frames to discover connected network switches and routers. NETworkManager LLDP / CDP Capture shows device name, port, and VLAN information."
keywords: [NETworkManager, LLDP, CDP, discovery protocol, network discovery, switch identification, VLAN]
---

# LLDP / CDP Capture

With **LLDP / CDP Capture** you can capture LLDP (Link Layer Discovery Protocol) and CDP (Cisco Discovery Protocol) frames to see which switch or router your device is connected to. Device name, port, VLAN, IP address and other information are shown in a list.

:::info

The Link Layer Discovery Protocol (LLDP) is a vendor-neutral Layer 2 network protocol used by network devices, especially switches, to advertise their identity, capabilities, and neighbors on an IEEE 802 Local Area Network (LAN). If configured, LLDP messages are sent out periodically as frames with the destination MAC address of `01:80:c2:00:00:0e`. The default time interval is 30 seconds.

The Cisco Discovery Protocol (CDP) is a proprietary Layer 2 protocol used by Cisco Systems to exchange information about network devices. If configured, CDP messages are sent out periodically as frames with the destination MAC address `01:00:0c:cc:cc:cc`. The default time interval is 60 seconds.

:::

:::warning[Administrator privileges required]

Without administrator privileges, capturing is not available. Use the **Restart as administrator** button to relaunch the application with elevated rights.

:::

![LLDP / CDP Capture](../img/lldp-cdp-capture.png)

### Capture

Select the **Protocol** (`LLDP / CDP` (default), `LLDP` or `CDP`) and the **Duration (s)** (`15`, `30`, `60` (default), `90`, `120`), then press **Capture**. **Stop** ends the capture early and shows what was received so far.

All connected wired network adapters are used, Wi-Fi is not supported. The packets are captured with the Packet Monitor of Windows (`pktmon`). If it is already in use, a message is shown and it isn't changed.

### Result

Usually this is one row: the switch the computer is connected to. There are several rows with several network adapters, or if a switch sends LLDP and CDP. The arrow shows the details, such as the description, model, chassis ID and local interface. With up to three rows, the details are shown right away.

### Toolbar

| Button | Description |
|--------|-------------|
| **⋮** (Actions) | **Expand all** / **Collapse all** (details of the neighbors) and **Export...** (CSV, XML or JSON file) |

### Context menu

| Action | Description |
|--------|-------------|
| **Open in** | Opens the IP address of the device (IPv4 if available) in another tool, e.g. the Web Console. Disabled if the device sends no IP address, not available with several selected neighbors |
| **Copy...** | Copies a value of the selected neighbors (one per line, without duplicates) |
| **Export...** | Exports all or the selected neighbors to a CSV, XML, or JSON file |

### Keyboard shortcuts

| Key | Action |
|-----|--------|
| `F5` / `Enter` | Start capturing |
| `Esc` | Stop capturing |

## Run command

Open the tool with `lldpcdpcapture` (or `lldp`, `cdp`). The command accepts no target and no profile, see [Run Command](../run-command.md).

## Troubleshooting and limits

- Capturing requires administrator privileges.
- The switch must send LLDP or CDP on the port (often disabled or limited to uplinks). LLDP is sent every 30 seconds, CDP every 60 seconds by default: select a duration longer than the interval, e.g. `90` seconds for CDP.
- Only directly connected devices are shown (LLDP / CDP frames are not forwarded by switches). A docking station, an unmanaged switch or a VoIP phone in between may hide the switch or show itself.
