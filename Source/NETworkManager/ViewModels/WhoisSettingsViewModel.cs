using NETworkManager.Settings;

namespace NETworkManager.ViewModels;

public class WhoisSettingsViewModel : ViewModelBase
{
    #region Variables

    private readonly bool _isLoading;

    public int Timeout
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Whois_Timeout = value;

            field = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #region Constructor, load settings

    public WhoisSettingsViewModel()
    {
        _isLoading = true;

        LoadSettings();

        _isLoading = false;
    }

    private void LoadSettings()
    {
        Timeout = SettingsManager.Current.Whois_Timeout;
    }

    #endregion
}
