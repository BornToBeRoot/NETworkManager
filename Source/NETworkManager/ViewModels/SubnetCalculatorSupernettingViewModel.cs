using log4net;
using MahApps.Metro.Controls;
using NETworkManager.Dialogs;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Export;
using NETworkManager.Models.Network;
using NETworkManager.Settings;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;
using NETworkManager.Views;
using System;
using System.ComponentModel;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Input;

namespace NETworkManager.ViewModels;

public class SubnetCalculatorSupernettingViewModel : SubnetCalculatorViewModelBase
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

    private static readonly ILog Log = LogManager.GetLogger(typeof(SubnetCalculatorSupernettingViewModel));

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

    public ICommand ExportCommand => new RelayCommand(_ => { _ = ExportAction(); }, Export_CanExecute);

    private bool Export_CanExecute(object parameter) => !DialogHelper.IsAnyDialogOpen() && Result != null;

    private Task ExportAction()
    {
        var window = DialogHelper.GetActiveWindow();

        var childWindow = new ExportChildWindow();

        var childWindowViewModel = new ExportViewModel(async instance =>
        {
            childWindow.IsOpen = false;

            try
            {
                ExportManager.Export(instance.FilePath, instance.FileType, [Result]);
            }
            catch (Exception ex)
            {
                Log.Error("Error while exporting data as " + instance.FileType, ex);

                await DialogHelper.ShowMessageAsync(window, Strings.Error,
                    Strings.AnErrorOccurredWhileExportingTheData + Environment.NewLine +
                    Environment.NewLine + ex.Message, ChildWindowIcon.Error);
            }

            SettingsManager.Current.SubnetCalculator_Supernetting_ExportFileType = instance.FileType;
            SettingsManager.Current.SubnetCalculator_Supernetting_ExportFilePath = instance.FilePath;
        }, _ =>
        {
            childWindow.IsOpen = false;
        }, [
            ExportFileType.Csv, ExportFileType.Xml, ExportFileType.Json
        ], false, SettingsManager.Current.SubnetCalculator_Supernetting_ExportFileType,
        SettingsManager.Current.SubnetCalculator_Supernetting_ExportFilePath);

        childWindow.Title = Strings.Export;

        childWindow.DataContext = childWindowViewModel;

        return window.ShowChildWindowAsync(childWindow);
    }

    #endregion

    #region Methods

    /// <summary>
    ///     Calculates the supernet of both subnets.
    /// </summary>
    public void Calculate()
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
        TabHeader = $"{subnet1} + {subnet2}";

        ListHelper.Modify(SettingsManager.Current.SubnetCalculator_Supernetting_Subnet1, subnet1,
            SettingsManager.Current.General_HistoryListEntries);
        ListHelper.Modify(SettingsManager.Current.SubnetCalculator_Supernetting_Subnet2, subnet2,
            SettingsManager.Current.General_HistoryListEntries);

        IsRunning = false;
    }

    #endregion
}