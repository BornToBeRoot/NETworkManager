---
sidebar_position: 24
description: "Calculate IPv4 and IPv6 subnets, perform subnetting and supernetting with NETworkManager Subnet Calculator. Supports CIDR and dotted-decimal notation."
keywords: [NETworkManager, subnet calculator, subnetting, supernetting, CIDR calculator, IPv4 subnet, IPv6 subnet, network calculator]
---

# Subnet Calculator

With the **Subnet Calculator** you can [calculate a subnet](#calculator), [split subnets](#subnetting) and combine two subnets into a [supernet](#supernetting). Both IPv4 and IPv6 are supported.

Select the **Mode** next to the input. The subnet is kept when you change the mode, e.g. to split a calculated subnet. A new tab starts with the last used mode, and several calculations can be open at once.

## Calculator

With the mode **Calculator**, you can calculate a subnet by entering the IP address and the subnet mask. The subnet mask can be entered in CIDR notation.

Example inputs:

- `10.0.0.0/16`
- `192.168.0.0/255.255.255.0`
- `2001:db8::/32`

![Subnet Calculator - Calculator](../img/subnet-calculator--calculator.png)

:::note

Right-click on a value to copy it. **Export...** is available in the actions menu (⋮) above the result.

:::

## Subnetting

With the mode **Subnetting**, you can split a subnet into smaller subnets. The subnet mask can be entered in CIDR notation.

Example inputs:

| Subnet                      | New subnet mask   |
| --------------------------- | ----------------- |
| `10.0.0.0/16`               | `/18`             |
| `192.168.0.0/255.255.255.0` | `255.255.255.128` |
| `2001:db8::/32`             | `/48`             |

![Subnet Calculator - Subnetting](../img/subnet-calculator--subnetting.png)

:::note

Right-click on the selected subnets to copy or export the information. **Export...** is also available in the actions menu (⋮) above the list.

:::

## Supernetting

With the mode **Supernetting**, you can create a supernet: the smallest subnet that includes both given subnets. It can also include addresses of neither (e.g. `10.0.0.0/16` and `10.2.0.0/16` result in `10.0.0.0/14`). The subnet mask can be entered in CIDR notation.

Example inputs:

| Subnet 1                    | Subnet 2          |
| --------------------------- | ----------------- |
| `10.0.0.0/16`               | `10.2.0.0/16`     |
| `192.168.0.0/255.255.255.0` | `192.168.4.0/23`  |
| `2001:db8::/48`             | `2001:db8:1::/48` |

![Subnet Calculator - Supernetting](../img/subnet-calculator--supernetting.png)

:::note

Right-click on a value to copy it. **Export...** is available in the actions menu (⋮) above the result.

:::

## Run command

Open the tool with `subnetcalculator`, `subnet` or `ipcalc`. Add a subnet (validated like the input), optionally followed by a second value, which selects the mode. The mode is shown below the input, and the command opens a new tab:

- Only a subnet: calculated in [Calculator](#calculator).
- A new subnet mask or CIDR (e.g. `/26`, `26` or `255.255.255.192`): the subnet is split in [Subnetting](#subnetting). The new mask must be between the CIDR of the subnet and `/32` (IPv4) or `/128` (IPv6).
- A second subnet: the supernet of both is calculated in [Supernetting](#supernetting).

```text
subnet 10.0.0.0/16
ipcalc 192.168.0.0/255.255.255.0
subnet 10.0.0.0/16 /24
subnet 2001:db8::/32 /48
subnet 10.0.0.0/24 10.0.1.0/24
subnet 2001:db8::/48 2001:db8:1::/48
```

With `Shift+Enter` (only fill in), the values are filled in without calculating. This tool has no profiles (`@profile`).

## Troubleshooting and limits

- A subnetting into more than `65,536` subnets must be confirmed, since it can take some time and memory. More than `262,144` subnets can't be created at once (e.g. a `/8` into `/27`, or an IPv6 `/32` into `/64`): choose a new CIDR closer to the one of the subnet.
- **Supernetting** needs two IPv4 or two IPv6 subnets, they can't be mixed.
- The IP address of the input is reduced to the network address of the subnet (e.g. `10.0.0.10/24` is calculated as `10.0.0.0/24`).
