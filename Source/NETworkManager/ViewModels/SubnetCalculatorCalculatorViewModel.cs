using System.ComponentModel;
using System.Linq;
using System.Net;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using NETworkManager.Dialogs;
using NETworkManager.Models.Network;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.ViewModels;

public class SubnetCalculatorCalculatorViewModel : ViewModelBase
{
    #region Constructor, load settings

    public SubnetCalculatorCalculatorViewModel()
    {
        SubnetHistoryView =
            CollectionViewSource.GetDefaultView(SettingsManager.Current.SubnetCalculator_Calculator_SubnetHistory);
    }

    #endregion

    #region Variables

    public string Subnet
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

    public ICollectionView SubnetHistoryView { get; }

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

    #endregion

    #region ICommands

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
    ///     Calculates the subnet (e.g. from the run command).
    /// </summary>
    /// <param name="subnet">Subnet (e.g. 10.0.0.0/24).</param>
    /// <param name="start">Calculates the subnet. If false, the subnet is only filled in.</param>
    public void Calculate(string subnet, bool start = true)
    {
        Subnet = subnet;

        // Also for the same value: an invalid text in the input is replaced (it never reached the property)
        OnPropertyChanged(nameof(Subnet));

        if (start)
            Calculate();
    }

    private void Calculate()
    {
        if (!IPAddressHelper.TryParseSubnet(Subnet, out var network))
            return;

        IsRunning = true;

        var subnet = Subnet.Trim();

        Result = new IPNetworkInfo(network);

        IsResultVisible = true;

        ListHelper.Modify(SettingsManager.Current.SubnetCalculator_Calculator_SubnetHistory, subnet,
            SettingsManager.Current.General_HistoryListEntries);

        IsRunning = false;
    }

    #endregion
}