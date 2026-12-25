using MahApps.Metro.Controls;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;
using System;
using System.Collections;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;

namespace NETworkManager.ViewModels;

/// <summary>
///     View model of the mDNS Discovery settings: the service type profiles (like the port profiles of the Port
///     Scanner settings).
/// </summary>
public class MDNSDiscoverySettingsViewModel : ViewModelBase
{
    #region Variables

    /// <summary>
    ///     Gets the collection view of the service type profiles.
    /// </summary>
    public ICollectionView ServiceTypeProfiles { get; }

    /// <summary>
    ///     Gets or sets the selected service type profile.
    /// </summary>
    public MDNSServiceTypeProfileInfo SelectedServiceTypeProfile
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
    ///     Gets or sets the selected service type profiles (several can be deleted at once).
    /// </summary>
    public IList SelectedServiceTypeProfiles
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

    #region Constructor

    /// <summary>
    ///     Initializes a new instance of the <see cref="MDNSDiscoverySettingsViewModel" /> class.
    /// </summary>
    public MDNSDiscoverySettingsViewModel()
    {
        // Own view (not the default view of the collection), sort and selection only apply to the settings
        ServiceTypeProfiles = new CollectionViewSource
            { Source = SettingsManager.Current.MDNSDiscovery_ServiceTypeProfiles }.View;
        ServiceTypeProfiles.SortDescriptions.Add(
            new SortDescription(nameof(MDNSServiceTypeProfileInfo.Name), ListSortDirection.Ascending));

        SelectFirstServiceTypeProfile();
    }

    #endregion

    #region ICommand & Actions

    public ICommand AddServiceTypeProfileCommand => new RelayCommand(_ => AddServiceTypeProfileAction(),
        _ => !DialogHelper.IsAnyDialogOpen());

    private void AddServiceTypeProfileAction()
    {
        _ = AddServiceTypeProfile();
    }

    public ICommand EditServiceTypeProfileCommand =>
        new RelayCommand(_ => EditServiceTypeProfileAction(), EditServiceTypeProfile_CanExecute);

    /// <summary>
    ///     Checks if exactly one service type profile is selected (e.g. F2 without a selection or with several).
    /// </summary>
    private bool EditServiceTypeProfile_CanExecute(object parameter)
    {
        return !DialogHelper.IsAnyDialogOpen() &&
               SelectedServiceTypeProfile != null && SelectedServiceTypeProfiles.Count == 1;
    }

    private void EditServiceTypeProfileAction()
    {
        _ = EditServiceTypeProfile();
    }

    public ICommand DeleteServiceTypeProfileCommand =>
        new RelayCommand(_ => DeleteServiceTypeProfileAction(), DeleteServiceTypeProfile_CanExecute);

    /// <summary>
    ///     Checks if at least one service type profile is selected (e.g. Del without a selection).
    /// </summary>
    private bool DeleteServiceTypeProfile_CanExecute(object parameter)
    {
        return !DialogHelper.IsAnyDialogOpen() && SelectedServiceTypeProfiles.Count > 0;
    }

    private void DeleteServiceTypeProfileAction()
    {
        _ = DeleteServiceTypeProfile();
    }

    #endregion

    #region Methods

    private Task AddServiceTypeProfile()
    {
        var childWindow = new MDNSServiceTypeProfileChildWindow();

        var childWindowViewModel = new MDNSServiceTypeProfileViewModel(instance =>
        {
            childWindow.IsOpen = false;

            SettingsManager.Current.MDNSDiscovery_ServiceTypeProfiles.Add(
                new MDNSServiceTypeProfileInfo(instance.Name.Trim(), instance.ServiceTypes.Trim()));
        }, _ =>
        {
            childWindow.IsOpen = false;
        });

        childWindow.Title = Strings.MDNSDiscovery_AddServiceTypeProfile;

        childWindow.DataContext = childWindowViewModel;

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    private Task EditServiceTypeProfile()
    {
        var childWindow = new MDNSServiceTypeProfileChildWindow();

        var profile = SelectedServiceTypeProfile;

        var childWindowViewModel = new MDNSServiceTypeProfileViewModel(instance =>
        {
            childWindow.IsOpen = false;

            // Same ID, kept when the profile is edited
            var editedProfile = new MDNSServiceTypeProfileInfo(instance.Name.Trim(), instance.ServiceTypes.Trim());

            if (profile.Id != Guid.Empty)
                editedProfile.Id = profile.Id;

            // Replaced in one step: the open view changes the name in its input (see MDNSDiscoveryViewModel)
            var profiles = SettingsManager.Current.MDNSDiscovery_ServiceTypeProfiles;
            profiles[profiles.IndexOf(profile)] = editedProfile;

            ReplaceServiceTypeProfileName(profile.Name, editedProfile.Name);
        }, _ =>
        {
            childWindow.IsOpen = false;
        }, profile);

        childWindow.Title = Strings.MDNSDiscovery_EditServiceTypeProfile;

        childWindow.DataContext = childWindowViewModel;

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    /// <summary>
    ///     Deletes the selected service type profiles (after a confirmation that lists them).
    /// </summary>
    private async Task DeleteServiceTypeProfile()
    {
        var profiles = SelectedServiceTypeProfiles.Cast<MDNSServiceTypeProfileInfo>().ToList();

        var result = await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
            profiles.Count == 1
                ? Strings.MDNSDiscovery_DeleteServiceTypeProfile
                : Strings.MDNSDiscovery_DeleteServiceTypeProfiles,
            (profiles.Count == 1
                ? Strings.MDNSDiscovery_DeleteServiceTypeProfileMessage
                : Strings.MDNSDiscovery_DeleteServiceTypeProfilesMessage) +
            Environment.NewLine + Environment.NewLine +
            DialogHelper.FormatItemList([.. profiles.Select(x => x.Name)]),
            ChildWindowIcon.Info,
            Strings.Delete);

        if (!result)
            return;

        foreach (var profile in profiles)
        {
            SettingsManager.Current.MDNSDiscovery_ServiceTypeProfiles.Remove(profile);

            ReplaceServiceTypeProfileName(profile.Name, null);
        }

        SelectFirstServiceTypeProfile();
    }

    /// <summary>
    ///     Replaces the name of a service type profile in the last used input and in the history (otherwise they would
    ///     not be valid anymore).
    /// </summary>
    /// <param name="oldName">Old name of the service type profile.</param>
    /// <param name="newName">New name, null if the service type profile was deleted.</param>
    private static void ReplaceServiceTypeProfileName(string oldName, string newName)
    {
        if (oldName == newName)
            return;

        var serviceType = NamedReferenceInput.ReplaceName(SettingsManager.Current.MDNSDiscovery_ServiceType, oldName,
            newName);

        SettingsManager.Current.MDNSDiscovery_ServiceType = string.IsNullOrWhiteSpace(serviceType)
            ? GlobalStaticConfiguration.MDNSDiscovery_ServiceType
            : serviceType;

        // An entry that is empty now, a single name or * (the list shows them) or a duplicate is removed
        var history = SettingsManager.Current.MDNSDiscovery_ServiceTypeHistory;
        var entries = history.Select(x => NamedReferenceInput.ReplaceName(x, oldName, newName))
            .Where(x => !string.IsNullOrWhiteSpace(x) && x != "*" &&
                        MDNSServiceTypeProfile.FindByName(
                            SettingsManager.Current.MDNSDiscovery_ServiceTypeProfiles, x) == null)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        if (entries.SequenceEqual(history))
            return;

        history.Clear();

        foreach (var entry in entries)
            history.Add(entry);
    }

    /// <summary>
    ///     Selects the first service type profile (also in the list of selected profiles, which the grid applies).
    /// </summary>
    private void SelectFirstServiceTypeProfile()
    {
        SelectedServiceTypeProfile = ServiceTypeProfiles.Cast<MDNSServiceTypeProfileInfo>().FirstOrDefault();
        SelectedServiceTypeProfiles = SelectedServiceTypeProfile != null
            ? new ArrayList { SelectedServiceTypeProfile }
            : new ArrayList();
    }

    #endregion
}
