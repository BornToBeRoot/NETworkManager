using System.ComponentModel;
using System.Linq;
using System.Net;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.ViewModels;

public class SubnetCalculatorSupernettingViewModel : ViewModelBase
{
    #region Constructor, load settings

    public SubnetCalculatorSupernettingViewModel()
    {
        // Set collection view
        Subnet1HistoryView =
            CollectionViewSource.GetDefaultView(SettingsManager.Current.SubnetCalculator_Supernetting_Subnet1);
        Subnet2HistoryView =
            CollectionViewSource.GetDefaultView(SettingsManager.Current.SubnetCalculator_Supernetting_Subnet2);
    }

    #endregion

    #region Variables

    public string Subnet1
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

    public ICollectionView Subnet1HistoryView { get; }

    public string Subnet2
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

    public ICollectionView Subnet2HistoryView { get; }

    public bool IsRunning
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

    public bool IsResultVisible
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

    public IPNetworkInfo Result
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

    public bool IsStatusMessageDisplayed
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
    ///     Gets the level of the status message (icon and color).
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

    #region ICommands & Actions

    public ICommand CalculateCommand => new RelayCommand(_ => CalculateAction(), Calculate_CanExecute);

    private bool Calculate_CanExecute(object parameter)
    {
        return !DialogHelper.IsAnyDialogOpen();
    }

    private void CalculateAction()
    {
        Calculate();
    }

    #endregion

    #region Methods

    /// <summary>
    ///     Calculates the supernet of two subnets (e.g. from the run command).
    /// </summary>
    /// <param name="subnet1">First subnet (e.g. 10.0.0.0/24).</param>
    /// <param name="subnet2">Second subnet (e.g. 10.0.1.0/24).</param>
    /// <param name="start">Calculates the supernet. If false, the subnets are only filled in.</param>
    public void Calculate(string subnet1, string subnet2, bool start = true)
    {
        Subnet1 = subnet1;
        Subnet2 = subnet2;

        // Also for the same value: an invalid text in the input is replaced (it never reached the property)
        OnPropertyChanged(nameof(Subnet1));
        OnPropertyChanged(nameof(Subnet2));

        if (start)
            Calculate();
    }

    private void Calculate()
    {
        IsStatusMessageDisplayed = false;

        if (!IPAddressHelper.TryParseSubnet(Subnet1, out var ipNetwork1) ||
            !IPAddressHelper.TryParseSubnet(Subnet2, out var ipNetwork2))
            return;

        if (ipNetwork1.AddressFamily != ipNetwork2.AddressFamily)
        {
            StatusMessage = Strings.SubnetsMustBeBothIPv4OrBothIPv6;
            StatusMessageLevel = StatusLevel.Error;
            IsStatusMessageDisplayed = true;

            return;
        }

        IsRunning = true;

        var subnet1 = Subnet1.Trim();
        var subnet2 = Subnet2.Trim();

        Result = new IPNetworkInfo(IPNetwork2.WideSubnet([ipNetwork1, ipNetwork2]));

        IsResultVisible = true;

        ListHelper.Modify(SettingsManager.Current.SubnetCalculator_Supernetting_Subnet1, subnet1,
            SettingsManager.Current.General_HistoryListEntries);
        ListHelper.Modify(SettingsManager.Current.SubnetCalculator_Supernetting_Subnet2, subnet2,
            SettingsManager.Current.General_HistoryListEntries);

        IsRunning = false;
    }

    public void OnShutdown()
    {
    }

    #endregion
}