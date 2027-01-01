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
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;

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

    private static readonly ILog Log = LogManager.GetLogger(typeof(SubnetCalculatorCalculatorViewModel));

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

    public ICommand ExportCommand => new RelayCommand(_ => { _ = ExportAction(); }, Export_CanExecute);

    private bool Export_CanExecute(object parameter) => !DialogHelper.IsAnyDialogOpen() && Result != null;

    private Task ExportAction()
    {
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

                await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error,
                    Strings.AnErrorOccurredWhileExportingTheData + Environment.NewLine +
                    Environment.NewLine + ex.Message, ChildWindowIcon.Error);
            }

            SettingsManager.Current.SubnetCalculator_Calculator_ExportFileType = instance.FileType;
            SettingsManager.Current.SubnetCalculator_Calculator_ExportFilePath = instance.FilePath;
        }, _ =>
        {
            childWindow.IsOpen = false;
        }, [
            ExportFileType.Csv, ExportFileType.Xml, ExportFileType.Json
        ], false, SettingsManager.Current.SubnetCalculator_Calculator_ExportFileType,
        SettingsManager.Current.SubnetCalculator_Calculator_ExportFilePath);

        childWindow.Title = Strings.Export;

        childWindow.DataContext = childWindowViewModel;

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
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