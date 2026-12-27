---
sidebar_position: 9
description: "Open PowerShell, Command Prompt and WSL consoles in tabs, or connect to remote computers via PowerShell Remoting, with profiles."
keywords:
  [
    NETworkManager,
    PowerShell,
    PowerShell remoting,
    terminal,
    command line,
    WSL,
    K9s,
    AWS SSM,
    remote console,
  ]
---

# Terminal

With **Terminal** you can open local consoles (PowerShell, Windows PowerShell, Command Prompt or WSL) in tabs, or connect to remote computers using [PowerShell Remoting](https://learn.microsoft.com/en-us/powershell/scripting/learn/ps101/08-powershell-remoting). You can also run command-line applications such as `aws ssm` or `k9s`, or any other tool or module, in a PowerShell console.

Sessions can be opened from a profile (double-click, Enter key or right-click `Connect`) or from the [connect](#connect) dialog. The consoles are configured in the [settings](#consoles).

:::note

**Terminal** was named **PowerShell** in previous versions. Settings and profiles are converted automatically.

Use PowerShell (`pwsh`) for the best experience. Instructions for installing it can be found on the [official website](https://learn.microsoft.com/en-us/powershell/scripting/install/installing-powershell?).

:::

:::tip

Launching a command-line application such as `aws ssm` or `k9s` can be done by passing the [command](#command) to the PowerShell console.

```powershell
# Connect to an EC2 instance via AWS Session Manager
aws ssm start-session --target <instance-id>

# Connect to Kubernetes
k9s
```

See [FAQ > PowerShell with command-line applications](../faq/powershell-cmd-apps) for more information.

:::

![Terminal](../img/powershell.png)

### Tab context menu

Right-clicking a session tab opens a context menu:

| Action         | Description                                                                 |
| -------------- | --------------------------------------------------------------------------- |
| **Reconnect**  | Restarts the console (and reconnects to the remote computer).               |
| **Disconnect** | Ends the console (only if connected).                                       |
| **Resize**     | Resizes the console to the current view size (only if connected).           |

## Run command

`terminal` starts a local console from the [settings](#consoles), selected by its name (in quotes if it contains spaces):

```text
terminal wsl
terminal "Command Prompt"
```

`powershell`, `ps` or `pwsh` connects to a host (validated like the [host](#host) of the connect dialog) with PowerShell Remoting, optionally with another PowerShell console than the default:

```text
ps server-01
pwsh server-01.borntoberoot.net "Windows PowerShell"
ps @server-01
```

A host opens the [connect dialog](#connect) with the host filled in, so the options can be adjusted before connecting. A profile (`@profile`, with both commands) connects directly with the settings of the profile and its group. `Shift+Enter` behaves like `Enter`. Without a host or console, the tool is only opened (e.g. `ps`).

## Connect

### Console

Console to start. The other options, except the [additional command line](#additional-command-line), are only available for PowerShell and Windows PowerShell.

**Type:** `NETworkManager.Models.Terminal.ConsoleInfo`

**Default:** Default console of [`Settings > Consoles`](#consoles)

### Remote console

Connect to a remote computer via PowerShell Remoting.

**Type:** `Boolean`

**Default:** `Disabled`

### Host

Host name or IP address of the remote computer. A pasted URL (e.g. `https://borntoberoot.net/docs`) is converted to its host.

**Type:** `String`

**Default:** `Empty`

**Example:**

- `server-01.borntoberoot.net`
- `10.0.0.10`

:::note

Only available if [Remote console](#remote-console) is enabled.

:::

### Command

Command to execute when the PowerShell console is started locally.

**Type:** `String`

**Default:** [`Settings > Command`](#command-3)

**Example:** `Set-Location ~; Get-ChildItem`

:::note

Only available if [Remote console](#remote-console) is disabled.

:::

### Additional command line

Additional command line arguments to pass to the console when it is started.

**Type:** `String`

**Default:** [`Settings > Additional command line`](#additional-command-line-3)

:::note

`{{Host}}` can be used to insert the [Host](#host) entered above.

:::

### Execution policy

Execution policy of the PowerShell console when it is started.

**Type:** `NETworkManager.Models.Terminal.ExecutionPolicy`

**Default:** [`Settings > Execution policy`](#execution-policy-3)

**Possible values:**

- `Restricted`
- `AllSigned`
- `RemoteSigned`
- `Unrestricted`
- `Bypass`

## Profile

Without the option [Console](#console-1), a profile uses the console of its group, otherwise the default console. If that is Command Prompt or WSL, a remote console or a command uses PowerShell instead. If the console of the group isn't configured on the computer, a message is shown.

### Console

Console to start. If the selected console isn't configured on a computer (e.g. a shared profile file), a message is shown when connecting. Select another console or add it in the [settings](#consoles).

**Type:** `NETworkManager.Models.Terminal.ConsoleInfo`

**Default:** Console of the group or the default console

:::note

[Remote console](#remote-console-1), [command](#command-1) and [execution policy](#execution-policy-1) are only available for PowerShell and Windows PowerShell. They are hidden if another console is selected.

:::

### Remote console

Connect to a remote computer via PowerShell Remoting.

**Type:** `Boolean`

**Default:** `Enabled`

### Inherit host from general

Inherit the host from the general settings.

**Type:** `Boolean`

**Default:** `Enabled`

:::note

If this option is enabled, the [Host](#host-1) is overwritten by the host from the general settings and the [Host](#host-1) is disabled.

:::

### Host

Host name or IP address of the remote computer.

**Type:** `String`

**Example:**

- `server-01.borntoberoot.net`
- `10.0.0.10`

:::note

Only available if [Remote console](#remote-console-1) is enabled.

:::

### Command

Command to execute when the PowerShell console is started locally.

**Type:** `String`

**Default:** `Empty`

**Example:** `Set-Location ~; Get-ChildItem`

:::note

Only available if [Remote console](#remote-console-1) is disabled.

:::

:::tip

Use `k9s` or `k9s --readonly` to manage Kubernetes clusters.

:::

### Additional command line

Additional command line arguments to pass to the console when it is started.

**Type:** `String`

**Default:** `Empty`

:::note

`{{Host}}` can be used to insert the profile's host.

If no [console](#console-1) is selected in the profile or group, it is only used for PowerShell and Windows PowerShell.

:::

### Execution policy

Execution policy of the PowerShell console when it is started.

**Type:** `NETworkManager.Models.Terminal.ExecutionPolicy`

**Default:** `RemoteSigned`

**Possible values:**

- `Restricted`
- `AllSigned`
- `RemoteSigned`
- `Unrestricted`
- `Bypass`

## Group

### Console

Console to start. If the selected console isn't configured on a computer (e.g. a shared profile file), a message is shown when connecting. Select another console or add it in the [settings](#consoles).

**Type:** `NETworkManager.Models.Terminal.ConsoleInfo`

**Default:** Default console

:::note

[Command](#command-2) and [execution policy](#execution-policy-2) are only available for PowerShell and Windows PowerShell.

:::

### Command

Command to execute when the PowerShell console is started locally.

**Type:** `String`

**Default:** `Empty`

**Example:** `Set-Location ~; Get-ChildItem`

:::tip

Use `k9s` or `k9s --readonly` to manage Kubernetes clusters.

:::

### Additional command line

Additional command line arguments to pass to the console when it is started.

**Type:** `String`

**Default:** `Empty`

:::note

`{{Host}}` can be used to insert the profile's host.

Only used for the console of the group. If no [console](#console-2) is selected in the group, it is only used for PowerShell and Windows PowerShell. To start e.g. a specific WSL distribution, also select WSL as console.

:::

### Execution policy

Execution policy of the PowerShell console when it is started.

**Type:** `NETworkManager.Models.Terminal.ExecutionPolicy`

**Default:** `RemoteSigned`

**Possible values:**

- `Restricted`
- `AllSigned`
- `RemoteSigned`
- `Unrestricted`
- `Bypass`

## Settings

### Consoles

Consoles that can be used. The installed ones are added on the first start.

**Type:** `List<NETworkManager.Models.Terminal.ConsoleInfo>`

**Default:** PowerShell, Windows PowerShell, Command Prompt and WSL (if installed)

| Field         | Description                                                                                                   |
| ------------- | ------------------------------------------------------------------------------------------------------------- |
| **Name**      | Name of the console, must be unique.                                                                          |
| **File path** | Path to `pwsh.exe`, `powershell.exe`, `cmd.exe` or `wsl.exe`. Other consoles can't be embedded.             |
| **Arguments** | Arguments that are always passed to the console, e.g. `~ -d Ubuntu` to start a specific distribution of WSL. |

Right-click a console to set it as default, edit, configure (opens the console in its own window, e.g. to change its font) or delete it. The default console is used if no other is selected.

**Detect** adds installed consoles that are missing in the list.

:::note

The colors of the consoles can be adapted to the theme in [`Settings > Appearance`](../settings/appearance.md#apply-theme-to-consoles).

:::

The following settings are only used for PowerShell and Windows PowerShell.

### Command

Default command to execute when the PowerShell console is started locally.

**Type:** `String`

**Default:** `Set-Location ~`

**Example:** `Set-Location ~; Get-ChildItem`

:::tip

Use `k9s` or `k9s --readonly` to manage Kubernetes clusters.

:::

### Additional command line

Default additional command line arguments to pass to the console when it is started.

**Type:** `String`

**Default:** `Empty`

:::note

`{{Host}}` can be used to insert the host.

:::

### Execution policy

Default execution policy of the PowerShell console when it is started.

**Type:** `NETworkManager.Models.Terminal.ExecutionPolicy`

**Default:** `RemoteSigned`

**Possible values:**

- `Restricted`
- `AllSigned`
- `RemoteSigned`
- `Unrestricted`
- `Bypass`

## Troubleshooting and limits

- A console isn't configured or its file doesn't exist: the tab shows a message. Add the console in the [settings](#consoles) or select another one in the profile or group.
- The console opens in its own window (or in Windows Terminal) instead of the tab: change the **Default terminal application** in the settings of Windows Terminal to **Windows Console Host**. NETworkManager waits up to 10 seconds for the console window.
- Commands with quotes: enter them as in the console (e.g. `Write-Host "Hello"`), escaping them with `\"` is no longer needed.
- A remote host is connected with `Enter-PSSession`: PowerShell Remoting (WinRM, TCP port `5985` / `5986`) must be enabled on the remote computer (`Enable-PSRemoting`). Connecting to an IP address or to a computer outside the domain needs it in the `TrustedHosts` of the local computer (or HTTPS). The error is shown in the console.
- Scripts are blocked: the console is started with the [Execution policy](#execution-policy-3) of the settings (default `RemoteSigned`, downloaded scripts must be signed). It only applies to the consoles started by NETworkManager.
