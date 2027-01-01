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

- Settings of versions older than `2026.12.18.0` can't be upgraded any more: at the start you can reset them (a backup is kept) or close the application without changing them. To keep them, update to `2026.12.18.0` first and start it once. If the setup of a newer version is already installed (the setup can't downgrade), start the [archive version of 2026.12.18.0](https://github.com/BornToBeRoot/NETworkManager/releases/tag/2026.12.18.0) once instead, it uses the same settings. Settings in the old `XML` format (before `2026.2.22.0`) are no longer converted. [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)

**SNTP Lookup**

- The endpoint of IPv6 servers has brackets (`[2001:db8::1]:123`), also `IPEndPoint` in the export. [#3818](https://github.com/BornToBeRoot/NETworkManager/pull/3818)

**Subnet Calculator**

- **Wide Subnet** is now named **Supernetting**. The input history is kept, the names in the settings changed from `SubnetCalculator_WideSubnet_*` to `SubnetCalculator_Supernetting_*`. [#3849](https://github.com/BornToBeRoot/NETworkManager/pull/3849)

**Terminal** (previously **PowerShell**)

- **PowerShell** is now named **Terminal**. Settings, profiles and groups are converted automatically, but previous versions can't read the converted settings and lose the PowerShell options of the profiles: update all devices that share settings or profile files. The names in the files changed from `PowerShell_*` to `Terminal_*` (and `Appearance_PowerShellModifyGlobalProfile` to `Appearance_TerminalModifyGlobalProfile`), `Terminal_Consoles` replaces `PowerShell_ApplicationFilePath`. [#1360](https://github.com/BornToBeRoot/NETworkManager/issues/1360) [#3840](https://github.com/BornToBeRoot/NETworkManager/pull/3840)
- Quotes in a command no longer have to be escaped: change commands with `\"` to `"`. [#1360](https://github.com/BornToBeRoot/NETworkManager/issues/1360) [#3840](https://github.com/BornToBeRoot/NETworkManager/pull/3840)

## What's new?

- New languages: Danish (`da-DK`), Finnish (`fi-FI`), Greek (`el-GR`), Indonesian (`id-ID`), Norwegian (`nb-NO`), Portuguese (Portugal) (`pt-PT`), Romanian (`ro-RO`), Slovak (`sk-SK`), Swedish (`sv-SE`), Turkish (`tr-TR`) and Vietnamese (`vi-VN`). [ba4cdd2](https://github.com/BornToBeRoot/NETworkManager/commit/ba4cdd29bae41306af667e55e242e2f25099bfd0)

**Settings**

- The backups of the settings are listed in the settings, where you can create a backup, restore one or delete them. See [Backups](../settings/settings.md#backups). [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)

**SNTP Lookup**

- Servers can be entered directly (e.g. `10.0.0.1` or `Cloudflare; ntp.example.com:1123`), with a history, also in the run command (`sntp 10.0.0.1`), which suggests the SNTP server profiles. See [SNTP Lookup](../application/sntp-lookup.md). [#3818](https://github.com/BornToBeRoot/NETworkManager/pull/3818)
- `[Windows NTP]` queries the time source of Windows (the configured NTP servers or a domain controller). [#3818](https://github.com/BornToBeRoot/NETworkManager/pull/3818)
- New setting to show the times in local time instead of UTC. See [Show times in local time](../application/sntp-lookup.md#show-times-in-local-time-instead-of-utc). [#3818](https://github.com/BornToBeRoot/NETworkManager/pull/3818)

**Terminal** (previously **PowerShell**)

- Several consoles can be used: PowerShell, Windows PowerShell, Command Prompt and WSL. The installed ones are added automatically, others (e.g. a specific WSL distribution) in the settings, where you can also set the default. Select a console in the connect dialog, a profile or a group. See [Consoles](../application/terminal.md#consoles). [#1360](https://github.com/BornToBeRoot/NETworkManager/issues/1360) [#3840](https://github.com/BornToBeRoot/NETworkManager/pull/3840)
- Run command: `terminal wsl` starts a local console, `ps server-01 "Windows PowerShell"` connects with another PowerShell. See [Run command](../application/terminal.md#run-command). [#1360](https://github.com/BornToBeRoot/NETworkManager/issues/1360) [#3840](https://github.com/BornToBeRoot/NETworkManager/pull/3840)

**Wake on LAN**

- The broadcast address can be set for a group and is used by its profiles. Existing profiles keep their own. See [Group](../application/wake-on-lan.md#group). [#3833](https://github.com/BornToBeRoot/NETworkManager/pull/3833)

**Whois**

- New settings page with the timeout of a query (10 seconds by default). See [Timeout](../application/whois.md#timeout-s). [#3832](https://github.com/BornToBeRoot/NETworkManager/pull/3832)

## Improvements

- The position and size of the main window are saved per device in the local settings (`%LocalAppData%\NETworkManager`), also with the portable version or settings shared between devices (after the update the window opens centered once and the old `user.config` file of the window position is deleted). If its title bar isn't on a screen any more (e.g. a monitor was removed), the window opens centered with the default size. [#1623](https://github.com/BornToBeRoot/NETworkManager/issues/1623) [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)
- Slightly thinner scroll bars. On Windows 11, hovering the maximize button shows the snap layouts.
- "Update available!" and "Restart required" in the title bar are now labels with an icon and a short text (only the icon if the window is narrow). The tooltip of the update shows the new version.

**Setup**

- The desktop shortcut can be disabled with `DESKTOPSHORTCUT=0` (e.g. for a silent installation), also for later updates. See [Silent install](https://borntoberoot.net/NETworkManager/download#silent-install). [#3829](https://github.com/BornToBeRoot/NETworkManager/pull/3829)

**Firewall**

- New design of the list, the details of a rule stay open when the list is reloaded. **Expand all**, **Collapse all** and **Export...** are available in the actions menu (⋮) above the list. [#3825](https://github.com/BornToBeRoot/NETworkManager/pull/3825)
- After a change, the next action is possible right away and all selected rules stay selected. **Copy** works for several rules. [#3825](https://github.com/BornToBeRoot/NETworkManager/pull/3825)

**Hosts File Editor**

- New design of the list. **Export...** is also available in the actions menu (⋮) above the list. [#3824](https://github.com/BornToBeRoot/NETworkManager/pull/3824)
- **Open in** opens an entry in another tool, and **Copy** works for several entries. [#3824](https://github.com/BornToBeRoot/NETworkManager/pull/3824)
- The entry stays selected after a change, and the next change is possible right away. [#3824](https://github.com/BornToBeRoot/NETworkManager/pull/3824)

**IP Scanner**

- **Add profile...** also fills in the broadcast address for Wake on LAN. [#3833](https://github.com/BornToBeRoot/NETworkManager/pull/3833)

**LLDP / CDP Capture**

- New design: all neighbors are shown in a list, and **Open in** opens the IP address of a device in another tool. [#3844](https://github.com/BornToBeRoot/NETworkManager/pull/3844)
- A running capture can be stopped (`Esc`), the information received so far is shown. See [Capture](../application/lldp-cdp-capture.md#capture). [#3844](https://github.com/BornToBeRoot/NETworkManager/pull/3844)

**Neighbor Table**

- **Wake on LAN** in the context menu. [#3833](https://github.com/BornToBeRoot/NETworkManager/pull/3833)

**mDNS Discovery**

- New design of the services and raw DNS records. **Expand all**, **Collapse all** and **Export...** are available in the actions menu (⋮) above the list. [#3827](https://github.com/BornToBeRoot/NETworkManager/pull/3827)
- **Open in** opens a service in another tool, e.g. a web server in the Web Console. **Copy** has the name as shown and the full name. [#3827](https://github.com/BornToBeRoot/NETworkManager/pull/3827)

**RDAP**

- New design of the result. Contacts also show their IDs, status, remarks, website and job title, and DNSSEC the key data. **Expand all**, **Collapse all** and **Export...** are available in the actions menu (⋮) above the result. [#3830](https://github.com/BornToBeRoot/NETworkManager/pull/3830)
- **Open in** opens a nameserver in another tool, and **Copy** works for several rows. [#3830](https://github.com/BornToBeRoot/NETworkManager/pull/3830)
- Canceling while the registrar is queried keeps the result of the registry. [#3830](https://github.com/BornToBeRoot/NETworkManager/pull/3830)
- The text export contains the query and the warnings, and errors are shown in the language of the application. [#3830](https://github.com/BornToBeRoot/NETworkManager/pull/3830)

**Remote Desktop**

- New design of the tab while connecting and after a disconnect: it shows the host, and connecting can be canceled. [#3839](https://github.com/BornToBeRoot/NETworkManager/pull/3839)
- **Connect external** uses the port of the profile, group or settings, and the connect dialog shows the default port. [#3839](https://github.com/BornToBeRoot/NETworkManager/pull/3839)

**SNTP Lookup**

- New design of the results with the number of answers and errors, **Open in** and **Copy** for several servers. [#3818](https://github.com/BornToBeRoot/NETworkManager/pull/3818)
- A running query can be canceled (`Esc`), and errors are shown in the language of the application. [#3818](https://github.com/BornToBeRoot/NETworkManager/pull/3818)

**Subnet Calculator**

- Several calculations can be open in tabs. Select the mode (**Calculator**, **Subnetting** or **Supernetting**) next to the input. The run command opens a new tab and shows the mode that follows from the input. See [Subnet Calculator](../application/subnet-calculator.md). [#3849](https://github.com/BornToBeRoot/NETworkManager/pull/3849)
- New design of the results, with the number of subnets in **Subnetting** and **Export...** in the actions menu (⋮), now also in **Calculator** and **Supernetting**. **Copy** works for several subnets. [#3849](https://github.com/BornToBeRoot/NETworkManager/pull/3849)
- **Supernetting** supports IPv6, also in the run command. See [Supernetting](../application/subnet-calculator.md#supernetting). [#3849](https://github.com/BornToBeRoot/NETworkManager/pull/3849)

**Terminal** (previously **PowerShell**)

- The tab shows the state of the session and why it ended or could not be started, with **Cancel** and **Reconnect**. **Disconnect** is available in the context menu of the tab. [#1360](https://github.com/BornToBeRoot/NETworkManager/issues/1360) [#3840](https://github.com/BornToBeRoot/NETworkManager/pull/3840)
- [Apply theme to consoles](../settings/appearance.md#apply-theme-to-consoles) also changes the colors of the Command Prompt and WSL. [#1360](https://github.com/BornToBeRoot/NETworkManager/issues/1360) [#3840](https://github.com/BornToBeRoot/NETworkManager/pull/3840)

**Wake on LAN**

- A MAC address picked from the history restores its broadcast address, and the message shows which computer the magic packet was sent to. [#3833](https://github.com/BornToBeRoot/NETworkManager/pull/3833)

**Whois**

- New design of the result, with the queried domain and the Whois server. **Export...** is available in the actions menu (⋮) above the result. [#3832](https://github.com/BornToBeRoot/NETworkManager/pull/3832)
- A running query can be canceled. `.de` domains also show the name servers and the date of the last change. If there is no Whois server for a domain or it can't be queried, the domain can be opened in RDAP. [#3832](https://github.com/BornToBeRoot/NETworkManager/pull/3832)

## Bug Fixes

- Confirmation dialogs show the question or warning icon instead of always the info icon.
- Dialogs are no longer opened several times by fast clicks or shortcuts (e.g. `F2`), and a double click on **Save** no longer adds an entry twice. [#3819](https://github.com/BornToBeRoot/NETworkManager/pull/3819)
- Closing a dragged-out tab window with an open dialog no longer blocks buttons in the main window (e.g. **Scan**). [#3819](https://github.com/BornToBeRoot/NETworkManager/pull/3819)
- Dialogs always focus the first input when opened (e.g. **Connect as...** of Remote Desktop, or PuTTY with a serial line), with the cursor after a pre-filled host. [#3820](https://github.com/BornToBeRoot/NETworkManager/pull/3820)
- Dialogs and the run command are no longer hidden behind an embedded window (e.g. Remote Desktop, PuTTY) when the tool is switched or a session is opened while they are open. [#3839](https://github.com/BornToBeRoot/NETworkManager/pull/3839)
- **Copy** in the context menu of a value (e.g. Subnet Calculator, IP Geolocation or the details in a list) works without selecting it first. [#3849](https://github.com/BornToBeRoot/NETworkManager/pull/3849)
- The profile panel expands to the width it was last resized to, also after it was collapsed by dragging the splitter.

**Setup**

- Files are no longer missing after an update (e.g. the IP Scanner didn't finish a scan until the installation was repaired). [#3829](https://github.com/BornToBeRoot/NETworkManager/pull/3829)
- A custom installation folder is kept on an update. Before, a silent update installed to `Program Files` and the system-wide policies (`config.json`) in the old folder were no longer applied. [#3829](https://github.com/BornToBeRoot/NETworkManager/pull/3829)
- The x64 and ARM64 setup of the same version replace each other instead of being installed twice, and a failed update restores the old version. The installed apps show the full version. [#3829](https://github.com/BornToBeRoot/NETworkManager/pull/3829)
- Opening NETworkManager from the start menu no longer starts a repair for other users of the computer. [#3829](https://github.com/BornToBeRoot/NETworkManager/pull/3829)
- NETworkManager keeps its taskbar icon after an update. If you pinned it before this update, unpin it and pin it again from the start menu. [#3846](https://github.com/BornToBeRoot/NETworkManager/pull/3846)
- NETworkManager saves and closes when a setup closes it, so later updates no longer need a restart of Windows. Close NETworkManager before you update to this version. [#3829](https://github.com/BornToBeRoot/NETworkManager/pull/3829)
- The Chocolatey package no longer uninstalls another product with a similar name, and stops with a clear message on 32-bit Windows or if version 2024.4.21.0 or older is still installed. [#3829](https://github.com/BornToBeRoot/NETworkManager/pull/3829)

**Settings**

- Resetting the settings (button or `--reset-settings`) creates a backup and keeps a custom location of the profiles and the maximum numbers of backups (settings and profiles). `--reset-settings` also works when the settings file is damaged or from an old version, and no longer resets the settings when NETworkManager is already running (the running instance wrote its settings back). [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)
- The settings are saved safely: a save that is interrupted (e.g. by a power failure) no longer resets them. A damaged settings file is restored from the newest backup (with a note) instead of being reset, and no longer replaces the oldest good backup. [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)
- A settings or profile file that can't be read or written (e.g. locked by another program, read-only or on a network share that isn't available) no longer crashes the application: at startup a message is shown and the settings are kept, the automatic save logs the error and still saves the other files. [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)
- Changing the location of the settings (or restoring the default location) copies the settings and their backups to the new location, unless it already contains settings (the confirmation shows which of the two happens). Before, the application restarted with default settings. [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)
- A location of the settings on a drive or network share that isn't available at startup no longer crashes the application: the next location is used until the next start (with a note). Selecting `%LocalAppData%\NETworkManager` as location no longer crashes the application at every start. The folder of the profiles can no longer be selected as location. [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)
- A local settings file (with a custom location of the settings) that can't be read no longer crashes the application and is no longer overwritten when it is locked: a note is shown that the default location is used. [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)
- An invalid location in the system-wide policies (which is ignored) no longer shows the location as managed by the administrator. [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)
- The backup created before an update also counts towards the maximum number of backups, so backups no longer pile up when daily backups are disabled. [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)
- Changing the interval of the background job shows "Restart required", since it only applies after a restart. [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)
- Until a language is selected, the display language of Windows is used (before, the regional format), also if only another region of the language is available (e.g. German for Austria or Spanish for Mexico). [#3817](https://github.com/BornToBeRoot/NETworkManager/pull/3817)
- Selecting another language no longer mixes both languages until the restart, and selecting the current language again removes "Restart required". [#3817](https://github.com/BornToBeRoot/NETworkManager/pull/3817)
- The selected language is still selected after a search. [#3817](https://github.com/BornToBeRoot/NETworkManager/pull/3817)
- The search in the settings finds the pages of the tools by their translated name. [#3817](https://github.com/BornToBeRoot/NETworkManager/pull/3817)
- The application no longer crashes at startup or after a restart if several instances are allowed and another one is still running. [#3817](https://github.com/BornToBeRoot/NETworkManager/pull/3817)

**Profiles**

- Deleting a profile file always deletes the file named in the confirmation, also if the confirmation was opened twice. [#3819](https://github.com/BornToBeRoot/NETworkManager/pull/3819)
- Profile files are saved safely: a save that is interrupted (e.g. by a power failure) no longer leaves a damaged profile file. [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)
- The rotation of the profile backups no longer deletes backups of another profile file whose name ends with the same name (e.g. `My_Default` and `Default`). [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)
- Changing the location of the profiles (or restoring the default location) copies the profile files to the new location, unless it already contains profile files (the confirmation shows which of the two happens). Before, the application restarted without profiles. The folder of the settings can no longer be selected as location (the settings file was listed as a profile file). [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)

**Welcome dialog**

- The "What's new" dialog is no longer shown right after the welcome dialog when the first start wasn't completed before an update. [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)

**Autostart**

- The path of the autostart entry is quoted (it contains spaces with the setup). Turn the autostart off and on again to update an existing entry. If the autostart can't be changed, the switch shows the actual state. [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)

**Command line**

- `--application` or `--restart-pid` without a value no longer crashes the application at startup, the help with the wrong parameter is shown instead. `--application` with a hidden tool opens the default tool instead of none. [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)

**System-wide policies**

- A trailing comma (as in the example of the documentation) or comments in `config.json` no longer cause all policies to be ignored. [#3800](https://github.com/BornToBeRoot/NETworkManager/pull/3800)

**SNTP Lookup**

- A server that refuses the request or whose clock is not synchronized is shown with an error instead of a wrong time (e.g. the year 1900). [#3818](https://github.com/BornToBeRoot/NETworkManager/pull/3818)
- The offset no longer includes the time the server needs to process the request. [#3818](https://github.com/BornToBeRoot/NETworkManager/pull/3818)
- A query no longer runs forever if the address of a server is invalid, and no error is lost if several servers fail. [#3818](https://github.com/BornToBeRoot/NETworkManager/pull/3818)
- Editing or deleting an SNTP server in the settings while the tool is open no longer crashes the application. [#3818](https://github.com/BornToBeRoot/NETworkManager/pull/3818)
- The IP endpoint is sorted by IP address. [#3818](https://github.com/BornToBeRoot/NETworkManager/pull/3818)

**Firewall**

- Invalid ports (e.g. `80 81`) are no longer accepted. Before, they were ignored and the rule applied to all ports. [#3825](https://github.com/BornToBeRoot/NETworkManager/pull/3825)
- Names and descriptions with typographic quotes (e.g. `Bob’s server`) no longer cause an error or run as PowerShell code. [#3825](https://github.com/BornToBeRoot/NETworkManager/pull/3825)
- Port ranges that start with `0` (e.g. `0-1023`) are shown and copied correctly. [#3825](https://github.com/BornToBeRoot/NETworkManager/pull/3825)
- ICMP rules limited to certain types can be edited and copied. [#3825](https://github.com/BornToBeRoot/NETworkManager/pull/3825)
- **Copy as...** also warns if a rule is limited to dynamic addresses, an owner, a dynamic target or a platform, and is not possible if the rule could not be loaded completely. [#3825](https://github.com/BornToBeRoot/NETworkManager/pull/3825)
- Incomplete addresses (e.g. `192.168.1`), reversed ranges and the character `|` in the name or description are shown as invalid in the dialog, so the input is no longer lost. [#3825](https://github.com/BornToBeRoot/NETworkManager/pull/3825)
- An invalid port no longer blocks the dialog after the protocol was changed. [#3825](https://github.com/BornToBeRoot/NETworkManager/pull/3825)

**Network Interface**

- Network adapters with a typographic quote in the name can be configured. [#3825](https://github.com/BornToBeRoot/NETworkManager/pull/3825)

**Hosts File Editor**

- Changing an entry no longer damages umlauts and other special characters in an ANSI encoded `hosts` file, and the content is restored if writing fails. [#3824](https://github.com/BornToBeRoot/NETworkManager/pull/3824)
- A line with many colons in the `hosts` file no longer blocks the tool. [#3824](https://github.com/BornToBeRoot/NETworkManager/pull/3824)
- All valid addresses (e.g. `::` or `fe80::1%12`) are shown after adding them, and entries with tabs, several spaces or `_` can be edited. [#3824](https://github.com/BornToBeRoot/NETworkManager/pull/3824)
- Changes by other programs are no longer missed, e.g. while the list is loading. [#3824](https://github.com/BornToBeRoot/NETworkManager/pull/3824)
- The list is sorted correctly by comment and IP address. [#3824](https://github.com/BornToBeRoot/NETworkManager/pull/3824)
- If the `hosts` file has identical lines, the selected one is changed. [#3824](https://github.com/BornToBeRoot/NETworkManager/pull/3824)
- Only 5 backups are kept (instead of 6), and other files with a similar name no longer prevent changes. [#3824](https://github.com/BornToBeRoot/NETworkManager/pull/3824)

**RDAP**

- Responses with unexpected values (e.g. from smaller registries) are shown instead of an error, and an invalid answer of the registrar no longer hides the result of the registry. [#3830](https://github.com/BornToBeRoot/NETworkManager/pull/3830)
- IPv4 addresses with leading zeros (e.g. `010.0.0.1`) are no longer accepted. Before, another address was queried. [#3830](https://github.com/BornToBeRoot/NETworkManager/pull/3830)
- Reverse zones (e.g. `2.0.192.in-addr.arpa`), `.name` domains and hostnames with `_` are queried correctly. [#3830](https://github.com/BornToBeRoot/NETworkManager/pull/3830)
- Changing the type no longer clears the query. [#3830](https://github.com/BornToBeRoot/NETworkManager/pull/3830)
- Dates without a time are no longer shown a day too early, and nested contacts show who they belong to (e.g. the abuse contact of the registrar). [#3830](https://github.com/BornToBeRoot/NETworkManager/pull/3830)
- Queries work again after the first download of the bootstrap files was canceled or a file was damaged. [#3830](https://github.com/BornToBeRoot/NETworkManager/pull/3830)
- The registrar is also queried through a local SOCKS proxy, or if the registry sends several links. [#3830](https://github.com/BornToBeRoot/NETworkManager/pull/3830)

**mDNS Discovery**

- Devices whose service type has more than 15 characters or an underscore are found, e.g. Android TVs (`_androidtvremote2._tcp`). [#3827](https://github.com/BornToBeRoot/NETworkManager/pull/3827)
- In a long browse, devices no longer disappear although they are online, and their hostname, port and IP addresses are back soon after an outage. [#3827](https://github.com/BornToBeRoot/NETworkManager/pull/3827)
- A paused browse finds new devices and removes missing ones when it continues. [#3827](https://github.com/BornToBeRoot/NETworkManager/pull/3827)
- The current IP address of the interface is used (e.g. after changing the Wi-Fi), also with the run command, which did nothing if the network was connected later. [#3827](https://github.com/BornToBeRoot/NETworkManager/pull/3827)
- **Stop** is no longer disabled by an invalid input. [#3827](https://github.com/BornToBeRoot/NETworkManager/pull/3827)
- Renamed and deleted service type profiles are updated in the input and the history. [#3827](https://github.com/BornToBeRoot/NETworkManager/pull/3827)
- Selected services are exported even if they expire while the dialog is open. [#3827](https://github.com/BornToBeRoot/NETworkManager/pull/3827)
- IP addresses are sorted by value. [#3827](https://github.com/BornToBeRoot/NETworkManager/pull/3827)

**IP Scanner**

- **Export...** only offers **Selected** if rows are selected. Before, an empty file was written. [#3824](https://github.com/BornToBeRoot/NETworkManager/pull/3824)
- Invalid ports in the settings (e.g. `80 81` or `1-2-3`) are no longer accepted. Before, other ports were scanned. [#3825](https://github.com/BornToBeRoot/NETworkManager/pull/3825)
- A space in a host (e.g. `server1 server2`) is shown as invalid. Before, it was removed and another host was scanned. [#3825](https://github.com/BornToBeRoot/NETworkManager/pull/3825)
- **Wake on LAN** uses the broadcast address of the network of the host. Before, the magic packet could be sent to another network. [#3833](https://github.com/BornToBeRoot/NETworkManager/pull/3833)
- The MAC address `00:00:00:00:00:00` (e.g. of Samba servers) is no longer shown. [#3833](https://github.com/BornToBeRoot/NETworkManager/pull/3833)
- Usernames with a space (e.g. `John Doe`) can be used for the Windows credentials. [#3839](https://github.com/BornToBeRoot/NETworkManager/pull/3839)
- Leading zeros in an IP range or subnet are decimal (e.g. `010.0.0.0/24` is `10.0.0.0/24`). Before, another network was scanned, or the application crashed for `08` and `09`. [#3849](https://github.com/BornToBeRoot/NETworkManager/pull/3849)

**LLDP / CDP Capture**

- Packets are also received if the network adapter is shared with an external Hyper-V switch or part of a team. [#3844](https://github.com/BornToBeRoot/NETworkManager/pull/3844)
- VLAN, IP addresses, device and port are read correctly for more devices. MAC addresses are shown and exported in the format of the application (e.g. `00:1A:2B:3C:4D:5E`). [#3844](https://github.com/BornToBeRoot/NETworkManager/pull/3844)
- Errors are shown right away instead of an endless progress, and closing the application also ends a running capture. [#3844](https://github.com/BornToBeRoot/NETworkManager/pull/3844)

**Port Scanner**

- **Export...** only offers **Selected** if rows are selected. Before, an empty file was written. [#3824](https://github.com/BornToBeRoot/NETworkManager/pull/3824)
- Invalid ports (e.g. `80 81`, in port profiles also `1-2-3`) are no longer accepted. Before, other ports were scanned. [#3825](https://github.com/BornToBeRoot/NETworkManager/pull/3825)
- A space in a host (e.g. `server1 server2`) is shown as invalid. Before, it was removed and another host was scanned. [#3825](https://github.com/BornToBeRoot/NETworkManager/pull/3825)
- The saved ports of a host are also restored if it is selected from the history with `Up` / `Down` or the mouse wheel. [#3833](https://github.com/BornToBeRoot/NETworkManager/pull/3833)
- Leading zeros in an IP range or subnet are decimal (e.g. `010.0.0.0/24` is `10.0.0.0/24`). Before, another network was scanned, or the application crashed for `08` and `09`. [#3849](https://github.com/BornToBeRoot/NETworkManager/pull/3849)

**Ping Monitor**

- A space in a host (e.g. `server1 server2`) is shown as invalid. Before, it was removed and another host was pinged. [#3825](https://github.com/BornToBeRoot/NETworkManager/pull/3825)
- The saved protocol and port of a host are also restored if it is selected from the history with `Up` / `Down` or the mouse wheel. [#3833](https://github.com/BornToBeRoot/NETworkManager/pull/3833)
- Leading zeros in an IP range or subnet are decimal (e.g. `010.0.0.0/24` is `10.0.0.0/24`). Before, another network was pinged, or the application crashed for `08` and `09`. [#3849](https://github.com/BornToBeRoot/NETworkManager/pull/3849)

**Traceroute**

- **Export...** only offers **Selected** if rows are selected. Before, an empty file was written. [#3824](https://github.com/BornToBeRoot/NETworkManager/pull/3824)
- The saved mode of a host is also restored if it is selected from the history with `Up` / `Down` or the mouse wheel. [#3833](https://github.com/BornToBeRoot/NETworkManager/pull/3833)

**DNS Lookup**

- **Export...** only offers **Selected** if rows are selected. Before, an empty file was written, also if a repeated lookup was completed while the dialog was open. [#3824](https://github.com/BornToBeRoot/NETworkManager/pull/3824) [#3849](https://github.com/BornToBeRoot/NETworkManager/pull/3849)
- The saved DNS server and type of a host are also restored if it is selected from the history with `Up` / `Down` or the mouse wheel. [#3833](https://github.com/BornToBeRoot/NETworkManager/pull/3833)

**Subnet Calculator**

- Leading zeros in a subnet are decimal (e.g. `010.0.0.0/24` is `10.0.0.0/24`), also in the run command. Before, another subnet was calculated, or the application crashed for `08` and `09`. [#3849](https://github.com/BornToBeRoot/NETworkManager/pull/3849)
- `0.0.0.0/0` can be calculated. [#3849](https://github.com/BornToBeRoot/NETworkManager/pull/3849)
- **Subnetting** no longer freezes the application: many subnets are added at once, and more than `262,144` are refused. The previous result is kept until the new one is ready. [#3849](https://github.com/BornToBeRoot/NETworkManager/pull/3849)
- Addresses are sorted by value, also IPv6 and above `128.0.0.0`. [#3849](https://github.com/BornToBeRoot/NETworkManager/pull/3849)
- The result can be scrolled in a small window. [#3849](https://github.com/BornToBeRoot/NETworkManager/pull/3849)
- **Subnetting** shows why a new subnet mask is invalid. Before, the button was disabled, or a subnet mask was used for IPv6. [#3849](https://github.com/BornToBeRoot/NETworkManager/pull/3849)

**Bit Calculator**

- The result can be scrolled in a small window. [#3849](https://github.com/BornToBeRoot/NETworkManager/pull/3849)

**Remote Desktop**

- Closing a tab releases the memory of the session, and also ends a connection that is still being established. [#3836](https://github.com/BornToBeRoot/NETworkManager/issues/3836) [#3839](https://github.com/BornToBeRoot/NETworkManager/pull/3839)
- The options of profiles and groups are applied and saved correctly: admin (console) session, color depth, network connection type with its performance options, and the gateway credentials. An admin (console) session that was enabled in a group now takes effect. [#3839](https://github.com/BornToBeRoot/NETworkManager/pull/3839)
- The gateway logon method **Allow me to select later** is used. Before, another method was selected. [#3839](https://github.com/BornToBeRoot/NETworkManager/pull/3839)
- **Adjust screen automatically** reacts to every change of the size, e.g. a double click on the title bar, the profile panel, a tab in the background or while connecting. [#3839](https://github.com/BornToBeRoot/NETworkManager/pull/3839)
- The scaling of the session is correct at 175 % and more than 200 %, and if the window is moved to another monitor while connecting or disconnected. [#3839](https://github.com/BornToBeRoot/NETworkManager/pull/3839)
- Invalid screen sizes and hosts (e.g. `server:3389:99`) are shown as invalid, the fixed screen size is used if no valid custom size is entered in the settings, and connection errors are shown in the tab, also why the server refused or ended a session (e.g. missing permission or license). [#3839](https://github.com/BornToBeRoot/NETworkManager/pull/3839)
- `Enter` outside of the tab (e.g. in the profile search) no longer reconnects a disconnected session, and a view only session no longer takes the focus when it is connected. [#3839](https://github.com/BornToBeRoot/NETworkManager/pull/3839)
- Usernames with a space (e.g. `John Doe`) can be used. [#3839](https://github.com/BornToBeRoot/NETworkManager/pull/3839)
- IPv6 addresses can be used in the connect dialog, **Connect as...** and the run command. [#3839](https://github.com/BornToBeRoot/NETworkManager/pull/3839)
- If the remote computer requires Network Level Authentication (NLA), the tab shows which option to enable. [#3839](https://github.com/BornToBeRoot/NETworkManager/pull/3839)
- The start page is shown if all sessions are in dragged-out windows. [#3839](https://github.com/BornToBeRoot/NETworkManager/pull/3839)

**Terminal** (previously **PowerShell**)

- Fixed a crash if PowerShell 7 is not installed. [#1360](https://github.com/BornToBeRoot/NETworkManager/issues/1360) [#3840](https://github.com/BornToBeRoot/NETworkManager/pull/3840)
- Closing a tab, also while it is connecting, ends all programs of the console, but not windows opened from it (e.g. an editor). [#1360](https://github.com/BornToBeRoot/NETworkManager/issues/1360) [#3840](https://github.com/BornToBeRoot/NETworkManager/pull/3840)
- PowerShell from the Microsoft Store is still found after it was updated. [#3223](https://github.com/BornToBeRoot/NETworkManager/issues/3223) [#3840](https://github.com/BornToBeRoot/NETworkManager/pull/3840)
- **Connect external** shows an error instead of crashing if the console can't be started, and consoles start in the user folder instead of the folder of the application. [#1360](https://github.com/BornToBeRoot/NETworkManager/issues/1360) [#3840](https://github.com/BornToBeRoot/NETworkManager/pull/3840)
- The console no longer takes the focus while you type somewhere else, or from another session if the tabs are split. [#1360](https://github.com/BornToBeRoot/NETworkManager/issues/1360) [#3840](https://github.com/BornToBeRoot/NETworkManager/pull/3840)

**Wake on LAN**

- `Enter` with an invalid input, or a broadcast address with spaces or leading zeros, no longer crashes the application or wakes up another computer. [#3833](https://github.com/BornToBeRoot/NETworkManager/pull/3833)
- Values you entered are no longer replaced by a profile when you return to the tool or search a profile, and the input always shows the computer that is woken up. [#3833](https://github.com/BornToBeRoot/NETworkManager/pull/3833)
- A message is shown if the broadcast address is missing. Before, nothing happened. [#3833](https://github.com/BornToBeRoot/NETworkManager/pull/3833)

**Whois**

- `.name` domains with three parts (e.g. `john.smith.name`) and reverse zones (e.g. `2.0.192.in-addr.arpa`) are queried completely. Before, another domain was queried. [#3830](https://github.com/BornToBeRoot/NETworkManager/pull/3830)
- Internationalized domains (e.g. `münchen.de`) can be queried, also those with an internationalized top-level domain. [#3832](https://github.com/BornToBeRoot/NETworkManager/pull/3832)
- A server that doesn't respond no longer blocks the tab, an incomplete response is shown with a note, and an empty response shows an error. [#3832](https://github.com/BornToBeRoot/NETworkManager/pull/3832)
- The Whois server is found with Turkish regional settings (e.g. for `.io`), and special characters in the response are shown correctly. [#3832](https://github.com/BornToBeRoot/NETworkManager/pull/3832)

**WiFi**

- **Export...** only offers **Selected** if rows are selected. Before, an empty file was written. [#3824](https://github.com/BornToBeRoot/NETworkManager/pull/3824)

**Settings > Network**

- A custom DNS server with a leading or trailing space (e.g. pasted) no longer crashes the application, also at startup. [#3818](https://github.com/BornToBeRoot/NETworkManager/pull/3818)

## Dependencies, Refactoring & Documentation

- MahApps.Metro 3.0 (UI library). MahApps.Metro.SimpleChildWindow is no longer needed, the dialogs are part of MahApps.Metro now. Custom themes in the format of MahApps.Metro 2 still work.
- The libraries of the application are merged into `NETworkManager.Core` (logic) and `NETworkManager.UI` (controls, converters, validators, themes): fewer files in the `lib` folder.
- LLDP / CDP Capture uses the Packet Monitor of Windows (`pktmon`) instead of the PowerShell module PSDiscoveryProtocol, and a capture starts faster. [#3844](https://github.com/BornToBeRoot/NETworkManager/pull/3844) [#3850](https://github.com/BornToBeRoot/NETworkManager/pull/3850)
- Code cleanup & refactoring
- Language files updated via [#transifex](https://github.com/BornToBeRoot/NETworkManager/pulls?q=author%3Aapp%2Ftransifex-integration)
- Dependencies updated via [#dependabot](https://github.com/BornToBeRoot/NETworkManager/pulls?q=author%3Aapp%2Fdependabot)
