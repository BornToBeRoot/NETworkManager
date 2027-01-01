using System;
using System.Collections.Generic;
using System.ComponentModel;
using NETworkManager.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;
using NETworkManager.Navigation;
using NETworkManager.Settings;

namespace NETworkManager.ViewModels;

/// <summary>
///     View model for a tab of the Subnet Calculator: the mode and the view models of all modes, so the result of a mode
///     is kept when the mode is changed.
/// </summary>
public class SubnetCalculatorViewModel : ViewModelBase
{
    #region Variables

    private readonly Guid _tabId;
    private readonly bool _isLoading;
    private bool _firstLoad = true;
    private bool _closed;

    // Opened with a subnet (e.g. run command): calculated when the tab is shown
    private readonly bool _startCalculation;

    public SubnetCalculatorCalculatorViewModel Calculator { get; } = new();

    public SubnetCalculatorSubnettingViewModel Subnetting { get; } = new();

    public SubnetCalculatorSupernettingViewModel Supernetting { get; } = new();

    public IReadOnlyList<SubnetCalculatorMode> Modes { get; } = Enum.GetValues<SubnetCalculatorMode>();

    public SubnetCalculatorMode Mode
    {
        get;
        set
        {
            if (value == field)
                return;

            if (!_isLoading)
            {
                SettingsManager.Current.SubnetCalculator_Mode = value;

                // Keep the subnet, e.g. to split the calculated one
                var subnet = GetSubnet(field);

                if (!string.IsNullOrEmpty(subnet))
                    SetSubnet(value, subnet);
            }

            field = value;
            OnPropertyChanged();

            if (!_isLoading)
                UpdateTabHeader();
        }
    }

    #endregion

    #region Constructor

    /// <summary>
    ///     Creates the view model of a tab.
    /// </summary>
    /// <param name="tabId">Id of the tab.</param>
    /// <param name="request">Subnet to calculate (e.g. from the run command), null for an empty tab with the last used
    /// mode.</param>
    public SubnetCalculatorViewModel(Guid tabId, ApplicationRequest request = null)
    {
        _isLoading = true;

        ConfigurationManager.Current.SubnetCalculatorTabCount++;

        _tabId = tabId;

        if (request == null)
        {
            Mode = SettingsManager.Current.SubnetCalculator_Mode;
        }
        else
        {
            // A new subnet mask or a second subnet selects the mode
            var subnetCalculatorRequest = request as SubnetCalculatorRequest;

            if (subnetCalculatorRequest?.NewSubnetmask != null)
            {
                Mode = SubnetCalculatorMode.Subnetting;
                Subnetting.NewSubnetmask = subnetCalculatorRequest.NewSubnetmask;
            }
            else if (subnetCalculatorRequest?.Subnet2 != null)
            {
                Mode = SubnetCalculatorMode.Supernetting;
                Supernetting.Subnet2 = subnetCalculatorRequest.Subnet2;
            }
            else
            {
                Mode = SubnetCalculatorMode.Calculator;
            }

            SetSubnet(Mode, request.Target);

            _startCalculation = request.Start;
        }

        Calculator.PropertyChanged += ModeViewModel_PropertyChanged;
        Subnetting.PropertyChanged += ModeViewModel_PropertyChanged;
        Supernetting.PropertyChanged += ModeViewModel_PropertyChanged;

        _isLoading = false;
    }

    #endregion

    #region Methods

    public void OnLoaded()
    {
        if (!_firstLoad)
            return;

        _firstLoad = false;

        if (_startCalculation)
            Calculate();
    }

    private void Calculate()
    {
        switch (Mode)
        {
            case SubnetCalculatorMode.Subnetting:
                _ = Subnetting.Calculate();
                break;
            case SubnetCalculatorMode.Supernetting:
                Supernetting.Calculate();
                break;
            default:
                Calculator.Calculate();
                break;
        }
    }

    private string GetSubnet(SubnetCalculatorMode mode)
    {
        return mode switch
        {
            SubnetCalculatorMode.Subnetting => Subnetting.Subnet,
            SubnetCalculatorMode.Supernetting => Supernetting.Subnet1,
            _ => Calculator.Subnet
        };
    }

    private void SetSubnet(SubnetCalculatorMode mode, string subnet)
    {
        switch (mode)
        {
            case SubnetCalculatorMode.Subnetting:
                Subnetting.Subnet = subnet;
                break;
            case SubnetCalculatorMode.Supernetting:
                Supernetting.Subnet1 = subnet;
                break;
            default:
                Calculator.Subnet = subnet;
                break;
        }
    }

    /// <summary>
    ///     Shows the calculation of the selected mode in the header of the tab.
    /// </summary>
    private void UpdateTabHeader()
    {
        SubnetCalculatorViewModelBase viewModel = Mode switch
        {
            SubnetCalculatorMode.Subnetting => Subnetting,
            SubnetCalculatorMode.Supernetting => Supernetting,
            _ => Calculator
        };

        DragablzTabItem.SetTabHeader(_tabId, viewModel.TabHeader ?? Strings.NewTab);
    }

    public void OnClose()
    {
        // Prevent multiple calls
        if (_closed)
            return;

        _closed = true;

        ConfigurationManager.Current.SubnetCalculatorTabCount--;
    }

    #endregion

    #region Events

    private void ModeViewModel_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SubnetCalculatorViewModelBase.TabHeader))
            UpdateTabHeader();
    }

    #endregion
}
