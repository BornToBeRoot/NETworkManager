using System;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;
using NETworkManager.Localization;
using NETworkManager.Settings;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.ViewModels;

public class SettingsLanguageViewModel : ViewModelBase
{
    #region Construtor, LoadSettings

    public SettingsLanguageViewModel()
    {
        _isLoading = true;

        Languages = CollectionViewSource.GetDefaultView(LocalizationManager.List);
        Languages.SortDescriptions.Add(new SortDescription(nameof(LocalizationInfo.IsOfficial),
            ListSortDirection.Descending));
        Languages.SortDescriptions.Add(new SortDescription(nameof(LocalizationInfo.Name), ListSortDirection.Ascending));

        Languages.Filter = o =>
        {
            if (string.IsNullOrEmpty(Search))
                return true;

            if (o is not LocalizationInfo info)
                return false;

            var search = Search.Trim();

            // Search by: Name, NativeName
            return info.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) > -1 ||
                   info.NativeName.IndexOf(search, StringComparison.OrdinalIgnoreCase) > -1;
        };

        SelectLanguageOfSettings();

        _isLoading = false;
    }

    /// <summary>
    ///     Selects the language of the settings (used after a restart), if the search doesn't hide it.
    /// </summary>
    private void SelectLanguageOfSettings()
    {
        var language =
            LocalizationManager.GetLocalizationInfoBasedOnCode(SettingsManager.Current.Localization_CultureCode) ??
            LocalizationManager.GetInstance().Current;

        SelectedLanguage = Languages.Cast<LocalizationInfo>().FirstOrDefault(x => x.Code == language.Code);
    }

    #endregion

    #region Variables

    private bool _isLoading;

    public ICollectionView Languages { get; }

    public LocalizationInfo SelectedLanguage
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading &&
                value != null) // Don't change if the value is null (can happen when a user search for a language....)
                SettingsManager.Current.Localization_CultureCode = value.Code;

            field = value;
            OnPropertyChanged();
        }
    }

    public string Search
    {
        get;
        set
        {
            if (value == field)
                return;

            field = value;

            Languages.Refresh();

            // The search removes the selection when it hides the selected language
            if (SelectedLanguage == null)
            {
                _isLoading = true;
                SelectLanguageOfSettings();
                _isLoading = false;
            }

            OnPropertyChanged();
        }
    }

    #endregion

    #region ICommands & Actions

    public ICommand ClearSearchCommand => new RelayCommand(_ => ClearSearchAction());

    private void ClearSearchAction()
    {
        Search = string.Empty;
    }

    #endregion
}