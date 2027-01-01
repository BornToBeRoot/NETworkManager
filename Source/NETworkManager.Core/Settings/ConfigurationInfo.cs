using System;
using NETworkManager.Models;
using NETworkManager.Utilities;

namespace NETworkManager.Settings;

/// <summary>
///     Runtime state of the application shared across windows, views and dialogs: the environment (administrator,
///     portable), notes for the start and the state of the UI (tab counts, open dialogs, profile manager). Information
///     about the application itself (version, path, name) is in <see cref="AssemblyManager" />.
/// </summary>
public class ConfigurationInfo : PropertyChangedBase
{
    #region Constructor

    /// <summary>
    ///     Create a new instance of <see cref="ConfigurationInfo" /> with static configuration.
    /// </summary>
    public ConfigurationInfo(bool isAdmin, bool isPortable)
    {
        IsAdmin = isAdmin;
        IsPortable = isPortable;
    }

    #endregion

    #region Static properties set at startup

    /// <summary>
    ///     Indicates that the application is running as administrator.
    /// </summary>
    public bool IsAdmin { get; }

    /// <summary>
    ///     Indicates if the application is running in portable mode.
    /// </summary>
    public bool IsPortable { get; }

    #endregion

    #region Dynamic properties set at runtime

    /// <summary>
    ///     Shows a reset notice if the settings were corrupted and reset.
    /// </summary>
    public bool ShowSettingsResetNoteOnStartup { get; set; }

    /// <summary>
    ///     Time of the backup the settings were restored from because the settings file couldn't be read (shows a note).
    /// </summary>
    public DateTime? SettingsRestoredFromBackup { get; set; }

    /// <summary>
    ///     Shows a note if the local settings (with a custom location of the settings) couldn't be read.
    /// </summary>
    public bool ShowLocalSettingsNoteOnStartup { get; set; }

    /// <summary>
    ///     Location of the settings (policy or custom) that was not available at startup, the next location is used (shows
    ///     a note).
    /// </summary>
    public string UnavailableSettingsFolderLocation { get; set; }

    /// <summary>
    ///     Currently selected application.
    /// </summary>
    public ApplicationName CurrentApplication { get; set; } = Models.ApplicationName.None;

    public int IPScannerTabCount
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int PortScannerTabCount
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int TracerouteTabCount
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int DNSLookupTabCount
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int RemoteDesktopTabCount
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool IsRemoteDesktopWindowDragging
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int TerminalTabCount
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool IsTerminalWindowDragging
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int PuTTYTabCount
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool IsPuTTYWindowDragging
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int TigerVNCTabCount
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool IsTigerVNCWindowDragging
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int WebConsoleTabCount
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool IsWebConsoleWindowDragging
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int SNMPTabCount
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int SNTPLookupTabCount
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int SubnetCalculatorTabCount
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int RDAPTabCount
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int WhoisTabCount
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    public int IPGeolocationTabCount
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Indicates if the profile manager is enabled.
    /// </summary>
    public bool ProfileManagerIsEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Indicates if the profile manager should show an unlock option.
    /// </summary>
    public bool ProfileManagerShowUnlock
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Error message if the profile manager is not enabled.
    /// </summary>
    public string ProfileManagerErrorMessage
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = string.Empty;

    /// <summary>
    ///     Indicates if the context menu of a tab of the Terminal is open (the console must not take the focus).
    /// </summary>
    public bool IsTerminalTabContextMenuOpen
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Indicates if a profile filter popup is open.
    /// </summary>
    public bool IsProfileFilterPopupOpen
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Indicates if there may be an airspace issue that needs to be fixed.
    /// </summary>
    public bool FixAirspace
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Show a screenshot of the view while <see cref="FixAirspace" /> is set. Not possible if a dialog is already
    ///     visible, it would be part of the screenshot.
    /// </summary>
    public bool FixAirspaceUseScreenshot
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = true;

    #endregion
}