---
sidebar_position: 8
description: "Connect to remote computers via RDP with NETworkManager Remote Desktop. Features tabbed sessions, profile management, and fullscreen support."
keywords:
  [
    NETworkManager,
    remote desktop,
    RDP client,
    remote connection,
    remote access,
    Windows Remote Desktop,
    RDP manager,
  ]
---

# Remote Desktop

With **Remote Desktop** you can connect to a remote computer using the Remote Desktop Protocol (RDP).

:::info

Remote Desktop Protocol (RDP) is a proprietary protocol developed by Microsoft that allows users to remotely access and control a computer or virtual machine (VM) over a network connection. It provides a secure communication channel by encrypting the data transmitted between the client and the remote computer, protecting it from unauthorized access.

:::

![Remote Desktop](../img/remote-desktop.png)

### Tab context menu

Right-clicking a session tab opens a context menu:

| Action                                | Description                                                                                                                                                                                       |
| ------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Reconnect**                         | Reconnects to the remote computer (only if disconnected)                                                                                                                                          |
| **Disconnect**                        | Disconnects from the remote computer (only if connected)                                                                                                                                          |
| **Fullscreen**                        | Toggles fullscreen mode (only if connected and not in view only mode)                                                                                                                                                       |
| **Adjust screen**                     | Adjusts the session to the current view size and scaling of the monitor; a [fixed or custom screen size](#display) is kept (only if connected) |
| **View only**                         | Toggles [view only](#view-only) mode, which blocks keyboard and mouse input to the remote session while the screen keeps updating (only if connected)                                             |
| **Keyboard shortcuts > Ctrl+Alt+Del** | Sends Ctrl+Alt+Del to the remote computer (only if connected and not in view only mode)                                                                                                           |
| **Keyboard shortcuts > Task Manager** | Sends Ctrl+Shift+Esc to the remote computer, opening Task Manager directly (only if connected and not in view only mode)                                                                           |
| **Keyboard shortcuts > Lock**         | Sends Win+L to the remote computer, locking the session (only if connected and not in view only mode)                                                                                             |
| **Keyboard shortcuts > Show Desktop** | Sends Win+D to the remote computer, minimizing all windows (only if connected and not in view only mode)                                                                                          |
| **Keyboard shortcuts > Explorer**     | Sends Win+E to the remote computer, opening File Explorer (only if connected and not in view only mode)                                                                                           |
| **Keyboard shortcuts > Run dialog**   | Sends Win+R to the remote computer, opening the Run dialog (only if connected and not in view only mode)                                                                                          |

While a tab is connecting, **Cancel** stops the attempt.

### Profile context menu

Right-clicking a profile shows these additional actions:

| Action               | Description                                                                                                     |
| -------------------- | --------------------------------------------------------------------------------------------------------------- |
| **Connect**          | Connects in a new tab with the settings of the profile and its group                                              |
| **Connect as...**    | Opens the connect dialog to enter other credentials for this connection                                          |
| **Connect external** | Opens the profile in the Remote Desktop client of Windows (`mstsc`). Only the host, the [port](#port) and [Admin (console) session](#admin-console-session-1) are used |

## Run command

Open the tool with `remotedesktop`, `rdp` or `mstsc`. Add a host with an optional port (validated like the [host](#host) of the connect dialog):

```text
rdp server-01
rdp 10.0.0.10
rdp server-01.borntoberoot.net:3390
rdp @server-01
```

A host opens the [connect dialog](#connect) with the host filled in, so the credentials and options can be adjusted before connecting. A profile (`@profile`) connects directly with the settings of the profile and its group. `Shift+Enter` behaves like `Enter`.

## Connect

### Host

Host to connect to via Remote Desktop. A pasted URL (e.g. `https://borntoberoot.net/docs`) is converted to its host.

**Type:** `String`

**Default:** `Empty`

**Example:**

- `server-01.borntoberoot.net`
- `10.0.0.10`
- `server-01.borntoberoot.net:3389`
- `10.0.0.10:9999`
- `[fd00::10]:3390`

:::note

You can specify a custom port as follows: `10.0.0.10:9999`. An IPv6 address with a port needs brackets.

:::

### Use credentials

Use credentials to authenticate with the remote computer.

**Type:** `Boolean`

**Default:** `Disabled`

### Username

Username to authenticate with the remote computer.

**Type:** `String`

**Default:** `Empty`

**Example:** `Administrator`

:::note

Only available if [Use credentials](#use-credentials) is enabled.

:::

### Domain

Domain to authenticate with the remote computer. This is optional.

**Type:** `String`

**Default:** `Empty`

**Example:** `BORNTOBEROOT`

:::note

Only available if [Use credentials](#use-credentials) is enabled.

:::

### Password

Password to authenticate with the remote computer.

**Type:** `String`

**Default:** `Empty`

**Example:** `P@ssw0rd`

:::note

Only available if [Use credentials](#use-credentials) is enabled.

:::

### Admin (console) session

Connect to the admin (console) session of the remote computer.

**Type:** `Boolean`

**Default:** `Disabled`

### View only

Connect in view only mode. Keyboard and mouse input to the remote session is blocked while the screen keeps updating, so the session can be monitored without interacting with it. View only mode can also be toggled on the fly via the [tab context menu](#tab-context-menu). While it is active, an eye icon is shown on the tab and the **Fullscreen** action and all **Keyboard shortcuts** are disabled to prevent bypassing it.

**Type:** `Boolean`

**Default:** `Disabled`

## Profile

### Inherit host from general

Inherit the host from the general settings.

**Type:** `Boolean`

**Default:** `Enabled`

:::note

If this option is enabled, the [Host](#host-1) is overwritten by the host from the general settings and the [Host](#host-1) is disabled.

:::

### Host

Host to connect to via Remote Desktop.

**Type:** `String`

**Default:** `Empty`

**Example:**

- `server-01.borntoberoot.net`
- `10.0.0.10`

### Use credentials

Use credentials to authenticate with the remote computer.

**Type:** `Boolean`

**Default:** `Disabled`

### Username

Username to authenticate with the remote computer.

**Type:** `String`

**Default:** `Empty`

**Example:** `Administrator`

:::note

Only available if [Use credentials](#use-credentials-1) is enabled.

:::

### Domain

Domain to authenticate with the remote computer. This is optional.

**Type:** `String`

**Default:** `Empty`

**Example:** `BORNTOBEROOT`

:::note

Only available if [Use credentials](#use-credentials-1) is enabled.

:::

### Password

Password to authenticate with the remote computer.

**Type:** `String`

**Default:** `Empty`

**Example:** `P@ssw0rd`

:::note

Only available if [Use credentials](#use-credentials-1) is enabled.

:::

:::warning

Passwords are stored in plain text in the profile file unless [Profile file encryption](../faq/profile-file-encryption) is enabled.

:::

### Admin (console) session

Connect to the admin (console) session of the remote computer.

**Type:** `Boolean`

**Default:** `Disabled`

### Display

Display setting used for the remote desktop connection.

**Type:** `Boolean` (`RadioButtons`)

**Default:** `Use the current view size as screen size`

**Possible values:**

- `Adjust screen automatically` (Remote Desktop will adjust the screen size automatically when the window is resized.)
- `Use the current view size as screen size` (Remote Desktop will use the current view size as screen size, but will not adjust the screen size automatically when the window is resized.)
- `Fixed screen size` (Remote Desktop uses the fixed screen size selected in the drop-down list below.)
  **Possible values:**
  - `640x480`
  - `800x600`
  - `1024x768`
  - `1280x720`
  - `1280x768`
  - `1280x800`
  - `1280x1024`
  - `1366x768`
  - `1440x900`
  - `1400x1050`
  - `1680x1050`
  - `1920x1080`
- `Custom screen size` (Remote Desktop uses the custom screen size that can be entered in the text fields below, `200` - `8192` pixels.)

:::note

A fixed or custom screen size is multiplied by the scaling of Windows (e.g. `1920x1080` at 150 % is `2880x1620`), so the session is as large on every monitor.

:::

### Color depth

Color depth used for the remote desktop connection.

**Type:** `Integer`

**Default:** `32`

**Possible values:**

- `15`
- `16`
- `24`
- `32`

### Port

Port used for the remote desktop connection.

**Type:** `Integer`

**Default:** `3389`

### View only

Block keyboard and mouse input to the remote session. When enabled, the session can be monitored without interacting with it while the screen keeps updating. The value is inherited in the order Global → Group → Profile. View only mode can also be toggled on the fly via the [tab context menu](#tab-context-menu).

**Type:** `Boolean`

**Default:** `Disabled`

### Credential Security Support Provider

Use the Credential Security Support Provider (CredSSP) protocol to authenticate with the remote computer.

**Type:** `Boolean`

**Default:** `Enabled`

### Authentication level

Authentication level used for the remote desktop connection.

**Type:** `Integer`

**Default:** `2` [Min `0`, Max `3`]

**Possible values:**

- `0` (If server authentication fails, connect to the computer without warning.)
- `1` (If server authentication fails, do not establish a connection.)
- `2` (If server authentication fails, show a warning and allow me to connect or refuse the connection.)
- `3` (No authentication requirement is specified.)

### Enable gateway server

Enable the use of a gateway server for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Server name

Hostname of the gateway server used for the remote desktop connection.

**Type:** `String`

**Default:** `Empty`

**Example:** `gateway.borntoberoot.net`

:::note

Only available if [Enable gateway server](#enable-gateway-server) is enabled.

:::

### Bypass for local addresses

Bypass the gateway server for local addresses.

**Type:** `Boolean`

**Default:** `Enabled`

:::note

Only available if [Enable gateway server](#enable-gateway-server) is enabled.

:::

### Logon method

Logon method used for the gateway server.

**Type:** `NETworkManager.Models.RemoteDesktop.GatewayUserSelectedCredsSource`

**Default:** `Allow me to select later`

**Possible values:**

`Ask for password (NTLM)` (`Userpass`)
`Smart card or Windows Hello for Business` (`Smartcard`)
`Allow me to select later` (`Any`)

:::note

Only available if [Enable gateway server](#enable-gateway-server) is enabled.

:::

### Share gateway credentials with remote computer

Share the gateway credentials with the remote computer.

**Type:** `Boolean`

**Default:** `Enabled`

:::note

Only available if [Enable gateway server](#enable-gateway-server) is enabled.

:::

### Use gateway credentials

Use credentials to authenticate with the gateway server.

**Type:** `Boolean`

**Default:** `Disabled`

:::note

Only available if [Enable gateway server](#enable-gateway-server) is enabled and [Logon method](#logon-method) is set to `Ask for password (NTLM)`.

:::

### Username

Username to authenticate with the gateway server.

**Type:** `String`

**Default:** `Empty`

**Example:** `Administrator`

:::note

Only available if [Enable gateway server](#enable-gateway-server) is enabled, [Logon method](#logon-method) is set to `Ask for password (NTLM)` and [Use gateway credentials](#use-gateway-credentials) is enabled.

:::

### Domain

Domain to authenticate with the gateway server. This is optional.

**Type:** `String`

**Default:** `Empty`

**Example:** `BORNTOBEROOT`

:::note

Only available if [Enable gateway server](#enable-gateway-server) is enabled, [Logon method](#logon-method) is set to `Ask for password (NTLM)` and [Use gateway credentials](#use-gateway-credentials) is enabled.

:::

### Password

Password to authenticate with the gateway server.

**Type:** `String`

**Default:** `Empty`

**Example:** `P@ssw0rd`

:::note

Only available if [Enable gateway server](#enable-gateway-server) is enabled, [Logon method](#logon-method) is set to `Ask for password (NTLM)` and [Use gateway credentials](#use-gateway-credentials) is enabled.

:::

:::warning

Passwords are stored in plain text in the profile file unless [Profile file encryption](../faq/profile-file-encryption) is enabled.

:::

### Remote audio playback

Configure the remote audio playback for the remote desktop connection.

**Type:** `NETworkManager.Models.RemoteDesktop.AudioRedirectionMode`

**Default:** `Play on this computer`

**Possible values:**

- `Play on this computer`
- `Play on remote computer`
- `Do not play`

### Remote audio recording

Configure the remote audio recording for the remote desktop connection.

**Type:** `NETworkManager.Models.RemoteDesktop.AudioCaptureRedirectionMode`

**Default:** `Do not record`

**Possible values:**

- `Record from this computer`
- `Do not record`

### Apply Windows key combinations

Configure the Windows key combinations for the remote desktop connection.

**Type:** `NETworkManager.Models.RemoteDesktop.KeyboardHookMode`

**Default:** `On the remote computer`

**Possible values:**

- `On this computer`
- `On the remote computer`

### Redirect clipboard

Configure the clipboard redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Enabled`

### Redirect devices

Configure the device redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Redirect drives

Configure the drive redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Redirect ports

Configure the port redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Redirect smartcards

Configure the smartcard redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Redirect printers

Configure the printer redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Persistent bitmap caching

Configure the persistent bitmap caching for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Reconnect if the connection is dropped

Automatically reconnect if the connection is dropped.

**Type:** `Boolean`

**Default:** `Disabled`

### Network connection type

Configure the network connection type for the remote desktop connection.

**Type:** `NETworkManager.Models.RemoteDesktop.NetworkConnectionType`

**Default:** `Detect connection quality automatically`

**Possible values:**

- `Detect connection quality automatically`
- `Modem (56 kbps)`
- `Low-speed broadband (256 kbps - 2 Mbps)`
- `Satellite (2 Mbps - 16 Mbps with high latency)`
- `High-speed broadband (2 Mbps - 10 Mbps)`
- `WAN (10 Mbps or higher with high latency)`
- `LAN (10 Mbps or higher)`

The options below the connection type (desktop background, font smoothing, desktop composition, show window contents while dragging, menu and window animation, visual styles) are preselected for the selected type and can be changed. They are not used with `Detect connection quality automatically`.

## Group

### Use credentials

Use credentials to authenticate with the remote computer.

**Type:** `Boolean`

**Default:** `Disabled`

### Username

Username to authenticate with the remote computer.

**Type:** `String`

**Default:** `Empty`

**Example:** `Administrator`

:::note

Only available if [Use credentials](#use-credentials-2) is enabled.

:::

### Domain

Domain to authenticate with the remote computer. This is optional.

**Type:** `String`

**Default:** `Empty`

**Example:** `BORNTOBEROOT`

:::note

Only available if [Use credentials](#use-credentials-2) is enabled.

:::

### Password

Password to authenticate with the remote computer.

**Type:** `String`

**Default:** `Empty`

**Example:** `P@ssw0rd`

:::note

Only available if [Use credentials](#use-credentials-2) is enabled.

:::

:::warning

Passwords are stored in plain text in the profile file unless [Profile file encryption](../faq/profile-file-encryption) is enabled.

:::

### Admin (console) session

Connect to the admin (console) session of the remote computer.

**Type:** `Boolean`

**Default:** `Disabled`

### Display

Display setting used for the remote desktop connection.

**Type:** `Boolean` (`RadioButtons`)

**Default:** `Use the current view size as screen size`

**Possible values:**

- `Adjust screen automatically` (Remote Desktop will adjust the screen size automatically when the window is resized.)
- `Use the current view size as screen size` (Remote Desktop will use the current view size as screen size, but will not adjust the screen size automatically when the window is resized.)
- `Fixed screen size` (Remote Desktop uses the fixed screen size selected in the drop-down list below.)
  **Possible values:**
  - `640x480`
  - `800x600`
  - `1024x768`
  - `1280x720`
  - `1280x768`
  - `1280x800`
  - `1280x1024`
  - `1366x768`
  - `1440x900`
  - `1400x1050`
  - `1680x1050`
  - `1920x1080`
- `Custom screen size` (Remote Desktop uses the custom screen size that can be entered in the text fields below, `200` - `8192` pixels.)

:::note

A fixed or custom screen size is multiplied by the scaling of Windows (e.g. `1920x1080` at 150 % is `2880x1620`), so the session is as large on every monitor.

:::

### Color depth

Color depth used for the remote desktop connection.

**Type:** `Integer`

**Default:** `32`

**Possible values:**

- `15`
- `16`
- `24`
- `32`

### Port

Port used for the remote desktop connection.

**Type:** `Integer`

**Default:** `3389`

### View only

Block keyboard and mouse input to the remote session. When enabled, the session can be monitored without interacting with it while the screen keeps updating. The value is inherited in the order Global → Group → Profile. View only mode can also be toggled on the fly via the [tab context menu](#tab-context-menu).

**Type:** `Boolean`

**Default:** `Disabled`

### Credential Security Support Provider

Use the Credential Security Support Provider (CredSSP) protocol to authenticate with the remote computer.

**Type:** `Boolean`

**Default:** `Enabled`

### Authentication level

Authentication level used for the remote desktop connection.

**Type:** `Integer`

**Default:** `2` [Min `0`, Max `3`]

**Possible values:**

- `0` (If server authentication fails, connect to the computer without warning.)
- `1` (If server authentication fails, do not establish a connection.)
- `2` (If server authentication fails, show a warning and allow me to connect or refuse the connection.)
- `3` (No authentication requirement is specified.)

### Enable gateway server

Enable the use of a gateway server for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Server name

Hostname of the gateway server used for the remote desktop connection.

**Type:** `String`

**Default:** `Empty`

**Example:** `gateway.borntoberoot.net`

:::note

Only available if [Enable gateway server](#enable-gateway-server-1) is enabled.

:::

### Bypass for local addresses

Bypass the gateway server for local addresses.

**Type:** `Boolean`

**Default:** `Enabled`

:::note

Only available if [Enable gateway server](#enable-gateway-server-1) is enabled.

:::

### Logon method

Logon method used for the gateway server.

**Type:** `NETworkManager.Models.RemoteDesktop.GatewayUserSelectedCredsSource`

**Default:** `Allow me to select later`

**Possible values:**

`Ask for password (NTLM)` (`Userpass`)
`Smart card or Windows Hello for Business` (`Smartcard`)
`Allow me to select later` (`Any`)

:::note

Only available if [Enable gateway server](#enable-gateway-server-1) is enabled.

:::

### Share gateway credentials with remote computer

Share the gateway credentials with the remote computer.

**Type:** `Boolean`

**Default:** `Enabled`

:::note

Only available if [Enable gateway server](#enable-gateway-server-1) is enabled.

:::

### Use gateway credentials

Use credentials to authenticate with the gateway server.

**Type:** `Boolean`

**Default:** `Disabled`

:::note

Only available if [Enable gateway server](#enable-gateway-server-1) is enabled and [Logon method](#logon-method-1) is set to `Ask for password (NTLM)`.

:::

### Username

Username to authenticate with the gateway server.

**Type:** `String`

**Default:** `Empty`

**Example:** `Administrator`

:::note

Only available if [Enable gateway server](#enable-gateway-server-1) is enabled, [Logon method](#logon-method-1) is set to `Ask for password (NTLM)` and [Use gateway credentials](#use-gateway-credentials-1) is enabled.

:::

### Domain

Domain to authenticate with the gateway server. This is optional.

**Type:** `String`

**Default:** `Empty`

**Example:** `BORNTOBEROOT`

:::note

Only available if [Enable gateway server](#enable-gateway-server-1) is enabled, [Logon method](#logon-method-1) is set to `Ask for password (NTLM)` and [Use gateway credentials](#use-gateway-credentials-1) is enabled.

:::

### Password

Password to authenticate with the gateway server.

**Type:** `String`

**Default:** `Empty`

**Example:** `P@ssw0rd`

:::note

Only available if [Enable gateway server](#enable-gateway-server-1) is enabled, [Logon method](#logon-method-1) is set to `Ask for password (NTLM)` and [Use gateway credentials](#use-gateway-credentials-1) is enabled.

:::

:::warning

Passwords are stored in plain text in the profile file unless [Profile file encryption](../faq/profile-file-encryption) is enabled.

:::

### Remote audio playback

Configure the remote audio playback for the remote desktop connection.

**Type:** `NETworkManager.Models.RemoteDesktop.AudioRedirectionMode`

**Default:** `Play on this computer`

**Possible values:**

- `Play on this computer`
- `Play on remote computer`
- `Do not play`

### Remote audio recording

Configure the remote audio recording for the remote desktop connection.

**Type:** `NETworkManager.Models.RemoteDesktop.AudioCaptureRedirectionMode`

**Default:** `Do not record`

**Possible values:**

- `Record from this computer`
- `Do not record`

### Apply Windows key combinations

Configure the Windows key combinations for the remote desktop connection.

**Type:** `NETworkManager.Models.RemoteDesktop.KeyboardHookMode`

**Default:** `On the remote computer`

**Possible values:**

- `On this computer`
- `On the remote computer`

### Redirect clipboard

Configure the clipboard redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Enabled`

### Redirect devices

Configure the device redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Redirect drives

Configure the drive redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Redirect ports

Configure the port redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Redirect smartcards

Configure the smartcard redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Redirect printers

Configure the printer redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Persistent bitmap caching

Configure the persistent bitmap caching for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Reconnect if the connection is dropped

Automatically reconnect if the connection is dropped.

**Type:** `Boolean`

**Default:** `Disabled`

### Network connection type

Configure the network connection type for the remote desktop connection.

**Type:** `NETworkManager.Models.RemoteDesktop.NetworkConnectionType`

**Default:** `Detect connection quality automatically`

**Possible values:**

- `Detect connection quality automatically`
- `Modem (56 kbps)`
- `Low-speed broadband (256 kbps - 2 Mbps)`
- `Satellite (2 Mbps - 16 Mbps with high latency)`
- `High-speed broadband (2 Mbps - 10 Mbps)`
- `WAN (10 Mbps or higher with high latency)`
- `LAN (10 Mbps or higher)`

The options below the connection type (desktop background, font smoothing, desktop composition, show window contents while dragging, menu and window animation, visual styles) are preselected for the selected type and can be changed. They are not used with `Detect connection quality automatically`.

## Settings

### Display

Display setting used for the remote desktop connection.

**Type:** `Boolean` (`RadioButtons`)

**Default:** `Use the current view size as screen size`

**Possible values:**

- `Adjust screen automatically` (Remote Desktop will adjust the screen size automatically when the window is resized.)
- `Use the current view size as screen size` (Remote Desktop will use the current view size as screen size, but will not adjust the screen size automatically when the window is resized.)
- `Fixed screen size` (Remote Desktop uses the fixed screen size selected in the drop-down list below.)
  **Possible values:**
  - `640x480`
  - `800x600`
  - `1024x768`
  - `1280x720`
  - `1280x768`
  - `1280x800`
  - `1280x1024`
  - `1366x768`
  - `1440x900`
  - `1400x1050`
  - `1680x1050`
  - `1920x1080`
- `Custom screen size` (Remote Desktop uses the custom screen size that can be entered in the text fields below, `200` - `8192` pixels.)

:::note

A fixed or custom screen size is multiplied by the scaling of Windows (e.g. `1920x1080` at 150 % is `2880x1620`), so the session is as large on every monitor.

:::

### Color depth

Color depth used for the remote desktop connection.

**Type:** `Integer`

**Default:** `32`

**Possible values:**

- `15`
- `16`
- `24`
- `32`

### Port

Port used for the remote desktop connection.

**Type:** `Integer`

**Default:** `3389`

### View only

Block keyboard and mouse input to the remote session. When enabled, the session can be monitored without interacting with it while the screen keeps updating. The value is inherited in the order Global → Group → Profile. View only mode can also be toggled on the fly via the [tab context menu](#tab-context-menu).

**Type:** `Boolean`

**Default:** `Disabled`

### Credential Security Support Provider

Use the Credential Security Support Provider (CredSSP) protocol to authenticate with the remote computer.

**Type:** `Boolean`

**Default:** `Enabled`

### Authentication level

Authentication level used for the remote desktop connection.

**Type:** `Integer`

**Default:** `2` [Min `0`, Max `3`]

**Possible values:**

- `0` (If server authentication fails, connect to the computer without warning.)
- `1` (If server authentication fails, do not establish a connection.)
- `2` (If server authentication fails, show a warning and allow me to connect or refuse the connection.)
- `3` (No authentication requirement is specified.)

### Enable gateway server

Enable the use of a gateway server for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Server name

Hostname of the gateway server used for the remote desktop connection.

**Type:** `String`

**Default:** `Empty`

**Example:** `gateway.borntoberoot.net`

:::note

Only available if [Enable gateway server](#enable-gateway-server-2) is enabled.

:::

### Bypass for local addresses

Bypass the gateway server for local addresses.

**Type:** `Boolean`

**Default:** `Enabled`

:::note

Only available if [Enable gateway server](#enable-gateway-server-2) is enabled.

:::

### Logon method

Logon method used for the gateway server.

**Type:** `NETworkManager.Models.RemoteDesktop.GatewayUserSelectedCredsSource`

**Default:** `Allow me to select later`

**Possible values:**

`Ask for password (NTLM)` (`Userpass`)
`Smart card or Windows Hello for Business` (`Smartcard`)
`Allow me to select later` (`Any`)

:::note

Only available if [Enable gateway server](#enable-gateway-server-2) is enabled.

:::

### Share gateway credentials with remote computer

Share the gateway credentials with the remote computer.

**Type:** `Boolean`

**Default:** `Enabled`

:::note

Only available if [Enable gateway server](#enable-gateway-server-2) is enabled.

:::

### Remote audio playback

Configure the remote audio playback for the remote desktop connection.

**Type:** `NETworkManager.Models.RemoteDesktop.AudioRedirectionMode`

**Default:** `Play on this computer`

**Possible values:**

- `Play on this computer`
- `Play on remote computer`
- `Do not play`

### Remote audio recording

Configure the remote audio recording for the remote desktop connection.

**Type:** `NETworkManager.Models.RemoteDesktop.AudioCaptureRedirectionMode`

**Default:** `Do not record`

**Possible values:**

- `Record from this computer`
- `Do not record`

### Apply Windows key combinations

Configure the Windows key combinations for the remote desktop connection.

**Type:** `NETworkManager.Models.RemoteDesktop.KeyboardHookMode`

**Default:** `On the remote computer`

**Possible values:**

- `On this computer`
- `On the remote computer`

### Redirect clipboard

Configure the clipboard redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Enabled`

### Redirect devices

Configure the device redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Redirect drives

Configure the drive redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Redirect ports

Configure the port redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Redirect smartcards

Configure the smartcard redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Redirect printers

Configure the printer redirection for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Persistent bitmap caching

Configure the persistent bitmap caching for the remote desktop connection.

**Type:** `Boolean`

**Default:** `Disabled`

### Reconnect if the connection is dropped

Automatically reconnect if the connection is dropped.

**Type:** `Boolean`

**Default:** `Disabled`

### Network connection type

Configure the network connection type for the remote desktop connection.

**Type:** `NETworkManager.Models.RemoteDesktop.NetworkConnectionType`

**Default:** `Detect connection quality automatically`

**Possible values:**

- `Detect connection quality automatically`
- `Modem (56 kbps)`
- `Low-speed broadband (256 kbps - 2 Mbps)`
- `Satellite (2 Mbps - 16 Mbps with high latency)`
- `High-speed broadband (2 Mbps - 10 Mbps)`
- `WAN (10 Mbps or higher with high latency)`
- `LAN (10 Mbps or higher)`

The options below the connection type (desktop background, font smoothing, desktop composition, show window contents while dragging, menu and window animation, visual styles) are preselected for the selected type and can be changed. They are not used with `Detect connection quality automatically`.

## Troubleshooting and limits

- If the connection fails or is closed, the reason is shown in the tab (e.g. host not found, connection timed out, logon failure). Use **Reconnect** in the [tab context menu](#tab-context-menu) to try again.
- The remote computer must allow Remote Desktop connections (**Settings > System > Remote Desktop**) and the firewall must allow TCP port `3389` (or the custom [port](#port-2)). Check it with the [Port Scanner](./port-scanner).
- Remote computers that require Network Level Authentication (NLA, the default on Windows) need [Credential Security Support Provider](#settings) (enabled by default) - don't disable it in the profile or group.
- A certificate warning (the remote computer uses a self-signed certificate) depends on the [Authentication level](#settings).
- Behind a Remote Desktop Gateway, enable the gateway in the profile, group or [settings](#settings) (**Enable gateway server**). The gateway credentials can be shared with the remote computer.
