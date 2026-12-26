---
sidebar_position: 20
description: "Send magic packets to wake computers from sleep or shutdown states using NETworkManager Wake on LAN. Supports custom ports and broadcast addresses."
keywords: [NETworkManager, Wake on LAN, WoL, magic packet, remote wake, power on, network wake]
---

# Wake on LAN

With **Wake on LAN** you can wake up a computer in the local network from a low power state.

:::info

Wake on LAN uses a magic packet starting with 6 bytes with the value `0xFF` followed by 16 repetitions of the MAC address of the computer to be woken up. The magic packet is sent as UDP packet (port `9` by default) to the broadcast address of the network where the computer is located. The computer must be in a low power state in order to detect the magic packet and wake up.

:::

![Wake on LAN](../img/wake-on-lan.png)

### Example inputs

| MAC address | Broadcast address | Note |
|-------------|-------------------|------|
| `00:11:22:33:44:55` | `192.168.0.255` | Broadcast address of a `192.168.0.0/24` network |
| `00-11-22-33-44-55` | `10.0.255.255` | Broadcast address of a `10.0.0.0/16` network |
| `0011.2233.4455` | `192.168.0.255` | |
| `001122334455` | `192.168.0.255` | |

A MAC address picked from the history also restores the broadcast address it was last used with.

Computers can also be woken up from the context menu of the [IP Scanner](./ip-scanner.md#context-menu) and the [Neighbor Table](./neighbor-table.md#context-menu). The broadcast address of the local network of the computer is used. If the computer isn't in a local network, only the MAC address is filled in.

## Run command

Open the tool with `wakeonlan` or `wol`. Add the MAC address (validated like the input), optionally followed by the broadcast address:

```text
wol 00:11:22:33:44:55
wol 00:11:22:33:44:55 192.168.1.255
wol 00-11-22-33-44-55 10.0.0.255
wol @pc-01
```

The magic packet is sent to the broadcast address, or to the one currently entered in the tool if none is added. If there is none, the MAC address is only filled in and a message is shown. With `Shift+Enter` (only fill in), the values are filled in without sending the magic packet. A profile (`@profile`) sends the magic packet with the MAC address and broadcast address of the profile or its group (with `Shift+Enter`, they are only filled in).

## Profile

### MAC address

MAC address of the device to wake up.

**Type:** `String`

**Default:** `Empty`

**Example:** `00:11:22:33:44:55`

### Broadcast

Broadcast address of the network in which the device is located. Only used if the checkbox is enabled (then it is required), otherwise the [broadcast address of the group](#group-broadcast) is used.

**Type:** `String`

**Default:** `Empty`

**Example:** `192.168.0.255`

## Group

### Broadcast {#group-broadcast}

Broadcast address for the profiles of the group that don't set their own [broadcast address](#broadcast) (required if the checkbox is enabled). If neither the profile nor the group has one, only the MAC address is filled in and a message is shown.

**Type:** `String`

**Default:** `Empty`

**Example:** `192.168.0.255`

## Settings

### Port

UDP port on which the magic packet is sent.

**Type:** `Integer` [Min `1`, Max `65535`]

**Default:** `9`

## Troubleshooting and limits

- The network interface card (NIC) of the computer must support Wake on LAN and the feature must be enabled in the BIOS / UEFI and in the driver settings of the NIC in Windows (e.g. **Wake on Magic Packet**). The computer must also be connected to the network via cable — Wake on LAN does not work over WLAN.
- Windows Fast Startup can prevent a computer from waking up after it was shut down. Disable it or put the computer to sleep / hibernate instead.
- The magic packet is a UDP broadcast to the [port](#port) (default `9`). Use the broadcast address of the network of the computer (e.g. `192.168.1.255` for `192.168.1.0/24`). `255.255.255.255` may only be sent on one network adapter, e.g. a VPN. Routers don't forward broadcasts by default: to wake a computer in another network, the router must forward directed broadcasts to it (or use a computer in that network). Firewalls in between must allow the packet.
- The magic packet is sent without an answer: the tool shows that it was sent, not that the computer woke up. Check it with the [Ping Monitor](./ping-monitor.md).
