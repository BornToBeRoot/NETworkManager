using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using MahApps.Metro.Controls;
using NETworkManager.Controls;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;
using NETworkManager.Models.Network;
using NETworkManager.Settings;

namespace NETworkManager.ViewModels;

/// <summary>
/// View model for the dashboard settings.
/// </summary>
public class DashboardSettingsViewModel : ViewModelBase
{
    #region Variables

    /// <summary>
    /// Indicates whether the view model is loading.
    /// </summary>
    private readonly bool _isLoading;

    /// <summary>
    /// Gets or sets the public IPv4 address.
    /// </summary>
    public string PublicIPv4Address
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_PublicIPv4Address = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the public IPv6 address.
    /// </summary>
    public string PublicIPv6Address
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_PublicIPv6Address = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the public IP address (setting) is pinged to check the internet.
    /// </summary>
    public bool PingPublicIPAddressEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_PingPublicIPAddress = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether checking public IP address is enabled.
    /// </summary>
    public bool CheckPublicIPAddressEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_CheckPublicIPAddress = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether to use a custom API for public IPv4 address.
    /// </summary>
    public bool UsePublicIPv4AddressCustomAPI
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_UseCustomPublicIPv4AddressAPI = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the custom API URL for public IPv4 address.
    /// </summary>
    public string CustomPublicIPv4AddressAPI
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_CustomPublicIPv4AddressAPI = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether to use a custom API for public IPv6 address.
    /// </summary>
    public bool UsePublicIPv6AddressCustomAPI
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_UseCustomPublicIPv6AddressAPI = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the custom API URL for public IPv6 address.
    /// </summary>
    public string CustomPublicIPv6AddressAPI
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_CustomPublicIPv6AddressAPI = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether checking IP geolocation is enabled.
    /// </summary>
    public bool CheckIPApiIPGeolocationEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_CheckIPApiIPGeolocation = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether checking IP API DNS resolver is enabled.
    /// </summary>
    public bool CheckIPApiDNSResolverEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_CheckIPApiDNSResolver = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the network connection widget is shown on the dashboard.
    /// </summary>
    public bool ShowNetworkConnectionWidget
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_ShowNetworkConnectionWidget = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the WiFi widget is shown on the dashboard.
    /// </summary>
    public bool ShowWiFiWidget
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_ShowWiFiWidget = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the latency widget is shown on the dashboard.
    /// </summary>
    public bool ShowLatencyWidget
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_ShowLatencyWidget = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets the positions of the latency and the WiFi widget.
    /// </summary>
    public IEnumerable<DashboardWidgetPosition> WidgetPositions => Enum.GetValues<DashboardWidgetPosition>();

    /// <summary>
    /// Gets or sets the position of the latency widget (next to the network connection or own row).
    /// </summary>
    public DashboardWidgetPosition LatencyPosition
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_LatencyWidgetPosition = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the position of the WiFi widget (next to the speed test or own row).
    /// </summary>
    public DashboardWidgetPosition WiFiPosition
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_WiFiWidgetPosition = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the latency widget pings its targets.
    /// </summary>
    public bool CheckLatencyEnabled
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_CheckLatency = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the time in seconds between the reply of a ping and the next ping of a target.
    /// </summary>
    public int LatencyInterval
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_LatencyInterval = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the latency widget pings the default gateway (first line).
    /// </summary>
    public bool LatencyPingGateway
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_LatencyPingGateway = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets the targets of the latency widget.
    /// </summary>
    public ICollectionView LatencyTargets { get; } =
        CollectionViewSource.GetDefaultView(SettingsManager.Current.Dashboard_LatencyTargets);

    /// <summary>
    /// Gets a value indicating whether the list holds the maximum number of targets (Add is disabled, its tooltip
    /// says why).
    /// </summary>
    public bool IsLatencyTargetLimitReached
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
    /// Gets the tooltip of the disabled Add button (maximum number of targets reached).
    /// </summary>
    public string LatencyTargetLimitReachedMessage { get; } = string.Format(Strings.LatencyTargetLimitReachedMessage,
        GlobalStaticConfiguration.Dashboard_LatencyMaxTargets);

    /// <summary>
    /// Gets or sets the selected target of the latency widget.
    /// </summary>
    public LatencyTargetInfo SelectedLatencyTarget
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
    /// Gets or sets a value indicating whether the speed test widget is shown on the dashboard.
    /// </summary>
    public bool ShowSpeedTestWidget
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_ShowSpeedTestWidget = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the IP geolocation widget is shown on the dashboard.
    /// </summary>
    public bool ShowIPGeolocationWidget
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_ShowIPGeolocationWidget = value;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the DNS resolver widget is shown on the dashboard.
    /// </summary>
    public bool ShowDNSResolverWidget
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
                SettingsManager.Current.Dashboard_ShowDNSResolverWidget = value;

            field = value;
            OnPropertyChanged();
        }
    }

    #endregion

    #region ICommands & Actions

    /// <summary>
    /// Gets the command to add a target of the latency widget (up to the maximum).
    /// </summary>
    public ICommand AddLatencyTargetCommand => new RelayCommand(_ => AddLatencyTargetAction().ConfigureAwait(false),
        _ => !DialogHelper.IsAnyDialogOpen() && !IsLatencyTargetLimitReached);

    /// <summary>
    /// Gets the command to edit the selected target.
    /// </summary>
    public ICommand EditLatencyTargetCommand => new RelayCommand(_ => EditLatencyTargetAction().ConfigureAwait(false),
        _ => !DialogHelper.IsAnyDialogOpen() && SelectedLatencyTarget != null);

    /// <summary>
    /// Gets the command to delete the selected target.
    /// </summary>
    public ICommand DeleteLatencyTargetCommand => new RelayCommand(
        _ => DeleteLatencyTargetAction().ConfigureAwait(false),
        _ => !DialogHelper.IsAnyDialogOpen() && SelectedLatencyTarget != null);

    private Task AddLatencyTargetAction()
    {
        return ShowLatencyTargetDialog(Strings.AddTarget, null,
            target => SettingsManager.Current.Dashboard_LatencyTargets.Add(target));
    }

    private Task EditLatencyTargetAction()
    {
        var selected = SelectedLatencyTarget;

        // Replaced at the same position (the order of the widget stays)
        return ShowLatencyTargetDialog(Strings.EditTarget, selected, target =>
        {
            var targets = SettingsManager.Current.Dashboard_LatencyTargets;
            var index = targets.IndexOf(selected);

            // Deleted meanwhile (e.g. the settings were replaced): not added again, the list may be full
            if (index < 0)
                return;

            targets[index] = target;

            SelectedLatencyTarget = target;
        });
    }

    private async Task DeleteLatencyTargetAction()
    {
        var target = SelectedLatencyTarget;

        // Prefixed with "- " like the bulleted list of other deletes (see DialogHelper.FormatItemList)
        var item = string.IsNullOrWhiteSpace(target.Name) ? target.Host : $"{target.Name} ({target.Host})";

        var result = await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow,
            Strings.DeleteTarget, string.Format(Strings.DeleteTargetMessage, $"- {item}"), ChildWindowIcon.Info,
            Strings.Delete);

        if (!result)
            return;

        SettingsManager.Current.Dashboard_LatencyTargets.Remove(target);
    }

    /// <summary>
    /// Shows the dialog to add or edit a target.
    /// </summary>
    /// <param name="title">Title of the dialog.</param>
    /// <param name="target">Target to edit, <c>null</c> to add one.</param>
    /// <param name="save">Saves the target of the dialog.</param>
    private static async Task ShowLatencyTargetDialog(string title, LatencyTargetInfo target,
        Action<LatencyTargetInfo> save)
    {
        var childWindow = new LatencyTargetChildWindow();

        var childWindowViewModel = new LatencyTargetDialogViewModel(instance =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;

            save(instance.ToTarget());
        }, _ =>
        {
            childWindow.IsOpen = false;
            ConfigurationManager.Current.IsChildWindowOpen = false;
        }, target);

        childWindow.Title = title;
        childWindow.DataContext = childWindowViewModel;

        ConfigurationManager.Current.IsChildWindowOpen = true;

        await Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    #endregion

    #region Contructor, load settings

    /// <summary>
    /// Initializes a new instance of the <see cref="DashboardSettingsViewModel"/> class.
    /// </summary>
    public DashboardSettingsViewModel()
    {
        _isLoading = true;

        LoadSettings();

        _isLoading = false;

        // The checks can also be enabled in the widgets (the settings view is created once)
        SettingsManager.Current.PropertyChanged += SettingsManager_PropertyChanged;

        SettingsManager.Current.Dashboard_LatencyTargets.CollectionChanged += (_, _) => UpdateLatencyTargetLimit();
        UpdateLatencyTargetLimit();
    }

    private void UpdateLatencyTargetLimit()
    {
        IsLatencyTargetLimitReached = SettingsManager.Current.Dashboard_LatencyTargets.Count >=
                                      GlobalStaticConfiguration.Dashboard_LatencyMaxTargets;
    }

    private void SettingsManager_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(SettingsInfo.Dashboard_CheckIPApiIPGeolocation):
                CheckIPApiIPGeolocationEnabled = SettingsManager.Current.Dashboard_CheckIPApiIPGeolocation;
                break;
            case nameof(SettingsInfo.Dashboard_CheckIPApiDNSResolver):
                CheckIPApiDNSResolverEnabled = SettingsManager.Current.Dashboard_CheckIPApiDNSResolver;
                break;
            case nameof(SettingsInfo.Dashboard_CheckLatency):
                CheckLatencyEnabled = SettingsManager.Current.Dashboard_CheckLatency;
                break;
        }
    }

    /// <summary>
    /// Loads the settings.
    /// </summary>
    private void LoadSettings()
    {
        PublicIPv4Address = SettingsManager.Current.Dashboard_PublicIPv4Address;
        PublicIPv6Address = SettingsManager.Current.Dashboard_PublicIPv6Address;
        PingPublicIPAddressEnabled = SettingsManager.Current.Dashboard_PingPublicIPAddress;
        CheckPublicIPAddressEnabled = SettingsManager.Current.Dashboard_CheckPublicIPAddress;
        UsePublicIPv4AddressCustomAPI = SettingsManager.Current.Dashboard_UseCustomPublicIPv4AddressAPI;
        CustomPublicIPv4AddressAPI = SettingsManager.Current.Dashboard_CustomPublicIPv4AddressAPI;
        UsePublicIPv6AddressCustomAPI = SettingsManager.Current.Dashboard_UseCustomPublicIPv6AddressAPI;
        CustomPublicIPv6AddressAPI = SettingsManager.Current.Dashboard_CustomPublicIPv6AddressAPI;
        CheckIPApiIPGeolocationEnabled = SettingsManager.Current.Dashboard_CheckIPApiIPGeolocation;
        CheckIPApiDNSResolverEnabled = SettingsManager.Current.Dashboard_CheckIPApiDNSResolver;
        ShowNetworkConnectionWidget = SettingsManager.Current.Dashboard_ShowNetworkConnectionWidget;
        ShowWiFiWidget = SettingsManager.Current.Dashboard_ShowWiFiWidget;
        ShowLatencyWidget = SettingsManager.Current.Dashboard_ShowLatencyWidget;
        CheckLatencyEnabled = SettingsManager.Current.Dashboard_CheckLatency;
        LatencyPosition = SettingsManager.Current.Dashboard_LatencyWidgetPosition;
        WiFiPosition = SettingsManager.Current.Dashboard_WiFiWidgetPosition;
        LatencyInterval = SettingsManager.Current.Dashboard_LatencyInterval;
        LatencyPingGateway = SettingsManager.Current.Dashboard_LatencyPingGateway;
        ShowSpeedTestWidget = SettingsManager.Current.Dashboard_ShowSpeedTestWidget;
        ShowIPGeolocationWidget = SettingsManager.Current.Dashboard_ShowIPGeolocationWidget;
        ShowDNSResolverWidget = SettingsManager.Current.Dashboard_ShowDNSResolverWidget;
    }

    #endregion
}