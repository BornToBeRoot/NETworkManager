using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using MahApps.Metro.Controls;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Terminal;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;

namespace NETworkManager.ViewModels;

public class TerminalSettingsViewModel : ViewModelBase
{
    #region Variables
    private readonly bool _isLoading;

    /// <summary>
    /// Gets the consoles.
    /// </summary>
    public ICollectionView Consoles { get; }

    public ConsoleInfo SelectedConsole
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

    public IList SelectedConsoles
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    } = new ArrayList();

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

    #endregion

    #region Contructor, load settings

    public TerminalSettingsViewModel()
    {
        _isLoading = true;

        // Own view (not the default view of the collection), sort and selection only apply to the settings
        Consoles = new CollectionViewSource { Source = SettingsManager.Current.Terminal_Consoles }.View;
        Consoles.SortDescriptions.Add(new SortDescription(nameof(ConsoleInfo.Name), ListSortDirection.Ascending));

        SelectConsole(Consoles.Cast<ConsoleInfo>().FirstOrDefault());

        LoadSettings();

        _isLoading = false;
    }

    private void LoadSettings()
    {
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

    public ICommand AddConsoleCommand => new RelayCommand(_ => AddConsoleAction(), _ => !DialogHelper.IsAnyDialogOpen());

    private void AddConsoleAction()
    {
        _ = AddConsole();
    }

    public ICommand DetectConsolesCommand =>
        new RelayCommand(_ => DetectConsolesAction(), _ => !DialogHelper.IsAnyDialogOpen());

    private void DetectConsolesAction()
    {
        _ = DetectConsoles();
    }

    public ICommand EditConsoleCommand => new RelayCommand(_ => EditConsoleAction(), SingleConsole_CanExecute);

    /// <summary>
    /// Checks if exactly one console is selected (e.g. F2 without a selection or with several selected).
    /// </summary>
    private bool SingleConsole_CanExecute(object parameter)
    {
        return !DialogHelper.IsAnyDialogOpen() && SelectedConsole != null && SelectedConsoles.Count == 1;
    }

    private void EditConsoleAction()
    {
        _ = EditConsole();
    }

    public ICommand ConfigureConsoleCommand =>
        new RelayCommand(_ => ConfigureConsoleAction(), SingleConsole_CanExecute);

    private void ConfigureConsoleAction()
    {
        _ = ConfigureConsole();
    }

    public ICommand SetDefaultConsoleCommand =>
        new RelayCommand(_ => SetDefaultConsoleAction(), SingleConsole_CanExecute);

    private void SetDefaultConsoleAction()
    {
        ConsoleManager.SetDefault(SettingsManager.Current.Terminal_Consoles, SelectedConsole);

        SettingsManager.Current.SettingsChanged = true;
    }

    public ICommand DeleteConsoleCommand => new RelayCommand(_ => DeleteConsoleAction(), DeleteConsole_CanExecute);

    /// <summary>
    /// Checks if at least one console is selected and one remains (the Terminal needs one).
    /// </summary>
    private bool DeleteConsole_CanExecute(object parameter)
    {
        return !DialogHelper.IsAnyDialogOpen() && SelectedConsoles.Count > 0 &&
               SelectedConsoles.Count < SettingsManager.Current.Terminal_Consoles.Count;
    }

    private void DeleteConsoleAction()
    {
        _ = DeleteConsole();
    }

    #endregion

    #region Methods

    private Task AddConsole()
    {
        var childWindow = new ConsoleChildWindow();

        childWindow.Title = Strings.AddConsole;

        childWindow.DataContext = new ConsoleViewModel(instance =>
        {
            childWindow.IsOpen = false;

            var consoles = SettingsManager.Current.Terminal_Consoles;
            var console = new ConsoleInfo(Guid.NewGuid(), instance.Name, instance.FilePath, instance.Arguments)
            {
                IsDefault = consoles.Count == 0
            };

            consoles.Add(console);

            SelectConsole(console);
        }, _ => childWindow.IsOpen = false);

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    private Task EditConsole()
    {
        var childWindow = new ConsoleChildWindow();

        var console = SelectedConsole;

        childWindow.Title = Strings.EditConsole;

        childWindow.DataContext = new ConsoleViewModel(instance =>
        {
            childWindow.IsOpen = false;

            var consoles = SettingsManager.Current.Terminal_Consoles;

            // Same ID, profiles that reference the console still find it (also with a new name)
            var editedConsole = new ConsoleInfo(console.Id, instance.Name, instance.FilePath, instance.Arguments)
            {
                IsDefault = console.IsDefault
            };

            consoles[consoles.IndexOf(console)] = editedConsole;

            SelectConsole(editedConsole);
        }, _ => childWindow.IsOpen = false, console);

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    /// <summary>
    /// Starts the console in its own window, to change its properties (e.g. the font).
    /// </summary>
    private async Task ConfigureConsole()
    {
        try
        {
            Process.Start(ConsoleManager.GetFilePath(SelectedConsole))?.Dispose();
        }
        catch (Exception ex)
        {
            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, ex.Message,
                ChildWindowIcon.Error);
        }
    }

    /// <summary>
    /// Deletes the selected consoles (after a confirmation that lists them).
    /// </summary>
    private async Task DeleteConsole()
    {
        var selectedConsoles = SelectedConsoles.Cast<ConsoleInfo>().ToList();

        var result = await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
            selectedConsoles.Count == 1 ? Strings.DeleteConsole : Strings.DeleteConsoles,
            (selectedConsoles.Count == 1 ? Strings.DeleteConsoleMessage : Strings.DeleteConsolesMessage) +
            Environment.NewLine + Environment.NewLine +
            DialogHelper.FormatItemList([.. selectedConsoles.Select(x => x.Name)]),
            ChildWindowIcon.Info,
            Strings.Delete);

        if (!result)
            return;

        var consoles = SettingsManager.Current.Terminal_Consoles;

        foreach (var console in selectedConsoles)
            consoles.Remove(console);

        // The default was deleted
        ConsoleManager.SetDefault(consoles, ConsoleManager.GetDefault(consoles));

        SelectConsole(Consoles.Cast<ConsoleInfo>().FirstOrDefault());
    }

    /// <summary>
    /// Adds the installed consoles that are missing in the list.
    /// </summary>
    private async Task DetectConsoles()
    {
        var consoles = SettingsManager.Current.Terminal_Consoles;
        var missingConsoles = ConsoleManager.GetMissing(consoles, ConsoleManager.Detect());

        foreach (var console in missingConsoles)
        {
            console.Name = ConsoleManager.GetUniqueName(consoles, console.Name);
            consoles.Add(console);
        }

        if (missingConsoles.Count > 0)
        {
            ConsoleManager.SetDefault(consoles, ConsoleManager.GetDefault(consoles));
            SelectConsole(missingConsoles[0]);

            return;
        }

        await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Consoles,
            Strings.NoMissingConsolesFound);
    }

    /// <summary>
    /// Selects a console (also in the list of selected consoles, which the grid applies).
    /// </summary>
    private void SelectConsole(ConsoleInfo console)
    {
        SelectedConsole = console;
        SelectedConsoles = console != null ? new ArrayList { console } : new ArrayList();
    }

    #endregion
}
