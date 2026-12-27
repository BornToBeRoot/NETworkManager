using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Input;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Terminal;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.ViewModels;

public class TerminalSettingsViewModel : ViewModelBase
{
    #region Variables
    private readonly bool _isLoading;

    public string ApplicationFilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Terminal_ApplicationFilePath = value;

            IsConfigured = !string.IsNullOrEmpty(value);

            field = value;
            OnPropertyChanged();
        }
    }

    public string Command
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Terminal_Command = value;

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

            if (!_isLoading)
                SettingsManager.Current.Terminal_AdditionalCommandLine = value;

            field = value;
            OnPropertyChanged();
        }
    }

    public List<ExecutionPolicy> ExecutionPolicies
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = new();

    public ExecutionPolicy ExecutionPolicy
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Terminal_ExecutionPolicy = value;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool IsConfigured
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

    #endregion

    #region Contructor, load settings

    public TerminalSettingsViewModel()
    {
        _isLoading = true;

        LoadSettings();

        _isLoading = false;
    }

    private void LoadSettings()
    {
        ApplicationFilePath = SettingsManager.Current.Terminal_ApplicationFilePath;
        IsConfigured = File.Exists(ApplicationFilePath);
        Command = SettingsManager.Current.Terminal_Command;
        AdditionalCommandLine = SettingsManager.Current.Terminal_AdditionalCommandLine;

        LoadExecutionPolicies();
    }

    private void LoadExecutionPolicies()
    {
        ExecutionPolicies = Enum.GetValues(typeof(ExecutionPolicy)).Cast<ExecutionPolicy>().ToList();
        ExecutionPolicy =
            ExecutionPolicies.FirstOrDefault(x => x == SettingsManager.Current.Terminal_ExecutionPolicy);
    }

    #endregion

    #region ICommands & Actions

    public ICommand BrowseFileCommand => new RelayCommand(_ => BrowseFileAction());

    private void BrowseFileAction()
    {
        var openFileDialog = new OpenFileDialog
        {
            Filter = GlobalStaticConfiguration.ApplicationFileExtensionFilter
        };

        if (openFileDialog.ShowDialog() == DialogResult.OK)
            ApplicationFilePath = openFileDialog.FileName;
    }

    public ICommand ConfigureCommand => new RelayCommand(_ => ConfigureAction(), _ => !DialogHelper.IsAnyDialogOpen());

    private void ConfigureAction()
    {
        _ = Configure();
    }

    #endregion

    #region Methods

    private async Task Configure()
    {
        try
        {
            Process.Start(SettingsManager.Current.Terminal_ApplicationFilePath);
        }
        catch (Exception ex)
        {
            await DialogHelper.ShowMessageAsync(System.Windows.Application.Current.MainWindow, Strings.Error, ex.Message, ChildWindowIcon.Error);
        }
    }

    public void SetFilePathFromDragDrop(string filePath)
    {
        ApplicationFilePath = filePath;

        OnPropertyChanged(nameof(ApplicationFilePath));
    }

    #endregion
}