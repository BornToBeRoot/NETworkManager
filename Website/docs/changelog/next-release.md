---
sidebar_position: 0
description: "Changelog for the next NETworkManager release — upcoming features, improvements, and bug fixes."
keywords:  [NETworkManager, changelog, release notes, next release, upcoming features, bug fixes]
---

# Next Release

Version: **Next release** <br />
Release date: **xx.xx.2026**

| File | `SHA256` |
| ---- | -------- |

**System requirements**

- Windows 10 / Server x64/ARM64 (22H2 or later)
- [.NET Desktop Runtime 10.0 (LTS) - x64/ARM64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0/runtime)

## Breaking Changes

**Dashboard**

- A custom public IP address API must return the IP address as plain text or as JSON (e.g. `{"ip":"xx.xx.xx.xx"}`). An address inside other text or an HTML page (e.g. `checkip.dyndns.org`) is no longer used, so the page of a captive portal can't be shown as the public IP address. See the [examples](../application/dashboard.md#use-custom-ipv4-address-api). [#3734](https://github.com/BornToBeRoot/NETworkManager/pull/3734)

## What's new?

**Appearance**

- The main window, the windows of dragged-out tabs, the status window and the notifications can be made transparent (1 - 30 %), e.g. to see another window behind them. See [Transparency](../settings/appearance.md#transparency). [#3760](https://github.com/BornToBeRoot/NETworkManager/pull/3760)

**mDNS Discovery**

- New tool to browse the services on the local network (e.g. printers, scanners, web servers, media devices), with hostnames, ports, IP addresses and TXT records, service type profiles, filter, copy and export. Run command `mdns` / `dnssd` (e.g. `mdns printers 30`). Thanks to [@MovGP0](https://github.com/MovGP0) [#3719](https://github.com/BornToBeRoot/NETworkManager/pull/3719)

**Ping Monitor**

- New protocol **TCP** (TCP ping): a host is checked with a connection to one port (e.g. `443` or the port profile `HTTPS`), e.g. if it blocks ICMP. See [Protocol and port](../application/ping-monitor.md#protocol-and-port). [#3756](https://github.com/BornToBeRoot/NETworkManager/pull/3756)
- Protocol and port can be set in profiles, groups (independently: the port of the **TCP options** is also used if the input is TCP) and the run command (e.g. `ping 10.0.0.1 443`); port profiles and the timeout / wait time per protocol are in **Settings > Ping Monitor**. [#3756](https://github.com/BornToBeRoot/NETworkManager/pull/3756) [#3770](https://github.com/BornToBeRoot/NETworkManager/pull/3770)
- New protocol **HTTP(S)**: a URL (e.g. `https://borntoberoot.net/health`) is checked with a web request, with success status codes, redirects, certificate errors and an optional content check (e.g. to notice a maintenance page) in the settings, profiles and groups. In the run command with a URL or a protocol (`ping proxmox-01 https 8006`; `http` / `https` are the protocol there, not the port profiles - use `ping 10.0.0.1 443` or `ping 10.0.0.1 tcp https` for TCP), see [Protocol and port](../application/ping-monitor.md#protocol-and-port). [#3770](https://github.com/BornToBeRoot/NETworkManager/pull/3770) [#2566](https://github.com/BornToBeRoot/NETworkManager/issues/2566)

**Network Interface**

- Profiles can be bound to a network interface (**Bind to network interface**): selecting the profile also selects the interface. [#146](https://github.com/BornToBeRoot/NETworkManager/issues/146)

**Dashboard**

- New **WiFi** widget: network, access point, signal strength with a chart of the last 60 seconds, channel and link speed, updated live without a scan. See [WiFi](../application/dashboard.md#wifi). [#3750](https://github.com/BornToBeRoot/NETworkManager/pull/3750)
- New **Latency** widget (opt-in): pings the gateway and up to five targets (default `1.1.1.1`, `8.8.8.8`) with a live chart of the last 60 seconds. See [Latency](../application/dashboard.md#latency). [#3746](https://github.com/BornToBeRoot/NETworkManager/pull/3746) [#3750](https://github.com/BornToBeRoot/NETworkManager/pull/3750)
- Widgets can be hidden in **Settings > Dashboard**; a hidden widget doesn't check anything. [#3734](https://github.com/BornToBeRoot/NETworkManager/pull/3734)

**Traceroute**

- New **Continuous** mode: monitors every hop of the route until it is stopped, with packet loss, round-trip times, jitter and a chart per hop; loss caused by ICMP rate limiting of a router is shown apart from real loss. The mode can be set in profiles, groups and the run command (`trace 1.1.1.1 continuous`). See [Modes](../application/traceroute.md#modes). [#3774](https://github.com/BornToBeRoot/NETworkManager/pull/3774)
- **Trace** mode probes the hops in parallel (without sending all pings at once) and shows each hop as soon as its pings are back; hostname and location follow, so a slow DNS server or `ip-api.com` no longer slows the trace. [#3774](https://github.com/BornToBeRoot/NETworkManager/pull/3774)
- Redesigned hop list: rows with location, ISP and AS number, details (IP geolocation, addresses), sorting by a click on a column header, selection by dragging, `Ctrl+C` and the selected hops highlighted on the map. See [Hop list](../application/traceroute.md#hop-list). [#3774](https://github.com/BornToBeRoot/NETworkManager/pull/3774)

## Improvements

- The position and size of the main window are saved in the settings file, so they are kept with the portable version and a custom settings location (after the update the window opens centered once). If its title bar isn't on a screen any more (e.g. a monitor was removed), the window opens centered with the default size. [#1623](https://github.com/BornToBeRoot/NETworkManager/issues/1623)
- Slightly thinner scroll bars. On Windows 11, hovering the maximize button shows the snap layouts.
- Long status messages (e.g. one error per host or DNS server) show the first 5 lines and a **Show x more** link instead of pushing the results out of the view. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- A URL pasted or dropped into a host input (tools, connect dialogs, profiles, hosts file entries) is converted to its host, e.g. `https://borntoberoot.net/docs` → `borntoberoot.net`. The run command does the same for commands that take a host (e.g. `trace https://borntoberoot.net/docs`). [#3759](https://github.com/BornToBeRoot/NETworkManager/pull/3759)
- Chevrons of collapsible sections and rows point right when collapsed and down when expanded (before: up / down). [#3774](https://github.com/BornToBeRoot/NETworkManager/pull/3774)
- `Shift` + double-click, `Shift+Enter` or `Shift` + click on the run item of the context menu (e.g. **Scan**) fills in a profile without starting it, so its options can be changed first. See [Run a profile](../groups-and-profiles.md#run-a-profile) [#3791](https://github.com/BornToBeRoot/NETworkManager/pull/3791)

**Network Interface**

- **Add profile...** saves the shown configuration as a profile, **Reset** shows the current configuration of the adapter again, and a double-click on a profile fills in its values again. [#3728](https://github.com/BornToBeRoot/NETworkManager/pull/3728)
- Run command `networkinterface @profile` fills in the values of a profile. The tooltip of a profile shows its network interface and IP configuration. [#3728](https://github.com/BornToBeRoot/NETworkManager/pull/3728)
- **Refresh** button when no network adapter was found, like in **WiFi**. [2f8a5d5](https://github.com/BornToBeRoot/NETworkManager/commit/2f8a5d597e2c06205e4f214867c759891537fe0a)
- New design like the other tools: the adapter is selected in one row at the top of each tab, the information is grouped in sections (IPv4, IPv6, DNS) with the IP addresses opening in other tools via the context menu, **Export...** is in the actions menu of the **Details** header, and the bandwidth shows download and upload as cards above the chart. [#3788](https://github.com/BornToBeRoot/NETworkManager/pull/3788)

**WiFi**

- The counters are shown next to the result header (on a second line only if the window is too narrow), so the list gets more room; **Automatically update every** is now **Update every**. [#3774](https://github.com/BornToBeRoot/NETworkManager/pull/3774)
- The list uses the calmer design of the Traceroute (no grid lines, a line below each row). [#3774](https://github.com/BornToBeRoot/NETworkManager/pull/3774)
- **Signal strength** with a status dot, like the WiFi widget, and a new column **Link speed** (also in the export). See [Columns](../application/wifi.md#columns). [#3750](https://github.com/BornToBeRoot/NETworkManager/pull/3750)
- **Network connections...** button when no WiFi adapter was found. [daa27ab](https://github.com/BornToBeRoot/NETworkManager/commit/daa27ab438be4680ceb5b264b4a53d6e8ab4570b)
- The adapter is selected in one row at the top, like in the **Network Interface**, also on the **Channels** tab, so it can be changed there; the channel charts are shown in cards. [#3788](https://github.com/BornToBeRoot/NETworkManager/pull/3788)
- **⋮** menu right of the search box with **Export...** for the whole list (before only in the context menu of a row). [#3788](https://github.com/BornToBeRoot/NETworkManager/pull/3788)

**LLDP / CDP Capture**

- Renamed from "Discovery Protocol". The run command is now `lldpcdpcapture` (aliases `lldp`, `cdp`); the selected protocol and duration are reset to the defaults. [#3721](https://github.com/BornToBeRoot/NETworkManager/issues/3721)

**Dashboard**

- The network connection is checked faster and, when you switch back to the dashboard, only if the last check is at least 60 seconds old. [#3734](https://github.com/BornToBeRoot/NETworkManager/pull/3734)
- The network connection is checked more precisely (ping of the gateway and the public IP address, connectivity reported by Windows): a captive portal, blocked ICMP or a missing IPv6 connection is a warning instead of failed. The ping of the public IP address can be disabled. [#3734](https://github.com/BornToBeRoot/NETworkManager/pull/3734) [#3746](https://github.com/BornToBeRoot/NETworkManager/pull/3746)
- The speed test measures like the official [cloudflare/speedtest](https://github.com/cloudflare/speedtest) library, so the result is comparable with [speed.cloudflare.com](https://speed.cloudflare.com/). A canceled or failed test keeps the measured values. [#3740](https://github.com/BornToBeRoot/NETworkManager/pull/3740)
- All widgets show the time of the last check and have a **Copy all** button; IP addresses and other values open in other tools via the context menu. [#3734](https://github.com/BornToBeRoot/NETworkManager/pull/3734) [#3740](https://github.com/BornToBeRoot/NETworkManager/pull/3740) [#3741](https://github.com/BornToBeRoot/NETworkManager/pull/3741)
- The IP geolocation and DNS resolver widgets show an **Enable** button while their check is disabled and when ip-api.com can be requested again after its rate limit. [#3741](https://github.com/BornToBeRoot/NETworkManager/pull/3741)
- **Settings > Dashboard** is grouped by widget, and the privacy help texts say what is sent to which service. [#3741](https://github.com/BornToBeRoot/NETworkManager/pull/3741) [#3746](https://github.com/BornToBeRoot/NETworkManager/pull/3746)

**Status window and notifications**

- The countdown moves smoothly, and the status window no longer grows and moves after it opened. [#3734](https://github.com/BornToBeRoot/NETworkManager/pull/3734)

**IP Scanner**

- The counters are shown next to the result header (on a second line only if the window is too narrow), so the list gets more room; **Automatically scan every** is now **Scan every**. [#3774](https://github.com/BornToBeRoot/NETworkManager/pull/3774)
- The list uses the calmer design of the Traceroute (no grid lines, a line below each row); **Expand all** / **Collapse all** in the context menu show or hide the details of all hosts, and **Expand host view** now applies to new hosts. [#3774](https://github.com/BornToBeRoot/NETworkManager/pull/3774)
- The context menu opens a host in all other tools with **Open in** (e.g. IP Geolocation, SNMP); **DNS Lookup** and **RDAP** use the IP address or the hostname. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- **⋮** menu right of the search box with **Expand all** / **Collapse all** and **Export...** for the whole list (before only in the context menu of a row). [#3788](https://github.com/BornToBeRoot/NETworkManager/pull/3788)

**Ping Monitor**

- The counters are shown next to the result header (on a second line only if the window is too narrow), so the list gets more room; a click on a counter (e.g. **● 1 Down**) shows / hides the hosts with this status (replaces the **Up** / **Down** / **Paused** checkboxes). [#3774](https://github.com/BornToBeRoot/NETworkManager/pull/3774)
- New header **Monitored hosts**: show only the hosts that are up / down / paused, search, actions for the shown hosts, and a summary (`12 Hosts · ● 10 Up · ● 1 Down · ● 1 Paused`), also in every group header. See [Monitored hosts](../application/ping-monitor.md#monitored-hosts). [#3753](https://github.com/BornToBeRoot/NETworkManager/pull/3753)
- Status changes of several hosts within one second (e.g. an uplink outage) are shown as one notification. See [Notifications](../application/ping-monitor.md#notifications). [#3753](https://github.com/BornToBeRoot/NETworkManager/pull/3753)
- New context menu actions: **Pause** / **Resume**, **Close** and **Open in** to open the host in all other tools (e.g. Port Scanner, Remote Desktop, IP Geolocation, SNMP). The group actions also open with a right-click on the group header. See [Context menu](../application/ping-monitor.md#context-menu). [#3753](https://github.com/BornToBeRoot/NETworkManager/pull/3753) [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- The tooltip of the counters and **Copy** show the minimum / average / maximum round-trip time and the jitter. [#3753](https://github.com/BornToBeRoot/NETworkManager/pull/3753)
- A host that is already monitored in the same group is not added again. [#3753](https://github.com/BornToBeRoot/NETworkManager/pull/3753)
- A host selected from the history gets the protocol and port it was last added with. [#3756](https://github.com/BornToBeRoot/NETworkManager/pull/3756)
- The host and IP address (or URL) of a host are shown in a monospace font, the latency in the normal text color (like the other tools). [#3774](https://github.com/BornToBeRoot/NETworkManager/pull/3774)
- **⋮** button on each host (between **Pause** / **Resume** and **Close**) opens **Open in**, **Copy** and **Export...** of the host. **Export...** is disabled until the host has pings. [#3788](https://github.com/BornToBeRoot/NETworkManager/pull/3788)

**Port Scanner**

- The counters are shown next to the result header (on a second line only if the window is too narrow), so the list gets more room; **Automatically scan every** is now **Scan every**. [#3774](https://github.com/BornToBeRoot/NETworkManager/pull/3774)
- The list uses the calmer design of the Traceroute: each host is a section with its ports below, without repeating the IP address and hostname in every row; a column sorts the ports of each host. [#3774](https://github.com/BornToBeRoot/NETworkManager/pull/3774)
- The context menu opens a host in all other tools with **Open in** (e.g. IP Geolocation, SNMP); **DNS Lookup** and **RDAP** use the IP address or the hostname. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- A new tab starts with the last scanned ports, and a host selected from the history gets the ports it was last scanned with. See [Ports](../application/port-scanner.md#ports). [#3756](https://github.com/BornToBeRoot/NETworkManager/pull/3756)
- **⋮** menu right of the search box with **Export...** for the whole list (before only in the context menu of a row). [#3788](https://github.com/BornToBeRoot/NETworkManager/pull/3788)

**Traceroute**

- The context menu opens a hop in all other tools with **Open in** (e.g. IP Geolocation, SNMP); **DNS Lookup** and **RDAP** use the IP address or the hostname. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- New setting **Don't fragment** (enabled by default, like before): disabled, a buffer larger than the MTU of a link is fragmented instead of ending the trace with "Packet too big" (IPv4 only). See [Don't fragment](../application/traceroute.md#dont-fragment) [#3771](https://github.com/BornToBeRoot/NETworkManager/pull/3771)
- The **⋮** menu next to **Route** is always shown, like in the other tools; **Export...** is disabled while there are no hops. [#3788](https://github.com/BornToBeRoot/NETworkManager/pull/3788)

**Whois**

- A subdomain (e.g. `www.borntoberoot.net`) is queried as its registered domain (`borntoberoot.net`), like in RDAP, since Whois servers only know registered domains. [#3759](https://github.com/BornToBeRoot/NETworkManager/pull/3759)

**DNS Lookup**

- A running lookup can be canceled (**Cancel** or `Esc`), and many hosts are queried in parallel without blocking the application. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- Removed the setting **Use cache**: it had no effect, every lookup asks the DNS server. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- New installations look up `A` records by default instead of `ANY`, which many DNS servers no longer answer with all records (RFC 8482). [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- Results of a DNS server that doesn't answer the query for its own name (e.g. an authoritative name server) are shown up to 6 seconds earlier. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- The results are grouped by DNS server and host in the list design of the other tools, with the number of records and errors, a search and copy of several records, the DNS server or the host. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- A host selected from the history gets the DNS server and type it was last looked up with. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- New record types `DS`, `NAPTR`, `SSHFP` and `TLSA` (also in profiles and the run command). [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- Groups can set the type for their profiles with hostnames, like the DNS server (profiles with IP addresses keep `PTR`). See [Group](../application/dns-lookup.md#type-1). [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- The host a record points to (e.g. the address of an `A` record, the mail server of an `MX` record) can be opened in other tools with **Open in** in the context menu. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- Every query shows its status, response code and response time, and each DNS server shows how many queries it answered with the average and maximum response time; errors (e.g. `NXDOMAIN`, timeouts) are shown in the list instead of below the input. The export has the new columns `Query`, `Status`, `ResponseCode` and `ResponseTime`. See [DNS Lookup](../application/dns-lookup.md) [#3738](https://github.com/BornToBeRoot/NETworkManager/issues/3738) [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- **⋮** menu right of the search box with **Export...** for the whole list (before only in the context menu of a row). [#3788](https://github.com/BornToBeRoot/NETworkManager/pull/3788)
- The lookup can be repeated automatically (**Query every**, from 15 seconds) and shows the records that are new or gone since the previous lookup (e.g. to wait until a changed DNS record is propagated), optionally with a notification. See [Repeat the lookup](../application/dns-lookup.md#repeat-the-lookup) [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)

**RDAP**

- The timeout is set in seconds instead of milliseconds (default `10`); an existing value is converted. [#3790](https://github.com/BornToBeRoot/NETworkManager/pull/3790)

**SNMP**

- The timeout is set in seconds instead of milliseconds (default `60`); an existing value is converted. [#3790](https://github.com/BornToBeRoot/NETworkManager/pull/3790)

**Wake on LAN**

- A double-click on a profile (or `Enter`) sends the magic packet, like **Wake up** in the context menu. [#3791](https://github.com/BornToBeRoot/NETworkManager/pull/3791)

## Bug Fixes

**General**

- Fixed the cursor being placed at the start of the pre-filled text in dialogs (e.g. Hosts File Editor, Firewall, export, profile import) instead of after it. [21ce40c](https://github.com/BornToBeRoot/NETworkManager/commit/21ce40c0dcf9873d3977422cabb776c5f273b2b4)
- Fixed the last column of several lists not filling the width (e.g. profiles, DNS / SNTP servers, Hosts File Editor). [#3719](https://github.com/BornToBeRoot/NETworkManager/pull/3719)
- Fixed names with a leading / trailing space not being detected as duplicates (port profiles, DNS / SNTP servers). [#3719](https://github.com/BornToBeRoot/NETworkManager/pull/3719)
- Fixed the first profile being selected after a profile was edited, instead of the edited profile. [#3728](https://github.com/BornToBeRoot/NETworkManager/pull/3728)

**Tabs**

- Fixed several problems when dragging tabs, e.g. a tab and its session being lost, a crash, wrong drop positions with display scaling, and embedded windows covering the drop zones. [#3717](https://github.com/BornToBeRoot/NETworkManager/pull/3717)
- The tab headers show the focus ring of the application, and the tabs no longer slide while dragging if animations are disabled. [#3717](https://github.com/BornToBeRoot/NETworkManager/pull/3717)

**Network Interface**

- Fixed the values of a profile being passed to `netsh` without checking them again: a manipulated profile file could run other commands with elevated rights. [#3728](https://github.com/BornToBeRoot/NETworkManager/pull/3728)
- Fixed **Apply** failing for values with spaces, a CIDR without a slash (e.g. `24`) and a static IP address without a gateway. [#3728](https://github.com/BornToBeRoot/NETworkManager/pull/3728)
- Fixed the configuration getting stuck or another adapter being changed when the selected adapter was removed (e.g. USB or VPN). The adapter is selected again when it is back, also after a restart. [#3728](https://github.com/BornToBeRoot/NETworkManager/pull/3728)
- Fixed the values on the **Configure** tab being replaced (e.g. after switching tools or a network change) and the **Bandwidth** chart stopping or restarting. Only selecting a profile fills in its values. [#3728](https://github.com/BornToBeRoot/NETworkManager/pull/3728)
- Fixed the **Information** tab showing an old configuration after a change or an error, **DNS autoconfiguration** showing **Yes** for static DNS servers, and several DNS options of the **Configure** tab and the profile dialog. [#3728](https://github.com/BornToBeRoot/NETworkManager/pull/3728)
- Fixed "No enabled network adapters found" being shown while loading. [ee1693f](https://github.com/BornToBeRoot/NETworkManager/commit/ee1693fd3a0ab09ce35d06b49d89ae48b08be249)

**Dashboard**

- Fixed the network connection check getting stuck, not running after a network change or a changed setting, not finding the gateway of a VPN (e.g. IKEv2 / SSTP), and showing the IP address of a captive portal or the previous network as the public IP address. [#3734](https://github.com/BornToBeRoot/NETworkManager/pull/3734) [#3741](https://github.com/BornToBeRoot/NETworkManager/pull/3741)
- Fixed the speed test running endlessly after the connection was lost, ending after a single failed request or without ISP information, jumping download values, and `Enter` / `Esc` starting / stopping it. [#3740](https://github.com/BornToBeRoot/NETworkManager/pull/3740) [#3741](https://github.com/BornToBeRoot/NETworkManager/pull/3741)
- Fixed the IP geolocation and DNS resolver widgets showing old or empty values (e.g. after a network change or enabling the check), no or English error messages, and a refresh button that stayed disabled. [#3741](https://github.com/BornToBeRoot/NETworkManager/pull/3741)

**IP Geolocation**

- Fixed the tab getting stuck after an error or the rate limit. [#3741](https://github.com/BornToBeRoot/NETworkManager/pull/3741)
- Fixed requests to ip-api.com waiting up to 100 seconds (now 10 seconds), a wrong rate limit time, errors behind a proxy, empty answers shown as results, and English error texts. [#3741](https://github.com/BornToBeRoot/NETworkManager/pull/3741)
- Fixed the offset being shown as `-/-` for UTC+0, and IP addresses without a geolocation (e.g. private ones) shown as an empty result instead of the reason. [#3741](https://github.com/BornToBeRoot/NETworkManager/pull/3741)
- Fixed a tab without title when the tool was opened with an empty host, e.g. from a profile. [#3771](https://github.com/BornToBeRoot/NETworkManager/pull/3771)

**Status window**

- The status window opens once the network has settled after a change, doesn't take the keyboard focus and stays open when clicked. [#3734](https://github.com/BornToBeRoot/NETworkManager/pull/3734)
- Fixed the status window closing itself or hiding right after it opened, and being cut off on small screens. [#3734](https://github.com/BornToBeRoot/NETworkManager/pull/3734)

**Ping Monitor**

- Fixed a port profile of a shared profile file being lost when a profile or group was edited on a computer that doesn't have it. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- Hosts are pinged asynchronously: many hosts are added quickly, the application stays responsive and **Pause** reacts immediately. [#3753](https://github.com/BornToBeRoot/NETworkManager/pull/3753)
- Fixed a host stopping for good after three errors (e.g. a disabled adapter or VPN): it is counted as lost and pinged again until it replies. [#3753](https://github.com/BornToBeRoot/NETworkManager/pull/3753)
- Fixed the history of a host growing without limit: it is kept for [History (hours)](../application/ping-monitor.md#history-hours) (default 12). [#3753](https://github.com/BornToBeRoot/NETworkManager/pull/3753)
- Fixed the application freezing when many hosts were added: more than 256 hosts need a confirmation, more than 4,096 are refused. [#3753](https://github.com/BornToBeRoot/NETworkManager/pull/3753)
- A new host is shown as pending until its status is known, instead of down. A lost ping shows `-/-` instead of `0 ms`. [#3753](https://github.com/BornToBeRoot/NETworkManager/pull/3753)
- A typed hostname is kept instead of being replaced by its DNS name (PTR). [#3753](https://github.com/BornToBeRoot/NETworkManager/pull/3753)

**Port Scanner**

- Fixed a port profile of a shared profile file being lost when a profile or group was edited on a computer that doesn't have it. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)

**Traceroute**

- Fixed requests to ip-api.com waiting up to 100 seconds (now 10 seconds), a wrong rate limit time, errors behind a proxy and English error texts (once per hop). [#3741](https://github.com/BornToBeRoot/NETworkManager/pull/3741)
- Fixed a tab without title when the tool was opened with an empty host, e.g. from a profile. [#3771](https://github.com/BornToBeRoot/NETworkManager/pull/3771)
- Fixed the application closing when a hop without reply was opened in another tool or looked up via DNS, and wrong values copied for the region, hosting, proxy and mobile. Copy items without a value (e.g. a timed out hop) are disabled, hops without geolocation no longer show "No" for hosting, proxy and mobile. [#3771](https://github.com/BornToBeRoot/NETworkManager/pull/3771)
- The map draws the known path with solid arrows and gaps (hops without geolocation) with dashed gray ones, new hops fade in, and IP address and hostname are shown in the mono font; the setting **Check IP geolocation** explains which data is sent to ip-api.com. [#3771](https://github.com/BornToBeRoot/NETworkManager/pull/3771)
- Fixed the **Trace** button staying disabled after **Cancel**, **Cancel** taking up to several seconds, and a single failed ping ending the trace; the reason of an error is shown. [#3771](https://github.com/BornToBeRoot/NETworkManager/pull/3771)
- A "destination unreachable" or "packet too big" answer ends the trace at this hop with the reason (like `tracert`) instead of continuing to the maximum number of hops, and hops no longer wait for ip-api.com after it failed once. [#3771](https://github.com/BornToBeRoot/NETworkManager/pull/3771)

**DNS Lookup**

- Fixed a tab without title when the tool was opened with an empty host, e.g. from a profile. [#3771](https://github.com/BornToBeRoot/NETworkManager/pull/3771)
- Fixed a DNS server of a shared profile file being lost when a profile or group was edited on a computer that doesn't have it. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- Fixed records of some types (e.g. `HTTPS`, `HINFO`, `RRSIG`) being dropped without a message, so a lookup could end with an empty result; they are shown with their data now, in the order of the answer. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- Fixed the lookup getting stuck (no **Query** button, read-only input) after an unexpected error, e.g. when the DNS servers of Windows couldn't be read; the error is shown. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- Fixed records and errors of a lookup appearing in the next lookup when it was started right away. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- Fixed a hostname opened from another tool or the run command (e.g. `dns borntoberoot.net`) not being looked up when `PTR` was the last used type; it is looked up with `A`. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- Fixed an empty entry in the host input (e.g. a trailing `;`) being looked up as the root zone `.`. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- The DNS server and the type can no longer be changed while a lookup runs, like the host. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- Fixed the DNS server input becoming invalid (no **Query** button) after the selected DNS server was renamed or deleted in the settings; open tabs, new tabs and the history follow a rename, a deleted DNS server is removed from them. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- Fixed an error when **Edit** (`F2`) or **Delete** (`Del`) was used without a selected DNS server in the settings; the delete confirmation names the DNS server. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- Errors are shown in the language of the application with the response code of the DNS server (e.g. `NXDOMAIN`, `SERVFAIL`) instead of English messages of the DNS library. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- Fixed the results being shown in a different order with every lookup: DNS servers and hosts are shown in the order of the input, records in the order of the answer, and sorting a column only sorts the records of each host. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- Fixed `TXT` records that are split into several strings (e.g. DKIM keys) being shown with `, ` in between, the same DNS server being queried twice (e.g. `dns.google; 8.8.8.8`), and a lookup with the DNS servers of Windows ending without a message when none is configured. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)
- `SOA` records are shown with the serial and the timers (like a zone file), so a changed serial is shown as a change. [#3786](https://github.com/BornToBeRoot/NETworkManager/pull/3786)

**RDAP**

- Fixed a tab without title when the tool was opened with an empty host, e.g. from a profile. [#3771](https://github.com/BornToBeRoot/NETworkManager/pull/3771)

**SNMP**

- Fixed a tab without title when the tool was opened with an empty host, e.g. from a profile. [#3771](https://github.com/BornToBeRoot/NETworkManager/pull/3771)

**Whois**

- Fixed a tab without title when the tool was opened with an empty host, e.g. from a profile. [#3771](https://github.com/BornToBeRoot/NETworkManager/pull/3771)

**About**

- Fixed the license of ControlzEx (it showed the one of Dragablz) and updated the license of MahApps.Metro. [#3717](https://github.com/BornToBeRoot/NETworkManager/pull/3717)

## Dependencies, Refactoring & Documentation

- Code cleanup & refactoring
- MahApps.Metro 3.0 (UI library). MahApps.Metro.SimpleChildWindow is no longer needed, the dialogs are part of MahApps.Metro now. Custom themes in the format of MahApps.Metro 2 still work.
- The libraries of the application are merged into `NETworkManager.Core` (logic) and `NETworkManager.UI` (controls, converters, validators, themes): fewer files in the `lib` folder.
- Dragablz (tab control) is now part of the repository (`Source/3rdparty/Dragablz`, stripped to the code we use) instead of a git submodule. Existing clones: see the [README](https://github.com/BornToBeRoot/NETworkManager/tree/main/Source/3rdparty/Dragablz#existing-clones-with-the-old-submodule) of the folder. [#3717](https://github.com/BornToBeRoot/NETworkManager/pull/3717)
- Language files updated via [#transifex](https://github.com/BornToBeRoot/NETworkManager/pulls?q=author%3Aapp%2Ftransifex-integration)
- Dependencies updated via [#dependabot](https://github.com/BornToBeRoot/NETworkManager/pulls?q=author%3Aapp%2Fdependabot)
