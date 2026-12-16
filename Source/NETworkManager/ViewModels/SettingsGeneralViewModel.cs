using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;
using NETworkManager.Models;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.ViewModels;

public class SettingsGeneralViewModel : ViewModelBase
{
    #region Variables

    private readonly bool _isLoading;

    public ICollectionView Applications { get; private set; }

    public ApplicationInfo ApplicationSelectedItem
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

    public int BackgroundJobInterval
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.General_BackgroundJobInterval = value;

            field = value;
            OnPropertyChanged();
        }
    }

    public int HistoryListEntries
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.General_HistoryListEntries = value;

            field = value;
            OnPropertyChanged();
        }
    }

    public int RunCommandHistoryEntries
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.RunCommand_HistoryEntries = value;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RunCommandSuggestClipboard
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.RunCommand_SuggestClipboard = value;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool RunCommandShowKeyHints
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.RunCommand_ShowKeyHints = value;

            field = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #region Constructor, LoadSettings

    public SettingsGeneralViewModel()
    {
        _isLoading = true;

        LoadSettings();

        SettingsManager.Current.General_ApplicationList.CollectionChanged += (_, _) => Applications.Refresh();

        _isLoading = false;
    }

    private void LoadSettings()
    {
        Applications = new CollectionViewSource
        {
            Source = SettingsManager.Current.General_ApplicationList
        }.View;

        BackgroundJobInterval = SettingsManager.Current.General_BackgroundJobInterval;
        HistoryListEntries = SettingsManager.Current.General_HistoryListEntries;
        RunCommandHistoryEntries = SettingsManager.Current.RunCommand_HistoryEntries;
        RunCommandSuggestClipboard = SettingsManager.Current.RunCommand_SuggestClipboard;
        RunCommandShowKeyHints = SettingsManager.Current.RunCommand_ShowKeyHints;
    }

    #endregion

    #region ICommand & Actions

    public ICommand SetDefaultApplicationCommand => new RelayCommand(_ => SetDefaultApplicationAction());

    private void SetDefaultApplicationAction()
    {
        if (ApplicationSelectedItem == null)
            return;

        SetDefaultApplication(ApplicationSelectedItem.Name);
    }

    public ICommand ShowApplicationCommand => new RelayCommand(_ => ShowApplicationAction());

    private void ShowApplicationAction()
    {
        if (ApplicationSelectedItem == null)
            return;

        ChangeApplicationVisibility(ApplicationSelectedItem.Name, true);
    }

    public ICommand HideApplicationCommand => new RelayCommand(_ => HideApplicationAction());

    private void HideApplicationAction()
    {
        if (ApplicationSelectedItem == null)
            return;

        ChangeApplicationVisibility(ApplicationSelectedItem.Name, false);
    }

    public ICommand RestoreApplicationsDefaultsCommand => new RelayCommand(_ => RestoreApplicationsDefaultsAction());

    private void RestoreApplicationsDefaultsAction()
    {
        // Sort
        var defaultList = ApplicationManager.GetDefaultList().ToList();

        var indexMap = SettingsManager.Current.General_ApplicationList
            .Select((item, index) => new { Item = item, Index = defaultList.IndexOf(item) })
            .OrderBy(x => x.Index)
            .ToList();

        for (var i = 0; i < indexMap.Count; i++)
        {
            var currentIndex = SettingsManager.Current.General_ApplicationList.IndexOf(indexMap[i].Item);

            if (currentIndex != i)
                SettingsManager.Current.General_ApplicationList.Move(currentIndex, i);
        }

        // Visible        
        var hiddenApplications = SettingsManager.Current.General_ApplicationList.Where(x => x.IsVisible == false);

        foreach (var hiddenApplication in hiddenApplications.ToList())
            ChangeApplicationVisibility(hiddenApplication.Name, true);

        // Default
        SetDefaultApplication(ApplicationName.Dashboard);
    }

    #endregion

    #region Methods

    /// <summary>
    ///     Set the default application that will be shown when the application starts.
    /// </summary>
    /// <param name="applicationName">Name of the application.</param>
    private void SetDefaultApplication(ApplicationName applicationName)
    {
        foreach (var application in SettingsManager.Current.General_ApplicationList)
            application.IsDefault = application.Name == applicationName;

        SettingsManager.Current.SettingsChanged = true;
    }

    /// <summary>
    ///     Change the visibility of an application.
    /// </summary>
    /// <param name="applicationName">Name of the application.</param>
    /// <param name="isVisible">If set to <c>true</c> the application will be visible.</param>
    private void ChangeApplicationVisibility(ApplicationName applicationName, bool isVisible)
    {
        var application =
            SettingsManager.Current.General_ApplicationList.FirstOrDefault(x => x.Name == applicationName);

        var index = SettingsManager.Current.General_ApplicationList.IndexOf(application);

        application.IsVisible = isVisible;

        SettingsManager.Current.General_ApplicationList.RemoveAt(index);

        SettingsManager.Current.General_ApplicationList.Insert(index, application);
    }

    #endregion
}