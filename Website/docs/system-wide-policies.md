---
sidebar_position: 7
description: "Configure system-wide policies to enforce NETworkManager settings for all users in enterprise environments."
keywords: [NETworkManager, system-wide policies, enterprise deployment, Group Policy, Intune, SCCM, centralized configuration, IT administration]
---

# System-Wide Policies

The **System-Wide Policies** feature lets administrators enforce specific application settings for all users on a machine. Policy values override any user-specific settings, providing centralized control over application behavior in enterprise environments.

## Overview

Policies are defined in a `config.json` file placed in the application installation directory (the same folder as `NETworkManager.exe`). When this file exists, the application loads the policies at startup and applies them with precedence over user settings.

Users will see a visual indicator in the Settings UI when a setting is controlled by a system-wide policy, showing them the administrator-enforced value and preventing them from changing it.

![System-wide policy indicator](./img/system-wide-policy-indicator.png)

## Configuration File

The `config.json` file uses a simple JSON structure to define policy values. An example file (`config.json.example`) is included in the application installation directory for reference.

**File Location:**
- **Installed version**: `C:\Program Files\NETworkManager\config.json` (or your custom installation path)
- **Portable version**: Same directory as `NETworkManager.exe`

**File Format:**

```json
{
  "Policy_Name1": true,
  "Policy_Name2": "ExampleValue"
}
```

**Example:**

```json
{
  "Appearance_Animations": false,
  "Profiles_FolderLocation": "\\\\Server\\Shared\\NETworkManager\\Profiles",
  "Settings_FolderLocation": "%UserProfile%\\NETworkManager\\Settings",
  "Update_CheckForUpdatesAtStartup": false
}
```

Property names follow the pattern `Section_SettingName` (see each setting's documentation). Ensure values use the correct JSON type (boolean, string, number, etc.).

:::note

- The file must be named exactly `config.json`
- The file must contain valid JSON syntax (comments and a trailing comma are allowed)
- Changes to the file require restarting the application to take effect
- If the file does not exist or contains invalid JSON, it is ignored and user settings apply

:::

## Deployment

For enterprise deployments:

1. **Create the configuration file**:
   - Use the `config.json.example` as a template
   - Rename it to `config.json`
   - Set your desired policy values (the property name for each setting is documented on each setting's page)

2. **Deploy to installation directory**:
   - Place the `config.json` file in the same directory as `NETworkManager.exe`
   - For MSI installations, this is typically `C:\Program Files\NETworkManager\` (the folder and the file are kept on an update)
   - For portable installations, place it next to the executable

3. **Deploy methods**:
   - Group Policy — copy the `config.json` file to the installation directory (use Group Policy preferences or a startup script)
   - Configuration management tools — SCCM/ConfigMgr, Microsoft Intune, Ansible, etc.
   - Scripts and deployment toolkits — PowerShell scripts, PSAppDeployToolkit (recommended for scripted MSI/App deployments)
   - Manual deployment — hand-copy for small-scale rollouts

4. **Verification**:
   - Launch the application
   - Navigate to the setting you modified (e.g., `Settings` > `Update` > **Check for updates at startup**)
   - Verify the shield icon and the administrator message appear and that the control is disabled
   - Confirm the displayed value matches the policy

:::warning

Ensure the `config.json` file has appropriate permissions so that regular users cannot modify it. On standard installations in `Program Files`, this is automatically enforced by Windows file permissions.

:::

## Troubleshooting

**Policy not being applied:**
- Verify the file is named exactly `config.json` (not `config.json.txt`)
- Check that the JSON syntax is valid (use a JSON validator)
- Confirm the file is in the correct directory (same as `NETworkManager.exe`)
- Ensure the property name matches exactly (see the corresponding setting's documentation for the property name)
- Verify the value has the correct data type (e.g. boolean `true` not string `"true"`)
- Restart the application after creating or modifying the file
- Check the application logs for any error messages related to policy loading

## Future Policies

Additional policy options will be added in future releases to provide more granular control over application behavior. If you have specific requirements for system-wide policies in your organization, please submit a feature request via the [GitHub issue tracker](https://github.com/BornToBeRoot/NETworkManager/issues/new/choose) to help us prioritize new policy options based on user demand.
