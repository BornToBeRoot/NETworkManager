using NETworkManager.Settings;

namespace NETworkManager.ViewModels;

public class TracerouteSettingsViewModel : ViewModelBase
{
    #region Variables

    private readonly bool _isLoading;

    public int MaximumHops
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Traceroute_MaximumHops = value;

            field = value;
            OnPropertyChanged();
        }
    }

    public int Timeout
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Traceroute_Timeout = value;

            field = value;
            OnPropertyChanged();
        }
    }

    public int Buffer
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Traceroute_Buffer = value;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool DontFragment
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Traceroute_DontFragment = value;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool ResolveHostname
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Traceroute_ResolveHostname = value;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool CheckIPApiIPGeolocation
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Traceroute_CheckIPApiIPGeolocation = value;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool ShowMap
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Traceroute_ShowMap = value;

            field = value;
            OnPropertyChanged();
        }
    }

    public int WaitTime
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Traceroute_WaitTime = value;

            field = value;
            OnPropertyChanged();
        }
    }

    public int ChartTime
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Traceroute_ChartTime = value;

            field = value;
            OnPropertyChanged();
        }
    }

    public int HistoryHours
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Traceroute_HistoryHours = value;

            field = value;
            OnPropertyChanged();
        }
    }

    public bool ExpandHopView
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Traceroute_ExpandHopView = value;

            field = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #region Constructor, load settings

    public TracerouteSettingsViewModel()
    {
        _isLoading = true;

        LoadSettings();

        _isLoading = false;
    }

    private void LoadSettings()
    {
        MaximumHops = SettingsManager.Current.Traceroute_MaximumHops;
        Timeout = SettingsManager.Current.Traceroute_Timeout;
        Buffer = SettingsManager.Current.Traceroute_Buffer;
        DontFragment = SettingsManager.Current.Traceroute_DontFragment;
        ResolveHostname = SettingsManager.Current.Traceroute_ResolveHostname;
        CheckIPApiIPGeolocation = SettingsManager.Current.Traceroute_CheckIPApiIPGeolocation;
        ShowMap = SettingsManager.Current.Traceroute_ShowMap;
        WaitTime = SettingsManager.Current.Traceroute_WaitTime;
        ChartTime = SettingsManager.Current.Traceroute_ChartTime;
        HistoryHours = SettingsManager.Current.Traceroute_HistoryHours;
        ExpandHopView = SettingsManager.Current.Traceroute_ExpandHopView;
    }

    #endregion
}