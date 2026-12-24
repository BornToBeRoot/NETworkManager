using log4net;
using MahApps.Metro.Controls;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models;
using NETworkManager.Models.Export;
using NETworkManager.Models.HostsFileEditor;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;

namespace NETworkManager.ViewModels;

/// <summary>
/// View model for the hosts file editor.
/// </summary>
public class HostsFileEditorViewModel : ViewModelBase
{
    #region Variables

    private static readonly ILog Log = LogManager.GetLogger(typeof(HostsFileEditorViewModel));

    /// <summary>
    /// State of the hosts file when it was loaded (default if loading failed), to detect changes (see <see cref="RefreshIfChanged"/>).
    /// </summary>
    private (DateTime LastWriteTime, long Length) _fileState;

    /// <summary>
    /// End of the last refresh (<see cref="Environment.TickCount64"/>), see <see cref="RefreshIfChanged"/>.
    /// </summary>
    private long _lastRefreshEnd;

    /// <summary>
    /// Indicates whether <see cref="RefreshIfChanged"/> waits to refresh.
    /// </summary>
    private bool _isRefreshPending;

    /// <summary>
    /// Maximum number of entries that are selected again after a refresh (selecting more rows blocks the UI).
    /// </summary>
    private const int MaxEntriesToReselect = 1000;

    /// <summary>
    /// Delays filtering while the user is typing (see <see cref="Search"/>), so a large list is not filtered on
    /// every key press.
    /// </summary>
    private readonly SearchDelay _searchDelay;

    /// <summary>
    /// Gets or sets the search text.
    /// </summary>
    public string Search
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;

            // Filter after a short delay while typing (see _searchDelay)
            _searchDelay.Restart();

            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets the collection of hosts file entries.
    /// </summary>
    public ObservableRangeCollection<HostsFileEntry> Results { get; } = [];

    /// <summary>
    /// Gets the collection view for the hosts file entries.
    /// </summary>
    public ICollectionView ResultsView { get; }

    /// <summary>
    /// Gets or sets the selected hosts file entry.
    /// </summary>
    public HostsFileEntry SelectedResult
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
    /// Gets or sets the list of selected hosts file entries.
    /// </summary>
    public IList SelectedResults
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

    /// <summary>
    /// Indicates whether at least one of the selected entries is enabled (used to show "Disable").
    /// </summary>
    public bool IsAnySelectedEntryEnabled => GetTargetEntries().Any(e => e.IsEnabled);

    /// <summary>
    /// Indicates whether at least one of the selected entries is disabled (used to show "Enable").
    /// </summary>
    public bool IsAnySelectedEntryDisabled => GetTargetEntries().Any(e => !e.IsEnabled);

    /// <summary>
    /// Gets or sets a value indicating whether the view model is modifying an entry.
    /// </summary>
    public bool IsModifying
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
    /// Gets or sets a value indicating whether the view model is currently refreshing.
    /// </summary>
    public bool IsRefreshing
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
    /// Gets the time of the last refresh, null before the first one (shown in the header).
    /// </summary>
    public DateTime? LastRefreshTime
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }


    /// <summary>
    /// Gets or sets a value indicating whether the status message is displayed.
    /// </summary>
    public bool IsStatusMessageDisplayed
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
    /// Gets the status message.
    /// </summary>
    public string StatusMessage
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets the level of the status message (icon and color).
    /// </summary>
    public StatusLevel StatusMessageLevel
    {
        get;
        private set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #region Constructor, LoadSettings

    /// <summary>
    /// Initializes a new instance of the <see cref="HostsFileEditorViewModel"/> class.
    /// </summary>
    public HostsFileEditorViewModel()
    {
        _searchDelay = new SearchDelay(GlobalStaticConfiguration.SearchDispatcherTimerTimeSpan, ApplySearch);

        // Result view + search
        ResultsView = CollectionViewSource.GetDefaultView(Results);
        ResultsView.Filter = o =>
        {
            if (string.IsNullOrEmpty(Search))
                return true;

            if (o is not HostsFileEntry entry)
                return false;

            return entry.IPAddress.IndexOf(Search, StringComparison.OrdinalIgnoreCase) > -1 ||
                   entry.Hostname.IndexOf(Search, StringComparison.OrdinalIgnoreCase) > -1 ||
                   entry.Comment.IndexOf(Search, StringComparison.OrdinalIgnoreCase) > -1;
        };

        // Get hosts file entries
        _ = Refresh();

        // Watch hosts file for changes
        HostsFileEditor.HostsFileChanged += (_, _) =>
        {
            Application.Current.Dispatcher.Invoke(() => { _ = RefreshIfChanged(); });
        };
    }

    #endregion

    #region ICommands & Actions

    /// <summary>
    /// Gets the command to refresh the entries.
    /// </summary>
    public ICommand RefreshCommand => new RelayCommand(parameter => { _ = RefreshAction(); }, Refresh_CanExecute);

    /// <summary>
    /// Checks if the refresh command can be executed.
    /// </summary>
    /// <param name="parameter">The command parameter.</param>
    /// <returns><c>true</c> if the command can be executed; otherwise, <c>false</c>.</returns>
    private bool Refresh_CanExecute(object parameter)
    {
        return !DialogHelper.IsAnyDialogOpen() &&
               !IsRefreshing &&
               !IsModifying;
    }

    /// <summary>
    /// Action to refresh the entries.
    /// </summary>
    private async Task RefreshAction()
    {
        await Refresh(isManual: true);
    }

    /// <summary>
    /// Gets the command to export the entries.
    /// </summary>
    public ICommand ExportCommand => new RelayCommand(parameter => { _ = ExportAction(); }, Export_CanExecute);

    /// <summary>
    /// Checks if the export command can be executed (only with entries in the list).
    /// </summary>
    private bool Export_CanExecute(object parameter) => !DialogHelper.IsAnyDialogOpen() && !ResultsView.IsEmpty;

    /// <summary>
    /// Action to export the entries.
    /// </summary>
    private Task ExportAction()
    {
        var childWindow = new ExportChildWindow();

        // The list can be reloaded while the dialog is open, which replaces the entries
        var selectedEntries = ResultsView.GetSelectedItemsInViewOrder<HostsFileEntry>(SelectedResults);

        var childWindowViewModel = new ExportViewModel(async instance =>
            {
                childWindow.IsOpen = false;

                try
                {
                    // The rows shown in the grid (search / filter) in the order shown (sorting). Copied on the UI thread,
                    // exported in the background
                    var results = instance.ExportAll
                        ? ResultsView.GetItemsInViewOrder<HostsFileEntry>()
                        : selectedEntries;

                    await Task.Run(() => ExportManager.Export(instance.FilePath, instance.FileType, results));
                }
                catch (Exception ex)
                {
                    Log.Error("Error while exporting data as " + instance.FileType, ex);

                    await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error,
                        Strings.AnErrorOccurredWhileExportingTheData + Environment.NewLine +
                        Environment.NewLine + ex.Message, ChildWindowIcon.Error);
                }

                SettingsManager.Current.HostsFileEditor_ExportFileType = instance.FileType;
                SettingsManager.Current.HostsFileEditor_ExportFilePath = instance.FilePath;
            }, _ =>
            {
                childWindow.IsOpen = false;
            }, [
                ExportFileType.Csv, ExportFileType.Xml, ExportFileType.Json
            ], selectedEntries.Count > 0, SettingsManager.Current.HostsFileEditor_ExportFileType,
            SettingsManager.Current.HostsFileEditor_ExportFilePath);

        childWindow.Title = Strings.Export;

        childWindow.DataContext = childWindowViewModel;

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    /// <summary>
    /// Helper to get the target entries for operations (either multi-selection or single selected entry).
    /// </summary>
    private List<HostsFileEntry> GetTargetEntries()
    {
        if (SelectedResults != null && SelectedResults.Count > 1)
            return [.. SelectedResults.Cast<HostsFileEntry>()];

        if (SelectedResult != null)
            return [SelectedResult];

        return [];
    }

    /// <summary>
    /// Gets the command to enable the selected entry.
    /// </summary>
    public ICommand EnableEntryCommand =>
        new RelayCommand(parameter => { _ = EnableEntryAction(); }, ModifyEntry_CanExecute);

    /// <summary>
    /// Action to enable the selected entry or entries.
    /// </summary>
    private async Task EnableEntryAction()
    {
        var entries = GetTargetEntries();

        if (entries.Count == 0)
            return;

        await ModifyAsync(() => HostsFileEditor.EnableEntriesAsync(entries),
            [.. entries.Select(e => ChangeEntry(e, true, e.Comment))]);
    }

    /// <summary>
    /// Gets the command to disable the selected entry.
    /// </summary>
    public ICommand DisableEntryCommand =>
        new RelayCommand(parameter => { _ = DisableEntryAction(); }, ModifyEntry_CanExecute);

    /// <summary>
    /// Action to disable the selected entry or entries.
    /// </summary>
    private async Task DisableEntryAction()
    {
        var entries = GetTargetEntries();

        if (entries.Count == 0)
            return;

        await ModifyAsync(() => HostsFileEditor.DisableEntriesAsync(entries),
            [.. entries.Select(e => ChangeEntry(e, false, e.Comment))]);
    }

    /// <summary>
    /// Gets the command to add a new entry.
    /// </summary>
    public ICommand AddEntryCommand =>
        new RelayCommand(parameter => { _ = AddEntryAction(); }, ModifyEntry_CanExecute);

    /// <summary>
    /// Action to add a new entry.
    /// </summary>
    private async Task AddEntryAction()
    {
        IsModifying = true;

        var childWindow = new HostsFileEditorEntryChildWindow();

        var childWindowViewModel = new HostsFileEditorEntryViewModel(async instance =>
        {
            childWindow.IsOpen = false;

            var newEntry = CreateEntry(instance);

            await ModifyAsync(() => HostsFileEditor.AddEntryAsync(newEntry), [newEntry]);
        }, _ =>
        {
            childWindow.IsOpen = false;

            CancelModify();
        });

        childWindow.Title = Strings.AddEntry;

        childWindow.DataContext = childWindowViewModel;

        await Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    /// <summary>
    /// Gets the command to edit the selected entry or entries.
    /// </summary>
    public ICommand EditEntryCommand =>
        new RelayCommand(parameter => { _ = EditEntryAction(); }, ModifyEntry_CanExecute);

    /// <summary>
    /// Action to edit the selected entry or entries. Multiple entries are edited in bulk
    /// (only the comment can be changed).
    /// </summary>
    private async Task EditEntryAction()
    {
        var entries = GetTargetEntries();

        if (entries.Count == 0)
            return;

        IsModifying = true;

        var childWindow = new HostsFileEditorEntryChildWindow();

        async void OKAction(HostsFileEditorEntryViewModel instance)
        {
            childWindow.IsOpen = false;

            if (instance.IsBulkEdit)
            {
                await ModifyAsync(() => HostsFileEditor.EditCommentAsync(instance.Entries, instance.Comment),
                    [.. instance.Entries.Select(e => ChangeEntry(e, e.IsEnabled, instance.Comment))]);
                return;
            }

            var newEntry = CreateEntry(instance, instance.Entry.LineNumber);

            await ModifyAsync(() => HostsFileEditor.EditEntryAsync(instance.Entry, newEntry), [newEntry]);
        }

        void CancelAction(HostsFileEditorEntryViewModel _)
        {
            childWindow.IsOpen = false;

            CancelModify();
        }

        if (entries.Count > 1)
        {
            childWindow.Title = string.Format(Strings.EditEntriesX, entries.Count);
            childWindow.DataContext = new HostsFileEditorEntryViewModel(OKAction, CancelAction, entries);
        }
        else
        {
            childWindow.Title = Strings.EditEntry;
            childWindow.DataContext = new HostsFileEditorEntryViewModel(OKAction, CancelAction, entries[0], EditMode.Edit);
        }

        await Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    /// <summary>
    /// Gets the command to copy the selected entry.
    /// </summary>
    public ICommand CopyAsEntryCommand =>
        new RelayCommand(parameter => { _ = CopyAsEntryAction(); }, ModifyEntry_CanExecute);

    /// <summary>
    /// Action to copy the selected entry. Opens the entry dialog pre-filled with the values of the
    /// selected entry and adds the new entry directly below it.
    /// </summary>
    private async Task CopyAsEntryAction()
    {
        if (SelectedResult == null)
            return;

        IsModifying = true;

        var childWindow = new HostsFileEditorEntryChildWindow();

        var childWindowViewModel = new HostsFileEditorEntryViewModel(async instance =>
        {
            childWindow.IsOpen = false;

            // Added below the original entry
            var newEntry = CreateEntry(instance, instance.Entry.LineNumber + 1);

            await ModifyAsync(() => HostsFileEditor.AddEntryAsync(newEntry, instance.Entry), [newEntry]);
        }, _ =>
        {
            childWindow.IsOpen = false;

            CancelModify();
        }, SelectedResult, EditMode.Copy);

        childWindow.Title = Strings.CopyEntry;

        childWindow.DataContext = childWindowViewModel;

        await Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    /// <summary>
    /// Gets the command to delete the selected entry.
    /// </summary>
    public ICommand DeleteEntryCommand =>
        new RelayCommand(parameter => { _ = DeleteEntryAction(); }, ModifyEntry_CanExecute);

    /// <summary>
    /// Action to delete the selected entry or entries.
    /// </summary>
    private async Task DeleteEntryAction()
    {
        var entries = GetTargetEntries();

        if (entries.Count == 0)
            return;

        IsModifying = true;

        string message;

        if (entries.Count == 1)
        {
            // Prefixed with "- " like the bulleted list for multiple entries (see DialogHelper.FormatItemList)
            message = string.Format(Strings.DeleteHostsFileEntryMessage, $"- {entries[0].IPAddress}", entries[0].Hostname,
                string.IsNullOrEmpty(entries[0].Comment) ? "" : $"# {entries[0].Comment}");
        }
        else
        {
            message = string.Format(Strings.DeleteHostsFileEntriesMessage, DialogHelper.FormatItemList(entries.Select(e =>
                $"{e.IPAddress} {e.Hostname} {(string.IsNullOrEmpty(e.Comment) ? "" : $"# {e.Comment}")}".TrimEnd())));
        }

        var result = await DialogHelper.ShowConfirmationMessageAsync(
            Application.Current.MainWindow,
            entries.Count == 1 ? Strings.DeleteEntry : string.Format(Strings.DeleteEntriesX, entries.Count),
            message,
            ChildWindowIcon.Info,
            Strings.Delete);

        if (!result)
        {
            CancelModify();
            return;
        }

        // Select nothing, otherwise another entry with the same IP address and hostname would be selected
        await ModifyAsync(() => HostsFileEditor.DeleteEntriesAsync(entries), []);
    }

    /// <summary>
    /// Creates an entry from the values the user entered in the dialog.
    /// </summary>
    /// <param name="instance">View model of the dialog.</param>
    /// <param name="lineNumber">Expected line in the hosts file (to select the entry afterwards), -1 if unknown.</param>
    private static HostsFileEntry CreateEntry(HostsFileEditorEntryViewModel instance, int lineNumber = -1) =>
        new(instance.IsEnabled, instance.IPAddress, instance.Hostname, instance.Comment) { LineNumber = lineNumber };

    /// <summary>
    /// Creates the entry as it is in the hosts file after the change, to select it again.
    /// </summary>
    private static HostsFileEntry ChangeEntry(HostsFileEntry entry, bool isEnabled, string comment) =>
        entry.IsEnabled == isEnabled && entry.Comment == comment
            ? entry
            : new HostsFileEntry(isEnabled, entry.IPAddress, entry.Hostname, comment) { LineNumber = entry.LineNumber };

    /// <summary>
    /// Modifies the hosts file, reloads the entries (also after an error, the list may be outdated) and shows an error
    /// message if it failed.
    /// </summary>
    /// <param name="modify">Function that modifies the hosts file.</param>
    /// <param name="entriesToSelect">Entries to select if it was successful, <see langword="null"/> to keep the
    /// selection.</param>
    private async Task ModifyAsync(Func<Task<HostsFileEntryModifyResult>> modify,
        IReadOnlyList<HostsFileEntry> entriesToSelect = null)
    {
        IsModifying = true;

        HostsFileEntryModifyResult result;

        try
        {
            result = await modify();
        }
        finally
        {
            IsModifying = false;
        }

        _ = Refresh(result == HostsFileEntryModifyResult.Success ? entriesToSelect : null);

        if (result != HostsFileEntryModifyResult.Success)
            await ShowErrorMessageAsync(result);
    }

    /// <summary>
    /// Called when a dialog to modify entries is canceled. Changes of the hosts file are not loaded while it is open.
    /// </summary>
    private void CancelModify()
    {
        IsModifying = false;

        _ = RefreshIfChanged();
    }

    /// <summary>
    /// Gets the command to copy a value of all selected entries, one line per entry.
    /// </summary>
    public ICommand CopySelectedResultsCommand => new RelayCommand(CopySelectedResultsAction);

    private void CopySelectedResultsAction(object parameter)
    {
        Func<HostsFileEntry, string> selector = parameter switch
        {
            "IPAddress" => x => x.IPAddress,
            "Hostname" => x => x.Hostname,
            "Comment" => x => x.Comment,
            _ => null
        };

        if (selector == null)
            return;

        ClipboardHelper.SetClipboard(string.Join(Environment.NewLine,
            ResultsView.GetSelectedItemsInViewOrder<HostsFileEntry>(SelectedResults).Select(selector)));
    }

    /// <summary>
    /// Checks if the entry modification commands can be executed.
    /// </summary>
    private bool ModifyEntry_CanExecute(object obj)
    {
        return ConfigurationManager.Current.IsAdmin &&
               !DialogHelper.IsAnyDialogOpen() &&
               !IsRefreshing &&
               !IsModifying;
    }

    /// <summary>
    /// Shows an error message for the given result.
    /// </summary>
    /// <param name="result">The result of the modification.</param>
    private async Task ShowErrorMessageAsync(HostsFileEntryModifyResult result)
    {
        var message = result switch
        {
            HostsFileEntryModifyResult.ReadError => Strings.HostsFileReadErrorMessage,
            HostsFileEntryModifyResult.WriteError => Strings.HostsFileWriteErrorMessage,
            HostsFileEntryModifyResult.NotFound => Strings.HostsFileEntryNotFoundMessage,
            HostsFileEntryModifyResult.BackupError => Strings.HostsFileBackupErrorMessage,
            _ => Strings.UnkownError
        };

        await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, message,
            ChildWindowIcon.Error);
    }

    /// <summary>
    /// Gets the command to restart the application as administrator.
    /// </summary>
    public ICommand RestartAsAdminCommand => new RelayCommand(parameter => { _ = RestartAsAdminAction(); },
        _ => !DialogHelper.IsAnyDialogOpen());

    /// <summary>
    /// Action to restart the application as administrator.
    /// </summary>
    private async Task RestartAsAdminAction()
    {
        try
        {
            (Application.Current.MainWindow as MainWindow)?.RestartApplication(true);
        }
        catch (Exception ex)
        {
            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, ex.Message,
                ChildWindowIcon.Error);
        }
    }

    /// <summary>
    /// Gets the command to open the hosts file with the system default editor.
    /// </summary>
    public ICommand OpenHostsFileCommand => new RelayCommand(parameter => { _ = OpenHostsFileAction(); },
        _ => !DialogHelper.IsAnyDialogOpen());

    /// <summary>
    /// Opens the hosts file with the system default editor.
    /// Shows an error dialog if the process cannot be started.
    /// </summary>
    private async Task OpenHostsFileAction()
    {
        try
        {
            ExternalProcessStarter.RunProcess(HostsFileEditor.HostsFilePath);
        }
        catch (Exception ex)
        {
            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, ex.Message,
                ChildWindowIcon.Error);
        }
    }

    #endregion

    #region Methods

    /// <summary>
    /// Refreshes the hosts file entries if the file was changed since it was loaded. Not while refreshing or modifying,
    /// this is checked again afterwards.
    /// </summary>
    private async Task RefreshIfChanged()
    {
        if (_isRefreshPending || !IsRefreshNeeded())
            return;

        // Not more often than the refresh interval, e.g. if another program writes many times in a row
        var delay = _lastRefreshEnd + GlobalStaticConfiguration.ApplicationUIRefreshInterval - Environment.TickCount64;

        if (delay > 0)
        {
            _isRefreshPending = true;

            await Task.Delay((int)delay);

            _isRefreshPending = false;

            // Refreshed or modified in the meantime
            if (!IsRefreshNeeded())
                return;
        }

        _ = Refresh();

        bool IsRefreshNeeded() => !IsRefreshing && !IsModifying && HostsFileEditor.GetFileState() != _fileState;
    }

    /// <summary>
    /// Refreshes the hosts file entries.
    /// </summary>
    /// <param name="entriesToSelect">Entries to select afterwards, <see langword="null"/> to keep the selection.</param>
    /// <param name="isManual">Refresh by the user: takes at least the refresh interval, so the refresh button can't be
    /// spammed.</param>
    private async Task Refresh(IReadOnlyList<HostsFileEntry> entriesToSelect = null, bool isManual = false)
    {
        if (IsRefreshing)
            return;

        IsRefreshing = true;

        var isLoaded = false;

        // An error of the last refresh / action is hidden (the refresh icon spins while refreshing)
        IsStatusMessageDisplayed = false;

        // Try 3 times if the hosts file is locked (e.g. by an antivirus or another editor)
        const int attempts = 3;

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            // Wait for 2.5 seconds before another attempt (once, see catch)
            if (attempt > 1)
                await Task.Delay(GlobalStaticConfiguration.ApplicationUIRefreshInterval);

            try
            {
                var (entries, fileState) = isManual && attempt == 1
                    ? await TaskHelper.WithMinimumDurationAsync(() => HostsFileEditor.GetHostsFileEntriesAsync(),
                        GlobalStaticConfiguration.ApplicationUIRefreshInterval)
                    : await HostsFileEditor.GetHostsFileEntriesAsync();

                _fileState = fileState;

                // Replacing the entries clears the selection
                entriesToSelect ??= GetTargetEntries();

                Results.ReplaceAll(entries);

                // Select all of them again, so an action can be repeated. Nothing if there are too many or if one was not
                // found or is hidden by the search, otherwise the action would only apply to a part.
                if (entriesToSelect.Count <= MaxEntriesToReselect)
                {
                    var reloadedEntries = HostsFileContent.Find(entries, entriesToSelect)
                        .Where(ResultsView.Contains).ToList();

                    SelectedResults = reloadedEntries.Count == entriesToSelect.Count
                        ? new ArrayList(reloadedEntries)
                        : new ArrayList();
                }

                isLoaded = true;

                LastRefreshTime = DateTime.Now;

                // The error of a previous attempt
                IsStatusMessageDisplayed = false;

                break;
            }
            catch (Exception ex)
            {
                Log.Error(ex);

                StatusMessage = string.Format(Strings.FailedToLoadHostsFileMessage, ex.Message);

                // The wait is at the start of the next attempt; not after the last one
                if (attempt < attempts)
                    StatusMessage += Environment.NewLine + string.Format(Strings.RetryingInXSecondsDots,
                        (GlobalStaticConfiguration.ApplicationUIRefreshInterval / 1000d).ToString("0.#"));

                // Warning while it is tried again, error after the last attempt
                StatusMessageLevel = attempt < attempts ? StatusLevel.Warning : StatusLevel.Error;
                IsStatusMessageDisplayed = true;
            }
        }

        IsRefreshing = false;
        _lastRefreshEnd = Environment.TickCount64;

        // The file was changed again while it was loaded
        if (isLoaded)
            _ = RefreshIfChanged();
        // Refresh with the next change, also if the same file is back (e.g. it was renamed)
        else
            _fileState = default;
    }

    /// <summary>
    /// Called when a context menu is opened. Updates the selection dependent properties,
    /// because <see cref="SelectedResults"/> is changed in place (no change notification).
    /// </summary>
    public void OnContextMenuOpened()
    {
        OnPropertyChanged(nameof(IsAnySelectedEntryEnabled));
        OnPropertyChanged(nameof(IsAnySelectedEntryDisabled));
    }

    /// <summary>
    /// Called when the view becomes visible.
    /// </summary>
    public void OnViewVisible()
    {
    }

    /// <summary>
    /// Called when the view is hidden.
    /// </summary>
    public void OnViewHide()
    {
    }

    /// <summary>
    /// Gets the command to filter right away (Enter in the search box, see
    /// <see cref="NETworkManager.Utilities.WPF.SearchTextBoxHelper"/>).
    /// </summary>
    public ICommand ApplySearchCommand => _searchDelay.ApplyCommand;

    /// <summary>
    /// Filters with the current <see cref="Search"/> right away.
    /// </summary>
    private void ApplySearch()
    {
        ResultsView.Refresh();
    }

    #endregion
}