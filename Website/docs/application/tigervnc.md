---
sidebar_position: 12
description: "Connect to remote computers via VNC with tabbed sessions and hardware-accelerated Tight encoding."
keywords:
  [
    NETworkManager,
    TigerVNC,
    VNC client,
    remote desktop,
    VNC connection,
    remote access,
    VNC viewer,
  ]
---

# TigerVNC

With **TigerVNC** you can connect to a remote computer via VNC. The integration of TigerVNC with NETworkManager supports tabs and profiles for hosts. The connection can be established via a profile (double-click, Enter key or right-click `Connect`) or directly via the [connection](#connect) dialog.

:::info

Virtual Network Computing (VNC) is a remote display protocol that allows you to control the desktop environment of a computer remotely. VNC uses the Remote Frame Buffer (RFB) protocol to transmit keyboard and mouse events from the client to the server and screen updates from the server to the client. VNC is platform-independent and supports Windows, Linux and macOS.

:::

:::info

TigerVNC is a high-speed version of VNC based on the RealVNC 4 and X.org code bases. TigerVNC started as a next-generation development effort for TightVNC on Unix and Linux platforms, but it split from its parent project in early 2009 so that TightVNC could focus on Windows platforms. TigerVNC supports a variant of Tight encoding that is greatly accelerated by the use of the libjpeg-turbo JPEG codec. See [TigerVNC repository](https://github.com/TigerVNC/tigervnc/) for more details.

:::

:::note

TigerVNC must be installed on the local computer in order to use this feature. You can download the latest version of TigerVNC from the [official website](https://tigervnc.org/).

:::

![TigerVNC](../img/tigervnc.png)

### Tab context menu

Right-clicking a session tab opens a context menu:

| Action        | Description                                            |
| ------------- | ------------------------------------------------------ |
| **Reconnect** | Restart TigerVNC and reconnect to the remote computer. |

## Run command

Open the tool with `tigervnc` or `vnc`. Add a host (validated like the [host](#host) of the connect dialog):

```text
vnc server-01
vnc 10.0.0.20
vnc @server-01
```

A host opens the [connect dialog](#connect) with the host filled in, so the port can be adjusted before connecting. A profile (`@profile`) connects directly with the settings of the profile and its group. `Shift+Enter` behaves like `Enter`.

## Connect

### Host

Host to connect to via VNC. A pasted URL (e.g. `https://borntoberoot.net/docs`) is converted to its host.

**Type:** `String`

**Default:** `Empty`

**Example:**

- `server-01.borntoberoot.net`
- `10.0.0.10`

### Port

TCP port to use for the VNC connection.

**Type:** `Integer` [Min `1`, Max `65535`]

**Default:** [`Settings > Port`](#port-3)

## Profile

### Inherit host from general

Inherit the host from the general settings.

**Type:** `Boolean`

**Default:** `Enabled`

:::note

If this option is enabled, the [Host](#host-1) is overwritten by the host from the general settings and the [Host](#host-1) is disabled.

:::

### Host

Host to connect to via VNC.

**Type:** `String`

**Default:** `Empty`

**Example:**

- `server-01.borntoberoot.net`
- `10.0.0.10`

### Port

TCP port to use for the VNC connection.

**Type:** `Integer` [Min `1`, Max `65535`]

**Default:** `5900`

## Group

### Port

TCP port to use for the VNC connection.

**Type:** `Integer` [Min `1`, Max `65535`]

**Default:** `5900`

## Settings

### File path

Path to the TigerVNC executable.

**Type:** `String`

**Default:** `Empty`

**Example:**

- `C:\path\to\vncviewer-x.x.x.exe`
- `C:\path\to\vncviewer64-x.x.x.exe`

:::note

The `Configure` button opens the TigerVNC application to configure it.

:::

### Port

Default TCP port to use for the VNC connection.

**Type:** `Integer` [Min `1`, Max `65535`]

**Default:** `5900`

## Troubleshooting and limits

- If the [file path](#file-path) of TigerVNC is not configured or the file doesn't exist, the tool shows a message instead of the session, and the run command only opens the tool. Install the TigerVNC viewer (`vncviewer.exe`), configure the path and connect again.
- TigerVNC asks for the password in its own window. Errors (e.g. "Connection refused", an unsupported security type of the server) are shown by TigerVNC as well. NETworkManager waits up to 10 seconds for the TigerVNC window to embed it.
- The VNC server must listen on the [port](#port) (default `5900`) and the firewall must allow it. Check it with the [Port Scanner](./port-scanner).
