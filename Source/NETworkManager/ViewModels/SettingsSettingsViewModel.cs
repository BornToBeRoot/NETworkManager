using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace NETworkManager.ViewModels;

public class SettingsSettingsViewModel : ViewModelBase
{
    #region Variables
    /// <summary>
    /// Gets or sets the action to execute when the associated object is closed.
    /// </summary>    
    public Action CloseAction { get; set; }

    /// <summary>
    /// Indicates whether the settings are currently being loaded to prevent triggering change events during initialization.
    /// </summary>
    private readonly bool _isLoading;

    /// <summary>
    /// Gets or sets the file system path to the settings location.
    /// </summary>    
    public string Location
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                IsLocationChanged = !string.Equals(value, SettingsManager.GetSettingsFolderLocation(),
                    StringComparison.OrdinalIgnoreCase);

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Indicates whether the settings location is managed by a system-wide policy (not if the policy path is invalid
    ///     or not available and the next location is used).
    /// </summary>
    public bool IsLocationManagedByPolicy { get; } =
        !string.IsNullOrWhiteSpace(PolicyManager.Current?.Settings_FolderLocation) &&
        string.Equals(DirectoryHelper.ValidateFolderPath(PolicyManager.Current.Settings_FolderLocation, "Policy-provided",
                nameof(PolicyInfo.Settings_FolderLocation), "next priority"), SettingsManager.GetSettingsFolderLocation(),
            StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets or sets a value indicating whether the location has changed.
    /// </summary>
    public bool IsLocationChanged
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
    /// Indicates whether the current location is the default settings folder location.
    /// </summary>
    public bool IsDefaultLocation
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
    ///     Indicates whether the new location is checked (before the confirmation) or the files are copied to it
    ///     (it can take a while on a network share that is not available); the buttons to change the location are
    ///     disabled meanwhile.
    /// </summary>
    public bool IsChangingLocation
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
    /// Gets or sets a value indicating whether daily backups are enabled.
    /// </summary>
    public bool IsDailyBackupEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Settings_IsDailyBackupEnabled = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the maximum number of backups to keep.
    /// </summary>
    public int MaximumNumberOfBackups
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Settings_MaximumNumberOfBackups = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Backups of the settings that can be restored, newest first.
    /// </summary>
    public ObservableRangeCollection<SettingsBackupInfo> Backups { get; } = [];

    /// <summary>
    ///     Gets or sets the selected backup.
    /// </summary>
    public SettingsBackupInfo SelectedBackup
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
    ///     Gets or sets the selected backups (several can be deleted at once).
    /// </summary>
    public IList SelectedBackups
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

    #endregion

    #region Constructor, LoadSettings

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsSettingsViewModel" /> class and loads the current settings.
    /// </summary>    
    public SettingsSettingsViewModel()
    {
        _isLoading = true;

        LoadSettings();

        _isLoading = false;
    }

    /// <summary>
    /// Load view specific settings.
    /// </summary>
    private void LoadSettings()
    {
        Location = SettingsManager.GetSettingsFolderLocation();
        IsDefaultLocation = string.Equals(Location, SettingsManager.GetDefaultSettingsFolderLocation(), StringComparison.OrdinalIgnoreCase);
        IsDailyBackupEnabled = SettingsManager.Current.Settings_IsDailyBackupEnabled;
        MaximumNumberOfBackups = SettingsManager.Current.Settings_MaximumNumberOfBackups;
    }

    /// <summary>
    ///     Loads the backups (when the page is shown and after creating, deleting or restoring one; there is no folder
    ///     watcher, backups are only changed by the application or by hand).
    /// </summary>
    public async Task LoadBackupsAsync()
    {
        try
        {
            // Reads the version of every backup file
            Backups.ReplaceAll(await Task.Run(SettingsManager.GetBackups));
        }
        catch (Exception)
        {
            // E.g. the folder is not accessible
            Backups.Clear();
        }
    }

    #endregion

    #region ICommands & Actions
    /// <summary>
    /// Gets the command that opens the location folder selection dialog.
    /// </summary>    
    public ICommand BrowseLocationFolderCommand => new RelayCommand(p => BrowseLocationFolderAction());

    /// <summary>
    /// Opens a dialog that allows the user to select a folder location and updates the Location property with the
    /// selected path if the user confirms the selection.
    /// </summary>    
    private void BrowseLocationFolderAction()
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog();

        if (Directory.Exists(Location))
            dialog.SelectedPath = Location;

        var dialogResult = dialog.ShowDialog();

        if (dialogResult == System.Windows.Forms.DialogResult.OK)
            Location = dialog.SelectedPath;
    }

    /// <summary>
    /// Gets the command that opens a location when executed.
    /// </summary>    
    public ICommand OpenLocationCommand => new RelayCommand(_ => OpenLocationAction());

    /// <summary>
    /// Opens the settings folder location in Windows Explorer.
    /// </summary>    
    private static void OpenLocationAction()
    {
        Process.Start("explorer.exe", SettingsManager.GetSettingsFolderLocation());
    }

    /// <summary>
    /// Gets the command that initiates the action to change the location.
    /// </summary>    
    public ICommand ChangeLocationCommand => new RelayCommand(parameter => { _ = ChangeLocationAction(); },
        ChangeLocation_CanExecute);

    /// <summary>
    /// The location is checked before the dialog is opened (can take some seconds, e.g. a network share).
    /// </summary>
    private bool ChangeLocation_CanExecute(object parameter)
    {
        return !DialogHelper.IsAnyDialogOpen() && !IsChangingLocation;
    }

    /// <summary>
    /// Prompts the user to confirm and then changes the location of the settings folder.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private async Task ChangeLocationAction()
    {
        // The location can be edited while it is checked
        var location = Location;

        var message = await GetLocationMessageAsync(Strings.ChangeSettingsLocationMessage,
            Strings.ChangeSettingsLocationUseExistingMessage, location);

        if (message == null)
            return;

        var result = await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
             Strings.ChangeLocationQuestion,
             message,
             ChildWindowIcon.Question,
             Strings.Change);

        if (!result)
            return;

        // Save settings at the current location and copy them to the new location (unless it already contains settings)
        if (!await SaveAndCopySettingsFileTo(location))
            return;

        // Set new location
        if (!await SaveSettingsFolderLocation(location))
            return;

        // Restart the application
        (Application.Current.MainWindow as MainWindow)?.RestartApplication();
    }

    /// <summary>
    /// Gets the command that restores the default location settings asynchronously.
    /// </summary>    
    public ICommand RestoreDefaultLocationCommand => new RelayCommand(parameter => { _ = RestoreDefaultLocationActionAsync(); },
        ChangeLocation_CanExecute);

    /// <summary>
    /// Restores the application's settings folder location to the default path after obtaining user confirmation.
    /// </summary>
    /// <remarks>This method prompts the user to confirm the restoration of the default settings location. If
    /// the user confirms, it saves the current settings, clears any custom location, and restarts the application to
    /// apply the changes. Use this method when you want to revert to the default settings folder and ensure all changes
    /// are properly saved and applied.</remarks>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private async Task RestoreDefaultLocationActionAsync()
    {
        var message = await GetLocationMessageAsync(Strings.RestoreDefaultSettingsLocationMessage,
            Strings.RestoreDefaultSettingsLocationUseExistingMessage, SettingsManager.GetDefaultSettingsFolderLocation());

        if (message == null)
            return;

        var result = await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
            Strings.RestoreDefaultLocationQuestion,
            message,
            ChildWindowIcon.Question,
            Strings.Restore);

        if (!result)
            return;

        // Save settings at the current location and copy them to the default location (unless it already contains
        // settings)
        if (!await SaveAndCopySettingsFileTo(SettingsManager.GetDefaultSettingsFolderLocation()))
            return;

        // Clear custom location to revert to default
        if (!await SaveSettingsFolderLocation(null))
            return;

        // Restart the application
        (Application.Current.MainWindow as MainWindow)?.RestartApplication();
    }

    /// <summary>
    /// Gets the command that resets the application settings to their default values.
    /// </summary>    
    public ICommand ResetSettingsCommand => new RelayCommand(parameter => { _ = ResetSettingsAction(); },
        _ => !DialogHelper.IsAnyDialogOpen());

    /// <summary>
    /// Resets the application settings to their default values.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private async Task ResetSettingsAction()
    {
        var result = await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
           Strings.ResetSettingsQuestion,
           Strings.SettingsAreResetAndApplicationWillBeRestartedMessage,
           ChildWindowIcon.Question,
           Strings.Reset);

        if (!result)
            return;

        // Init default settings (a backup of the current settings is created, saved first to include the latest changes)
        try
        {
            SettingsManager.Save();
            SettingsManager.Reset();
        }
        catch (Exception ex)
        {
            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, ex.Message,
                ChildWindowIcon.Error);

            return;
        }

        // Restart the application
        (Application.Current.MainWindow as MainWindow)?.RestartApplication();
    }

    /// <summary>
    ///     Gets the command that creates a backup of the current settings.
    /// </summary>
    public ICommand CreateBackupCommand => new RelayCommand(_ => { _ = CreateBackupAction(); },
        _ => !DialogHelper.IsAnyDialogOpen());

    /// <summary>
    ///     Creates a backup of the current settings.
    /// </summary>
    private async Task CreateBackupAction()
    {
        try
        {
            SettingsManager.CreateBackup();
        }
        catch (Exception ex)
        {
            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, ex.Message,
                ChildWindowIcon.Error);
        }

        await LoadBackupsAsync();
    }

    /// <summary>
    ///     Gets the command that opens the backup folder.
    /// </summary>
    public ICommand OpenBackupFolderCommand => new RelayCommand(_ => OpenBackupFolderAction());

    /// <summary>
    ///     Opens the backup folder (created if it doesn't exist yet) in Windows Explorer.
    /// </summary>
    private static void OpenBackupFolderAction()
    {
        var folder = SettingsManager.GetSettingsBackupFolderLocation();

        Directory.CreateDirectory(folder);

        Process.Start("explorer.exe", folder);
    }

    /// <summary>
    ///     Gets the command that restores the selected backup.
    /// </summary>
    public ICommand RestoreBackupCommand => new RelayCommand(_ => { _ = RestoreBackupAction(); },
        _ => !DialogHelper.IsAnyDialogOpen() && SelectedBackup != null && SelectedBackups.Count == 1);

    /// <summary>
    ///     Restores the selected backup (after a confirmation) and restarts the application.
    /// </summary>
    private async Task RestoreBackupAction()
    {
        var backup = SelectedBackup;

        var result = await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
            Strings.RestoreBackupQuestion,
            string.Format(Strings.RestoreBackupMessage, DateTimeHelper.DateTimeToFullDateTimeString(backup.Timestamp),
                backup.Version),
            ChildWindowIcon.Question,
            Strings.Restore);

        if (!result)
            return;

        try
        {
            SettingsManager.Restore(backup.FilePath);
        }
        catch (Exception ex)
        {
            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, ex.Message,
                ChildWindowIcon.Error);

            await LoadBackupsAsync();

            return;
        }

        // Restart the application
        (Application.Current.MainWindow as MainWindow)?.RestartApplication();
    }

    /// <summary>
    ///     Gets the command that deletes the selected backups.
    /// </summary>
    public ICommand DeleteBackupCommand => new RelayCommand(_ => { _ = DeleteBackupAction(); },
        _ => !DialogHelper.IsAnyDialogOpen() && SelectedBackups.Count > 0);

    /// <summary>
    ///     Deletes the selected backups (after a confirmation that lists them).
    /// </summary>
    private async Task DeleteBackupAction()
    {
        var backups = SelectedBackups.Cast<SettingsBackupInfo>().ToList();

        var result = await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
            backups.Count == 1 ? Strings.DeleteBackup : string.Format(Strings.DeleteBackupsX, backups.Count),
            (backups.Count == 1 ? Strings.DeleteBackupMessage : Strings.DeleteBackupsMessage) +
            Environment.NewLine + Environment.NewLine +
            DialogHelper.FormatItemList([.. backups.Select(x => DateTimeHelper.DateTimeToFullDateTimeString(x.Timestamp))]),
            ChildWindowIcon.Info,
            Strings.Delete);

        if (!result)
            return;

        try
        {
            foreach (var backup in backups)
                File.Delete(backup.FilePath);
        }
        catch (Exception ex)
        {
            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, ex.Message,
                ChildWindowIcon.Error);
        }

        await LoadBackupsAsync();
    }

    #endregion

    #region Methods
    /// <summary>
    ///     Gets the message of the confirmation dialog when the location is changed: the settings are copied to the new
    ///     location, or the settings it already contains are used.
    /// </summary>
    /// <param name="copyMessage">Message if the settings are copied ({0} current, {1} new location).</param>
    /// <param name="useExistingMessage">Message if the new location already contains settings.</param>
    /// <param name="folderLocation">New location of the settings.</param>
    /// <returns>The message, <c>null</c> if the new location can't be read (an error is shown).</returns>
    private async Task<string> GetLocationMessageAsync(string copyMessage, string useExistingMessage,
        string folderLocation)
    {
        var containsFiles = false;
        string error = null;

        IsChangingLocation = true;

        try
        {
            // Not on the UI thread: a network share that is not available blocks until it times out
            containsFiles = await Task.Run(() => SettingsManager.ContainsSettingsFile(folderLocation));
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }
        finally
        {
            IsChangingLocation = false;
        }

        if (error != null)
        {
            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, error,
                ChildWindowIcon.Error);

            return null;
        }

        var message = containsFiles ? useExistingMessage : copyMessage;

        return string.Format(message, SettingsManager.GetSettingsFolderLocation(), folderLocation);
    }

    /// <summary>
    ///     Saves the settings and copies them to the new location (unless it already contains settings).
    /// </summary>
    /// <param name="folderLocation">New location of the settings.</param>
    /// <returns><c>false</c> if it failed (an error is shown), the location is not changed.</returns>
    private async Task<bool> SaveAndCopySettingsFileTo(string folderLocation)
    {
        string error = null;

        IsChangingLocation = true;

        try
        {
            SettingsManager.Save();

            // Not on the UI thread: a network share that is not available blocks until it times out
            await Task.Run(() => SettingsManager.CopySettingsFileTo(folderLocation));
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }
        finally
        {
            IsChangingLocation = false;
        }

        if (error == null)
            return true;

        await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, error,
            ChildWindowIcon.Error);

        return false;
    }

    /// <summary>
    ///     Stores the location of the settings in the local settings (used after the restart).
    /// </summary>
    /// <param name="folderLocation">New location of the settings, <c>null</c> for the default location.</param>
    /// <returns><c>false</c> if it failed (an error is shown), the location is not changed.</returns>
    private static async Task<bool> SaveSettingsFolderLocation(string folderLocation)
    {
        var previousFolderLocation = LocalSettingsManager.Current.Settings_FolderLocation;

        try
        {
            LocalSettingsManager.Current.Settings_FolderLocation = folderLocation;
            LocalSettingsManager.Save();

            return true;
        }
        catch (Exception ex)
        {
            // E.g. the local settings file is locked: not saved later when the application is closed either
            LocalSettingsManager.Current.Settings_FolderLocation = previousFolderLocation;

            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, ex.Message,
                ChildWindowIcon.Error);

            return false;
        }
    }

    /// <summary>
    /// Sets the location path based on the provided drag-and-drop input.
    /// </summary>
    /// <param name="path">The path to set as the location.</param>
    public void SetLocationPathFromDragDrop(string path)
    {
        Location = path;
    }
    #endregion
}
