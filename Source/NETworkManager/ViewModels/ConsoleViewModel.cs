using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Input;
using NETworkManager.Models.Terminal;
using NETworkManager.Settings;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.ViewModels;

/// <summary>
/// ViewModel for adding or editing a console of the Terminal.
/// </summary>
public class ConsoleViewModel : ViewModelBase
{
    private readonly ConsoleInfo _info;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleViewModel"/> class.
    /// </summary>
    /// <param name="saveCommand">The action to execute when saving.</param>
    /// <param name="cancelHandler">The action to execute when cancelling.</param>
    /// <param name="info">The console to edit, null for a new one.</param>
    public ConsoleViewModel(Action<ConsoleViewModel> saveCommand, Action<ConsoleViewModel> cancelHandler,
        ConsoleInfo info = null)
    {
        SaveCommand = new RelayCommand(_ => saveCommand(this));
        CancelCommand = new RelayCommand(_ => cancelHandler(this));

        _info = info ?? new ConsoleInfo();

        // Names of the other consoles - profiles find a console by its name if the ID doesn't exist
        UsedNames = [.. SettingsManager.Current.Terminal_Consoles.Where(x => !ReferenceEquals(x, info))
            .Select(x => x.Name)];

        Name = _info.Name;
        FilePath = _info.FilePath;
        Arguments = _info.Arguments;
    }

    /// <summary>
    /// Gets the names of the other consoles (the name must be unique).
    /// </summary>
    public List<string> UsedNames { get; }

    public ICommand SaveCommand { get; }

    public ICommand CancelCommand { get; }

    public string Name
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(InfoChanged));
        }
    }

    public string FilePath
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(InfoChanged));
        }
    }

    public string Arguments
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(InfoChanged));
        }
    }

    /// <summary>
    /// Gets a value indicating whether the console has changed.
    /// </summary>
    public bool InfoChanged => _info.Name != Name || _info.FilePath != FilePath ||
                               (_info.Arguments ?? string.Empty) != (Arguments ?? string.Empty);

    public ICommand BrowseFileCommand => new RelayCommand(_ => BrowseFileAction());

    private void BrowseFileAction()
    {
        using var openFileDialog = new OpenFileDialog
        {
            Filter = GlobalStaticConfiguration.ApplicationFileExtensionFilter
        };

        if (openFileDialog.ShowDialog() == DialogResult.OK)
            FilePath = openFileDialog.FileName;
    }
}
