using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;
using NETworkManager.Models.Terminal;
using NETworkManager.Settings;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.ViewModels;

public class TerminalConnectViewModel : ViewModelBase
{
    public TerminalConnectViewModel(Action<TerminalConnectViewModel> connectCommand,
        Action<TerminalConnectViewModel> cancelHandler, string host = null, ConsoleInfo console = null)
    {
        ConnectCommand = new RelayCommand(_ => connectCommand(this));
        CancelCommand = new RelayCommand(_ => cancelHandler(this));

        if (!string.IsNullOrEmpty(host))
        {
            Host = host;
            EnableRemoteConsole = true;
        }

        Consoles = [.. SettingsManager.Current.Terminal_Consoles];

        HostHistoryView = CollectionViewSource.GetDefaultView(SettingsManager.Current.Terminal_HostHistory);

        LoadSettings();

        // A host needs PowerShell, also if another console is the default
        Console = console ?? ConsoleManager.GetDefault(Consoles, !string.IsNullOrEmpty(host));
    }

    public ICommand ConnectCommand { get; }
    public ICommand CancelCommand { get; }

    public List<ConsoleInfo> Consoles { get; }

    /// <summary>
    ///     Selected console. Remote console, command and execution policy are only available for PowerShell.
    /// </summary>
    public ConsoleInfo Console
    {
        get;
        set
        {
            if (value == field)
                return;

            // The additional command line of the settings is for PowerShell, keep a changed one
            if (value is { IsPowerShell: false } &&
                AdditionalCommandLine == SettingsManager.Current.Terminal_AdditionalCommandLine)
                AdditionalCommandLine = null;
            else if (value is { IsPowerShell: true } && field is not { IsPowerShell: true } &&
                     string.IsNullOrEmpty(AdditionalCommandLine))
                AdditionalCommandLine = SettingsManager.Current.Terminal_AdditionalCommandLine;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsPowerShell));
            OnPropertyChanged(nameof(UseRemoteConsole));
        }
    }

    public bool IsPowerShell => Console is { IsPowerShell: true };

    /// <summary>
    ///     The remote console is enabled and supported by the selected console.
    /// </summary>
    public bool UseRemoteConsole => EnableRemoteConsole && IsPowerShell;

    public bool EnableRemoteConsole
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(UseRemoteConsole));
        }
    }

    public string Host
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

    public ICollectionView HostHistoryView { get; }

    public string Command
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

    public string AdditionalCommandLine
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

    public List<ExecutionPolicy> ExecutionPolicies
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = [];

    public ExecutionPolicy ExecutionPolicy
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

    private void LoadSettings()
    {
        Command = SettingsManager.Current.Terminal_Command;
        AdditionalCommandLine = SettingsManager.Current.Terminal_AdditionalCommandLine;

        ExecutionPolicies = Enum.GetValues(typeof(ExecutionPolicy)).Cast<ExecutionPolicy>().ToList();
        ExecutionPolicy =
            ExecutionPolicies.FirstOrDefault(x => x == SettingsManager.Current.Terminal_ExecutionPolicy);
    }
}