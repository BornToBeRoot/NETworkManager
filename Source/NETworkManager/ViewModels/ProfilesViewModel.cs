using NETworkManager.Dialogs;
using NETworkManager.Profiles;
using NETworkManager.Settings;
using NETworkManager.Utilities.WPF;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;

namespace NETworkManager.ViewModels;

public class ProfilesViewModel : ViewModelBase, IProfileManager
{
    #region Constructor

    public ProfilesViewModel()
    {
        ProfileFilterTagsView = CollectionViewSource.GetDefaultView(ProfileFilterTags);
        ProfileFilterTagsView.SortDescriptions.Add(new SortDescription(nameof(ProfileFilterTagsInfo.Name),
            ListSortDirection.Ascending));

        SetGroupsView();

        ProfileManager.OnProfilesUpdated += ProfileManager_OnProfilesUpdated;

        _searchDelay = new SearchDelay(GlobalStaticConfiguration.SearchDispatcherTimerTimeSpan, ApplySearch);
    }

    #endregion

    #region Variables

    private readonly SearchDelay _searchDelay;
    private bool _searchDisabled;

    private bool _isViewActive = true;

    public ICollectionView Groups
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

    private bool _disableProfileRefresh;

    private ProfileInfo _lastSelectedProfileOnRefresh;

    public GroupInfo SelectedGroup
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;

            // Check for null, because a NullReferenceException can occur when a profile file is changed
            // Temporarily disable profile refresh to avoid multiple refreshes and prevent the filter from being reset.
            if (value != null && !_disableProfileRefresh)
            {
                // Set/update tags based on current group
                CreateTags();

                var filter = new ProfileFilterInfo
                {
                    Search = Search,
                    Tags = [.. ProfileFilterTags.Where(x => x.IsSelected).Select(x => x.Name)],
                    TagsFilterMatch = ProfileFilterTagsMatchAny
                        ? ProfileFilterTagsMatch.Any
                        : ProfileFilterTagsMatch.All
                };

                SetProfilesView(filter, value, _lastSelectedProfileOnRefresh);

                IsProfileFilterSet = !string.IsNullOrEmpty(filter.Search) || filter.Tags.Any();
            }
            else
            {
                Profiles = null;
            }

            OnPropertyChanged();
        }
    } = new();

    public ICollectionView Profiles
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

    public ProfileInfo SelectedProfile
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

    public IList SelectedProfiles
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

    public string Search
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;

            // Start searching...
            if (!_searchDisabled)
            {
                IsSearching = true;
                _searchDelay.Restart();
            }

            OnPropertyChanged();
        }
    }

    public bool IsSearching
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

    public bool ProfileFilterIsOpen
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

    public ICollectionView ProfileFilterTagsView { get; }

    private ObservableCollection<ProfileFilterTagsInfo> ProfileFilterTags { get; } = [];

    public bool ProfileFilterTagsMatchAny
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;
            OnPropertyChanged();
        }
    } = GlobalStaticConfiguration.Profile_TagsMatchAny;

    public bool ProfileFilterTagsMatchAll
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

    public bool IsProfileFilterSet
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

    #region Commands & Actions

    public ICommand AddGroupCommand => new RelayCommand(_ => AddGroupAction(), _ => !DialogHelper.IsAnyDialogOpen());

    private void AddGroupAction()
    {
        _ = ProfileDialogManager.ShowAddGroupDialog(Application.Current.MainWindow, this);
    }

    public ICommand EditGroupCommand => new RelayCommand(_ => EditGroupAction(), _ => !DialogHelper.IsAnyDialogOpen());

    private void EditGroupAction()
    {
        _ = ProfileDialogManager.ShowEditGroupDialog(Application.Current.MainWindow, this, SelectedGroup);
    }

    public ICommand DeleteGroupCommand => new RelayCommand(_ => DeleteGroupAction(),
        _ => !DialogHelper.IsAnyDialogOpen());

    private void DeleteGroupAction()
    {
        _ = ProfileDialogManager.ShowDeleteGroupDialog(Application.Current.MainWindow, this, SelectedGroup);
    }

    public ICommand AddProfileCommand => new RelayCommand(_ => AddProfileAction(),
        _ => !DialogHelper.IsAnyDialogOpen());

    private void AddProfileAction()
    {
        _ = ProfileDialogManager.ShowAddProfileDialog(Application.Current.MainWindow, this, null, SelectedGroup?.Name);
    }

    public ICommand EditProfileCommand => new RelayCommand(_ => EditProfileAction(), EditProfile_CanExecute);

    private bool EditProfile_CanExecute(object parameter)
    {
        return !DialogHelper.IsAnyDialogOpen() && SelectedProfiles.Count == 1;
    }

    private void EditProfileAction()
    {
        _ = ProfileDialogManager.ShowEditProfileDialog(Application.Current.MainWindow, this, SelectedProfile);
    }

    private bool ModifyProfile_CanExecute(object obj)
    {
        return !DialogHelper.IsAnyDialogOpen() && SelectedProfile is { IsDynamic: false };
    }

    public ICommand CopyAsProfileCommand => new RelayCommand(_ => CopyAsProfileAction(), ModifyProfile_CanExecute);

    private void CopyAsProfileAction()
    {
        _ = ProfileDialogManager.ShowCopyAsProfileDialog(Application.Current.MainWindow, this, SelectedProfile);
    }

    public ICommand DeleteProfileCommand => new RelayCommand(_ => DeleteProfileAction(), ModifyProfile_CanExecute);

    private void DeleteProfileAction()
    {
        _ = ProfileDialogManager
            .ShowDeleteProfileDialog(Application.Current.MainWindow, this, [.. SelectedProfiles.Cast<ProfileInfo>()]);
    }

    public ICommand ImportProfilesCommand => new RelayCommand(_ => ImportProfilesAction(),
        _ => !DialogHelper.IsAnyDialogOpen());

    private void ImportProfilesAction()
    {
        _ = ProfileDialogManager
            .ShowImportProfilesDialog(Application.Current.MainWindow, this, SelectedGroup?.Name);
    }

    public ICommand OpenProfileFilterCommand => new RelayCommand(_ => OpenProfileFilterAction());

    private void OpenProfileFilterAction()
    {
        ProfileFilterIsOpen = true;
    }

    public ICommand ApplyProfileFilterCommand => new RelayCommand(_ => ApplyProfileFilterAction());

    private void ApplyProfileFilterAction()
    {
        RefreshProfiles();

        ProfileFilterIsOpen = false;
    }

    public ICommand ClearProfileFilterCommand => new RelayCommand(_ => ClearProfileFilterAction());

    private void ClearProfileFilterAction()
    {
        _searchDisabled = true;
        Search = string.Empty;
        _searchDisabled = false;

        foreach (var tag in ProfileFilterTags)
            tag.IsSelected = false;

        RefreshProfiles();

        IsProfileFilterSet = false;
        ProfileFilterIsOpen = false;
    }
    #endregion

    #region Methods

    public void OnViewVisible()
    {
        _isViewActive = true;

        RefreshProfiles();
    }

    public void OnViewHide()
    {
        _isViewActive = false;
    }

    private void SetGroupsView(GroupInfo group = null)
    {
        _disableProfileRefresh = true;

        Groups = new CollectionViewSource
        {
            Source = ProfileManager.LoadedProfileFileData.Groups.Where(x => !x.IsDynamic).OrderBy(x => x.Name)
        }.View;

        // Set to null, so even when the same group is selected, the profiles get refreshed
        SelectedGroup = null;

        _disableProfileRefresh = false;

        // Set specific group or first if null
        if (group != null)
            SelectedGroup = Groups.SourceCollection.Cast<GroupInfo>().FirstOrDefault(x => x.Equals(group)) ??
                            Groups.SourceCollection.Cast<GroupInfo>().MinBy(x => x.Name);
        else
            SelectedGroup = Groups.SourceCollection.Cast<GroupInfo>().MinBy(x => x.Name);
    }

    private void CreateTags()
    {
        // Get all tags from profiles in the selected group
        var tags = ProfileManager.LoadedProfileFileData.Groups.First(x => x.Name == SelectedGroup.Name).Profiles
            .SelectMany(x => x.TagsCollection).Distinct().ToList();

        var tagSet = new HashSet<string>(tags);

        for (var i = ProfileFilterTags.Count - 1; i >= 0; i--)
        {
            if (!tagSet.Contains(ProfileFilterTags[i].Name))
                ProfileFilterTags.RemoveAt(i);
        }

        var existingTagNames = new HashSet<string>(ProfileFilterTags.Select(ft => ft.Name));

        foreach (var tag in tags.Where(tag => !existingTagNames.Contains(tag)))
        {
            ProfileFilterTags.Add(new ProfileFilterTagsInfo(false, tag));
        }
    }

    private void SetProfilesView(ProfileFilterInfo filter, GroupInfo group, ProfileInfo profile = null)
    {
        Profiles = new CollectionViewSource
        {
            Source = ProfileManager.LoadedProfileFileData.Groups.FirstOrDefault(x => x.Equals(group))?.Profiles.Where(x => !x.IsDynamic && (
                string.IsNullOrEmpty(Search) || x.Name.IndexOf(filter.Search, StringComparison.OrdinalIgnoreCase) > -1) && (
                    // If no tags are selected, show all profiles
                    (!filter.Tags.Any()) ||
                    // Any tag can match
                    (filter.TagsFilterMatch == ProfileFilterTagsMatch.Any &&
                     filter.Tags.Any(tag => x.TagsCollection.Contains(tag))) ||
                    // All tags must match
                    (filter.TagsFilterMatch == ProfileFilterTagsMatch.All &&
                     filter.Tags.All(tag => x.TagsCollection.Contains(tag))))
                ).OrderBy(x => x.Name)
        }.View;

        // A profile that was edited meanwhile is a new object: select the edited one
        profile = ProfileManager.GetCurrentProfile(profile);

        // Set specific profile or first if null
        SelectedProfile = null;

        if (profile != null)
            SelectedProfile = Profiles.Cast<ProfileInfo>().FirstOrDefault(x => x.Equals(profile)) ??
                              Profiles.Cast<ProfileInfo>().FirstOrDefault();
        else
            SelectedProfile = Profiles.Cast<ProfileInfo>().FirstOrDefault();

        SelectedProfiles = new List<ProfileInfo>
            { SelectedProfile }; // Fix --> Count need to be 1 for EditProfile_CanExecute
    }

    private void RefreshProfiles()
    {
        if (!_isViewActive)
            return;

        _lastSelectedProfileOnRefresh = SelectedProfile;

        SetGroupsView(SelectedGroup);

        _lastSelectedProfileOnRefresh = null;
    }

    #endregion

    #region Event

    private void ProfileManager_OnProfilesUpdated(object sender, EventArgs e)
    {
        RefreshProfiles();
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
        RefreshProfiles();

        IsSearching = false;
    }

    #endregion
}