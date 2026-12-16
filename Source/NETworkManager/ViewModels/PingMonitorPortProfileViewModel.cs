using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using NETworkManager.Models.Network;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.ViewModels;

/// <summary>
/// ViewModel to add or edit a port profile of the Ping Monitor (a name and one port).
/// </summary>
public class PingMonitorPortProfileViewModel : ViewModelBase
{
    private readonly PingMonitorPortProfileInfo _info;
    private readonly bool _isLoading;

    /// <summary>
    /// Initializes a new instance of the <see cref="PingMonitorPortProfileViewModel"/> class.
    /// </summary>
    /// <param name="saveCommand">The action to execute when saving.</param>
    /// <param name="cancelHandler">The action to execute when cancelling.</param>
    /// <param name="isEdited">Indicates whether the port profile is being edited.</param>
    /// <param name="info">The port profile to edit.</param>
    public PingMonitorPortProfileViewModel(Action<PingMonitorPortProfileViewModel> saveCommand,
        Action<PingMonitorPortProfileViewModel> cancelHandler, bool isEdited = false,
        PingMonitorPortProfileInfo info = null)
    {
        _isLoading = true;

        SaveCommand = new RelayCommand(_ => saveCommand(this));
        CancelCommand = new RelayCommand(_ => cancelHandler(this));

        IsEdited = isEdited;

        _info = info ?? new PingMonitorPortProfileInfo();

        // Names of the other port profiles - a name is entered instead of a port, it must be unique
        UsedNames = [.. SettingsManager.Current.PingMonitor_PortProfiles.Where(x => !ReferenceEquals(x, info))
            .Select(x => x.Name)];

        Name = _info.Name;
        Port = info != null ? _info.Port.ToString(CultureInfo.InvariantCulture) : string.Empty;

        _isLoading = false;
    }

    /// <summary>
    /// Gets the names of the other port profiles (the name must be unique).
    /// </summary>
    public List<string> UsedNames { get; }

    /// <summary>
    /// Gets the command to save the port profile.
    /// </summary>
    public ICommand SaveCommand { get; }

    /// <summary>
    /// Gets the command to cancel the operation.
    /// </summary>
    public ICommand CancelCommand { get; }

    /// <summary>
    /// Gets or sets the name of the port profile.
    /// </summary>
    public string Name
    {
        get;
        set
        {
            if (field == value)
                return;

            field = value;

            if (!_isLoading)
                Validate();

            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the port (validated in the view).
    /// </summary>
    public string Port
    {
        get;
        set
        {
            if (field == value)
                return;

            field = value;

            if (!_isLoading)
                Validate();

            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets the port as number ("443" or "443/tcp", validated by PingMonitorPortValidator before it can be saved).
    /// </summary>
    public int PortNumber => PingMonitorPortProfile.TryParsePort(Port, out var port) ? port : 0;

    /// <summary>
    /// Gets or sets a value indicating whether the port profile has changed.
    /// </summary>
    public bool InfoChanged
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
    /// Gets or sets a value indicating whether the port profile is being edited.
    /// </summary>
    public bool IsEdited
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

    private void Validate()
    {
        InfoChanged = _info.Name != Name?.Trim() ||
                      _info.Port.ToString(CultureInfo.InvariantCulture) != Port?.Trim();
    }
}
