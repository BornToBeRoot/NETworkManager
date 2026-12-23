using MahApps.Metro.Controls;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Profiles;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;

namespace NETworkManager.ViewModels;

public class SettingsProfilesViewModel : ViewModelBase
{
    #region Variables

    public Action CloseAction { get; set; }

    private readonly bool _isLoading;

    public string Location
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                IsLocationChanged = !string.Equals(value, ProfileManager.GetProfilesFolderLocation(),
                    StringComparison.OrdinalIgnoreCase);

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Indicates whether the profiles location is managed by a system-wide policy (not if the policy path is invalid
    ///     and the next location is used).
    /// </summary>
    public bool IsLocationManagedByPolicy { get; } =
        !string.IsNullOrWhiteSpace(PolicyManager.Current?.Profiles_FolderLocation) &&
        DirectoryHelper.ValidateFolderPath(PolicyManager.Current.Profiles_FolderLocation, "Policy-provided",
            nameof(PolicyInfo.Profiles_FolderLocation), "next priority") != null;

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
    /// Indicates whether the current location is the default profiles folder location.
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
    /// Gets the collection view of profile files.
    /// </summary>    
    public ICollectionView ProfileFiles
    {
        get;
        private init
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the currently selected profile file information.
    /// </summary>    
    public ProfileFileInfo SelectedProfileFile
    {
        get;
        set
        {
            if (Equals(value, field))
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
                SettingsManager.Current.Profiles_IsDailyBackupEnabled = value;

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
                SettingsManager.Current.Profiles_MaximumNumberOfBackups = value;

            field = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #region Constructor, LoadSettings

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsProfilesViewModel" /> class and loads the current profile files.
    /// </summary>    
    public SettingsProfilesViewModel()
    {
        _isLoading = true;

        ProfileFiles = new CollectionViewSource { Source = ProfileManager.ProfileFiles }.View;
        ProfileFiles.SortDescriptions.Add(
            new SortDescription(nameof(ProfileFileInfo.Name), ListSortDirection.Ascending));

        SelectedProfileFile = ProfileFiles.Cast<ProfileFileInfo>().FirstOrDefault();

        LoadSettings();

        _isLoading = false;
    }

    /// <summary>
    /// Load view specific settings.
    /// </summary>
    private void LoadSettings()
    {
        Location = ProfileManager.GetProfilesFolderLocation();
        IsDefaultLocation = string.Equals(Location, ProfileManager.GetDefaultProfilesFolderLocation(), StringComparison.OrdinalIgnoreCase);
        IsDailyBackupEnabled = SettingsManager.Current.Profiles_IsDailyBackupEnabled;
        MaximumNumberOfBackups = SettingsManager.Current.Profiles_MaximumNumberOfBackups;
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
    /// Gets the command that initiates the action to change the location.
    /// </summary>    
    public ICommand OpenLocationCommand => new RelayCommand(_ => OpenLocationAction());

    private static void OpenLocationAction()
    {
        Process.Start("explorer.exe", ProfileManager.GetProfilesFolderLocation());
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
    /// Prompts the user to confirm and then changes the location of the profiles folder.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private async Task ChangeLocationAction()
    {
        // The location can be edited while it is checked
        var location = Location;

        var message = await GetLocationMessageAsync(Strings.ChangeProfilesLocationMessage,
            Strings.ChangeProfilesLocationUseExistingMessage, location);

        if (message == null)
            return;

        var result = await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
             Strings.ChangeLocationQuestion,
             message,
             ChildWindowIcon.Question,
             Strings.Change);

        if (!result)
            return;

        // Save profiles at the current location and copy them to the new location (unless it already contains profiles)
        if (!await SaveAndCopyProfileFilesTo(location))
            return;

        // Set new location in SettingsInfo
        if (!await SaveProfilesFolderLocation(location))
            return;

        // Restart the application
        (Application.Current.MainWindow as MainWindow)?.RestartApplication();
    }

    /// <summary>
    /// Gets the command that restores the default location.
    /// </summary>    
    public ICommand RestoreDefaultLocationCommand => new RelayCommand(parameter => { _ = RestoreDefaultLocationActionAsync(); },
        ChangeLocation_CanExecute);

    /// <summary>
    /// Restores the profiles folder location to the default path after obtaining user confirmation.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private async Task RestoreDefaultLocationActionAsync()
    {
        var message = await GetLocationMessageAsync(Strings.RestoreDefaultProfilesLocationMessage,
            Strings.RestoreDefaultProfilesLocationUseExistingMessage, ProfileManager.GetDefaultProfilesFolderLocation());

        if (message == null)
            return;

        var result = await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
            Strings.RestoreDefaultLocationQuestion,
            message,
            ChildWindowIcon.Question,
            Strings.Restore);

        if (!result)
            return;

        // Save profiles at the current location and copy them to the default location (unless it already contains
        // profiles)
        if (!await SaveAndCopyProfileFilesTo(ProfileManager.GetDefaultProfilesFolderLocation()))
            return;

        // Clear custom location to revert to default
        if (!await SaveProfilesFolderLocation(null))
            return;

        // Restart the application
        (Application.Current.MainWindow as MainWindow)?.RestartApplication();
    }

    /// <summary>
    ///     Gets the message of the confirmation dialog when the location is changed: the profile files are copied to the
    ///     new location, or the profile files it already contains are used.
    /// </summary>
    /// <param name="copyMessage">Message if the profile files are copied ({0} current, {1} new location).</param>
    /// <param name="useExistingMessage">Message if the new location already contains profile files.</param>
    /// <param name="folderLocation">New location of the profiles.</param>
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
            containsFiles = await Task.Run(() => ProfileManager.ContainsProfileFiles(folderLocation));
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

        return string.Format(message, ProfileManager.GetProfilesFolderLocation(), folderLocation);
    }

    /// <summary>
    ///     Saves the profiles and copies the profile files to the new location (unless it already contains profiles).
    /// </summary>
    /// <param name="folderLocation">New location of the profiles.</param>
    /// <returns><c>false</c> if it failed (an error is shown), the location is not changed.</returns>
    private async Task<bool> SaveAndCopyProfileFilesTo(string folderLocation)
    {
        string error = null;

        IsChangingLocation = true;

        try
        {
            ProfileManager.Save();

            // Not on the UI thread: a network share that is not available blocks until it times out
            await Task.Run(() => ProfileManager.CopyProfileFilesTo(folderLocation));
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
    ///     Stores the location of the profiles in the settings and saves them (otherwise a failing save when the application
    ///     is closed is only logged and the old location is used after the restart).
    /// </summary>
    /// <param name="folderLocation">New location of the profiles, <c>null</c> for the default location.</param>
    /// <returns><c>false</c> if it failed (an error is shown), the location is not changed.</returns>
    private static async Task<bool> SaveProfilesFolderLocation(string folderLocation)
    {
        var previousFolderLocation = SettingsManager.Current.Profiles_FolderLocation;

        try
        {
            SettingsManager.Current.Profiles_FolderLocation = folderLocation;
            SettingsManager.Save();

            return true;
        }
        catch (Exception ex)
        {
            SettingsManager.Current.Profiles_FolderLocation = previousFolderLocation;

            await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error, ex.Message,
                ChildWindowIcon.Error);

            return false;
        }
    }

    public ICommand AddProfileFileCommand => new RelayCommand(async _ => await AddProfileFileAction().ConfigureAwait(false),
        _ => !DialogHelper.IsAnyDialogOpen());

    private async Task AddProfileFileAction()
    {
        var profileName = string.Empty;

        var childWindow = new ProfileFileChildWindow();

        var childWindowViewModel = new ProfileFileViewModel(instance =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;

            profileName = instance.Name;

            ProfileManager.CreateEmptyProfileFile(instance.Name);
        }, _ =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;
        });

        childWindow.Title = Strings.AddProfileFile;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.Current.IsChildWindowOpen = true;

        await Application.Current.MainWindow.ShowChildWindowAsync(childWindow);

        // Re-select the profile file
        if (string.IsNullOrEmpty(profileName))
            return;

        SelectedProfileFile = ProfileFiles.Cast<ProfileFileInfo>()
            .FirstOrDefault(p => p.Name.Equals(profileName, StringComparison.OrdinalIgnoreCase));

        // Ask the user if they want to enable encryption for the new profile file
        var result = await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
            Strings.EnableEncryptionQuestion,
            Strings.EnableEncryptionForProfileFileMessage);

        if (result)
            EnableEncryptionAction();
    }

    public ICommand EditProfileFileCommand => new RelayCommand(async _ => await EditProfileFileAction().ConfigureAwait(false),
        _ => !DialogHelper.IsAnyDialogOpen());

    private async Task EditProfileFileAction()
    {
        var profileName = string.Empty;

        var childWindow = new ProfileFileChildWindow();

        var childWindowViewModel = new ProfileFileViewModel(instance =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;

            profileName = instance.Name;

            ProfileManager.RenameProfileFile(SelectedProfileFile, instance.Name);
        }, _ =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;
        }, SelectedProfileFile);

        childWindow.Title = Strings.EditProfileFile;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.Current.IsChildWindowOpen = true;

        await Application.Current.MainWindow.ShowChildWindowAsync(childWindow);

        // Re-select the profile file
        if (string.IsNullOrEmpty(profileName))
            return;

        SelectedProfileFile = ProfileFiles.Cast<ProfileFileInfo>()
            .FirstOrDefault(p => p.Name.Equals(profileName, StringComparison.OrdinalIgnoreCase));
    }

    public ICommand DeleteProfileFileCommand =>
        new RelayCommand(async _ => await DeleteProfileFileAction().ConfigureAwait(false), DeleteProfileFile_CanExecute);

    private bool DeleteProfileFile_CanExecute(object obj)
    {
        return !DialogHelper.IsAnyDialogOpen() && ProfileFiles.Cast<ProfileFileInfo>().Count() > 1;
    }

    private async Task DeleteProfileFileAction()
    {
        // The profile file the dialog is opened for
        var profileFile = SelectedProfileFile;

        var result = await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
            Strings.DeleteProfileFile,
            string.Format(Strings.DeleteProfileFileXMessage, profileFile.Name),
            ChildWindowIcon.Info,
            Strings.Delete);

        if (!result)
            return;

        ProfileManager.DeleteProfileFile(profileFile);

        // Select the first profile file
        SelectedProfileFile = ProfileFiles.Cast<ProfileFileInfo>().FirstOrDefault();
    }

    public ICommand EnableEncryptionCommand => new RelayCommand(async _ => await EnableEncryptionAction().ConfigureAwait(false),
        _ => !DialogHelper.IsAnyDialogOpen());

    private async Task EnableEncryptionAction()
    {
        // The profile file the dialogs are opened for
        var profileFile = SelectedProfileFile;

        // Show encryption disclaimer
        if (!await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
             Strings.Disclaimer,
             Strings.ProfileEncryptionDisclaimer))
            return;

        var childWindow = new CredentialsSetPasswordChildWindow();

        var childWindowViewModel = new CredentialsSetPasswordViewModel(async instance =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;
            try
            {
                ProfileManager.EnableEncryption(profileFile, instance.Password);
            }
            catch (Exception ex)
            {
                await DialogHelper.ShowMessageAsync(Application.Current.MainWindow,
                    Strings.EncryptionError,
                    $"{Strings.EncryptionErrorMessage}\n\n{ex.Message}",
                    ChildWindowIcon.Error).ConfigureAwait(false);
            }
        }, _ =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;
        });

        childWindow.Title = Strings.SetMasterPassword;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.Current.IsChildWindowOpen = true;

        await Application.Current.MainWindow.ShowChildWindowAsync(childWindow);

        // Re-select the profile file
        SelectedProfileFile = ProfileFiles.Cast<ProfileFileInfo>()
            .FirstOrDefault(p => p.Name.Equals(profileFile.Name, StringComparison.OrdinalIgnoreCase));
    }

    public ICommand ChangeMasterPasswordCommand => new RelayCommand(async _ => await ChangeMasterPasswordAction().ConfigureAwait(false),
        _ => !DialogHelper.IsAnyDialogOpen());

    private async Task ChangeMasterPasswordAction()
    {
        var profileName = SelectedProfileFile.Name;

        var childWindow = new CredentialsChangePasswordChildWindow();

        var childWindowViewModel = new CredentialsChangePasswordViewModel(async instance =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;

            try
            {
                ProfileManager.ChangeMasterPassword(SelectedProfileFile, instance.Password, instance.NewPassword);
            }
            catch (CryptographicException)
            {
                await DialogHelper.ShowMessageAsync(Application.Current.MainWindow,
                    Strings.WrongPassword,
                    Strings.WrongPasswordDecryptionFailedMessage,
                    ChildWindowIcon.Error).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                await DialogHelper.ShowMessageAsync(Application.Current.MainWindow,
                    Strings.DecryptionError,
                    $"{Strings.DecryptionErrorMessage}\n\n{ex.Message}",
                    ChildWindowIcon.Error).ConfigureAwait(false);
            }
        }, _ =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;
        });

        childWindow.Title = Strings.ChangeMasterPassword;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.Current.IsChildWindowOpen = true;

        await Application.Current.MainWindow.ShowChildWindowAsync(childWindow);

        // Re-select the profile file
        if (string.IsNullOrEmpty(profileName))
            return;

        SelectedProfileFile = ProfileFiles.Cast<ProfileFileInfo>()
            .FirstOrDefault(p => p.Name.Equals(profileName, StringComparison.OrdinalIgnoreCase));
    }

    public ICommand DisableEncryptionCommand => new RelayCommand(async _ => await DisableEncryptionAction().ConfigureAwait(false),
        _ => !DialogHelper.IsAnyDialogOpen());

    private async Task DisableEncryptionAction()
    {
        var profileName = SelectedProfileFile.Name;

        var childWindow = new CredentialsPasswordChildWindow();

        var childWindowViewModel = new CredentialsPasswordViewModel(async instance =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;

            try
            {
                ProfileManager.DisableEncryption(SelectedProfileFile, instance.Password);
            }
            catch (CryptographicException)
            {
                await DialogHelper.ShowMessageAsync(Application.Current.MainWindow,
                    Strings.WrongPassword,
                    Strings.WrongPasswordDecryptionFailedMessage,
                    ChildWindowIcon.Error).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                await DialogHelper.ShowMessageAsync(Application.Current.MainWindow,
                    Strings.DecryptionError,
                    $"{Strings.DecryptionErrorMessage}\n\n{ex.Message}",
                    ChildWindowIcon.Error).ConfigureAwait(false);
            }

        }, _ =>
            {
                childWindow.IsOpen = false;
                ConfigurationManager.Current.IsChildWindowOpen = false;
            });

        childWindow.Title = Strings.MasterPassword;

        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.Current.IsChildWindowOpen = true;

        await Application.Current.MainWindow.ShowChildWindowAsync(childWindow);

        // Re-select the profile file
        if (string.IsNullOrEmpty(profileName))
            return;

        SelectedProfileFile = ProfileFiles.Cast<ProfileFileInfo>()
            .FirstOrDefault(p => p.Name.Equals(profileName, StringComparison.OrdinalIgnoreCase));
    }

    #endregion

    #region Methods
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
