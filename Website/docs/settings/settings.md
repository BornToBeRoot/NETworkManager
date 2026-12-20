---
sidebar_position: 10
description: "Configure where NETworkManager stores its settings files. Manage settings file location and portable vs. installed deployment paths."
keywords: [NETworkManager, settings location, settings file, configuration storage, settings management]
---

# Settings

### Location

Folder where the application settings are stored.

If the drive or network share of the location is not available at startup (e.g. a mapped drive when running as administrator), the next location (policy, custom, default) is used until the next start and a note is shown. The folder of the profiles can't be used.

- **Change**: Changes the location (shown after a new folder is entered) and restarts the application. The settings and their backups are copied to the new location, unless it already contains settings, which are used then (with their own backups). The confirmation shows which of the two happens. The files at the old location are kept.
- **Restore default location**: Changes back to the default location, the same way.
- **Open location**: Opens the folder in Windows Explorer.

The location can't be changed in the portable version.

**Type**: `String`

**Default**:

| Version        | Path                                              |
| -------------- | ------------------------------------------------- |
| Setup / Archive | `%UserProfile%\Documents\NETworkManager\Settings` |
| Portable       | `<APP_FOLDER>\Settings`                           |

<details className="alert alert--info">
<summary>System-Wide Policy</summary>

This setting can be controlled by administrators using a system-wide policy. See [System-Wide Policies](../system-wide-policies.md) for more information.

**Policy Property:** `Settings_FolderLocation`

**Values:**

- Absolute path (e.g., `C:\\Path\\To\\Settings`)
- Path with environment variables (e.g., `%UserProfile%\\NETworkManager\\Settings`)
- UNC path (e.g., `\\\\server\\share$\\NETworkManager\\Settings`)
- Omit the property to allow the default location logic to apply (portable vs. non-portable)

**Example:**

```json
{
  "Settings_FolderLocation": "%UserProfile%\\NETworkManager\\Settings"
}
```

</details>

:::note

**Recommendation**  
It is strongly recommended to regularly back up your settings files.

**Automatic backups**  
NETworkManager automatically creates a backup of the settings files before applying any changes. See [Create daily backup](#create-daily-backup) and [Maximum number of backups](#maximum-number-of-backups) for configuration options.

- Location: `Backups` subfolder of the [Location](#location)
- Naming: timestamped (e.g. `yyyyMMddHHmmss_Settings.json`)
- Frequency: **once per day** at most (even if multiple changes occur), and before an update
- Retention: keeps the **10 most recent backups** (default)

A settings file that can't be read is kept as `yyyyMMddHHmmss_corrupted_Settings.json` in the [Location](#location).

**Restoring settings**

Restore a backup from the list of [Backups](#backups). If the settings file is damaged, the newest usable backup is restored automatically at startup.

:::

### Create daily backup

Create a daily backup of the application settings before applying any changes.

**Type**: `Boolean`

**Default:** `Enabled`

:::note

Backups are stored in the `Settings\Backups` subfolder. See [Location](#location) for more details.

Backups are created at most once per day, even if multiple changes occur.

:::

### Maximum number of backups

Maximum number of backups to keep (daily backups, backups before an update and backups created manually). Older backups will be deleted automatically once a new backup is created.

**Type:** `Integer` [Min `1`, Max `365`]

**Default:** `10`

### Backups

List of the backups of the settings, newest first. Only backups that can be used by this version are listed (not older than the last required release and not newer than the application).

- **Create backup**: Saves the settings and creates a backup. It counts towards the [Maximum number of backups](#maximum-number-of-backups).
- **Open folder**: Opens the `Backups` subfolder of the [Location](#location).

Right-click on a backup:

- **Restore...** (or double-click): Replaces the settings with the backup and restarts the application. A backup of the current settings is created first. The location of the profiles and the maximum numbers of backups (settings and profiles) are kept.
- **Delete** (`Del`): Deletes the selected backups.

### Reset

Button to reset all application settings to their default values.

:::note

The application will be restarted afterwards.

Profiles are not reset.

:::
