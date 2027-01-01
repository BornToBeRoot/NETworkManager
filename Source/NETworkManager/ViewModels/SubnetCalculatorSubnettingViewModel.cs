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
using System.Collections;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;

namespace NETworkManager.ViewModels;

public class SubnetCalculatorSubnettingViewModel : ViewModelBase
{
    #region Constructor, load settings

    public SubnetCalculatorSubnettingViewModel()
    {
        // Set collection view
        SubnetHistoryView =
            CollectionViewSource.GetDefaultView(SettingsManager.Current.SubnetCalculator_Subnetting_SubnetHistory);
        NewSubnetmaskHistoryView =
            CollectionViewSource.GetDefaultView(
                SettingsManager.Current.SubnetCalculator_Subnetting_NewSubnetmaskHistory);

        // Result view
        ResultsView = CollectionViewSource.GetDefaultView(Results);
    }

    #endregion

    #region Variables
    private static readonly ILog Log = LogManager.GetLogger(typeof(SubnetCalculatorSubnettingViewModel));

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

    public string NewSubnetmask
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

    public ICollectionView NewSubnetmaskHistoryView { get; }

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

    public ObservableRangeCollection<IPNetworkInfo> Results { get; } = [];

    public ICollectionView ResultsView { get; }

    public IPNetworkInfo SelectedResult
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

    public IList SelectedResults
    {
        get;
        set
        {
            if (Equals(value, field))
                return;

            field = value;
            OnPropertyChanged();
        }
    } = new ArrayList();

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
        _ = Calculate();
    }

    /// <summary>
    ///     Gets the command to copy a column of the selected results, one line per result (parameter: name of the column).
    /// </summary>
    public ICommand CopySelectedResultsCommand => new RelayCommand(CopySelectedResultsAction, CopySelectedResults_CanExecute);

    // IPv6 has no broadcast address
    private bool CopySelectedResults_CanExecute(object parameter) =>
        parameter is not nameof(IPNetworkInfo.Broadcast) || SelectedResult?.Broadcast != null;

    private void CopySelectedResultsAction(object parameter)
    {
        // Like in the grid, but the numbers without grouping
        Func<IPNetworkInfo, string> selector = parameter switch
        {
            nameof(IPNetworkInfo.Network) => x => x.Network.ToString(),
            nameof(IPNetworkInfo.Broadcast) => x => x.Broadcast?.ToString(),
            nameof(IPNetworkInfo.Total) => x => x.Total.ToString(),
            nameof(IPNetworkInfo.Netmask) => x => x.Netmask.ToString(),
            nameof(IPNetworkInfo.Cidr) => x => $"/{x.Cidr}",
            nameof(IPNetworkInfo.FirstUsable) => x => x.FirstUsable.ToString(),
            nameof(IPNetworkInfo.LastUsable) => x => x.LastUsable.ToString(),
            nameof(IPNetworkInfo.Usable) => x => x.Usable.ToString(),
            _ => null
        };

        if (selector == null)
            return;

        ClipboardHelper.SetClipboard(string.Join(Environment.NewLine,
            ResultsView.GetSelectedItemsInViewOrder<IPNetworkInfo>(SelectedResults).Select(selector)));
    }

    public ICommand ExportCommand => new RelayCommand(_ => { _ = ExportAction(); }, Export_CanExecute);

    private bool Export_CanExecute(object parameter) => !DialogHelper.IsAnyDialogOpen() && !ResultsView.IsEmpty;

    private Task ExportAction()
    {
        var childWindow = new ExportChildWindow();

        var childWindowViewModel = new ExportViewModel(async instance =>
        {
            childWindow.IsOpen = false;

            try
            {
                // The rows shown in the grid (search / filter) in the order shown (sorting). Copied on the UI thread,
                // exported in the background
                var results = ResultsView.GetItemsInViewOrder<IPNetworkInfo>(instance.ExportAll, SelectedResults);

                await Task.Run(() => ExportManager.Export(instance.FilePath, instance.FileType, results));
            }
            catch (Exception ex)
            {
                Log.Error("Error while exporting data as " + instance.FileType, ex);

                await DialogHelper.ShowMessageAsync(Application.Current.MainWindow, Strings.Error,
                   Strings.AnErrorOccurredWhileExportingTheData + Environment.NewLine +
                   Environment.NewLine + ex.Message, ChildWindowIcon.Error);
            }

            SettingsManager.Current.SubnetCalculator_Subnetting_ExportFileType = instance.FileType;
            SettingsManager.Current.SubnetCalculator_Subnetting_ExportFilePath = instance.FilePath;
        }, _ =>
        {
            childWindow.IsOpen = false;
        }, [
            ExportFileType.Csv, ExportFileType.Xml, ExportFileType.Json
        ], SelectedResults is { Count: > 0 }, SettingsManager.Current.SubnetCalculator_Subnetting_ExportFileType,
        SettingsManager.Current.SubnetCalculator_Subnetting_ExportFilePath);

        childWindow.Title = Strings.Export;

        childWindow.DataContext = childWindowViewModel;

        return Application.Current.MainWindow.ShowChildWindowAsync(childWindow);
    }

    #endregion

    #region Methods

    /// <summary>
    ///     Splits the subnet into subnets (e.g. from the run command).
    /// </summary>
    /// <param name="subnet">Subnet (e.g. 10.0.0.0/16).</param>
    /// <param name="newSubnetmask">New subnet mask or CIDR (e.g. /24).</param>
    /// <param name="start">Calculates the subnets. If false, the values are only filled in.</param>
    public Task Calculate(string subnet, string newSubnetmask, bool start = true)
    {
        // Like the calculate button, not while a calculation is running (the results would be mixed).
        if (IsRunning)
            return Task.CompletedTask;

        Subnet = subnet;
        NewSubnetmask = newSubnetmask;

        // Also for the same value: an invalid text in the input is replaced (it never reached the property)
        OnPropertyChanged(nameof(Subnet));
        OnPropertyChanged(nameof(NewSubnetmask));

        return start ? Calculate() : Task.CompletedTask;
    }

    private async Task Calculate()
    {
        IsStatusMessageDisplayed = false;

        if (!IPAddressHelper.TryParseSubnet(Subnet, out var network))
        {
            ShowStatusMessage(Strings.EnterValidSubnet);

            return;
        }

        // The new subnet mask must split the subnet (e.g. /24 into /26)
        if (!Subnetmask.TryGetNewCidr(network, NewSubnetmask, out var newCidr))
        {
            var (minCidr, maxCidr) = Subnetmask.GetSubnettingCidrRange(network);

            ShowStatusMessage(string.Format(Strings.EnterSubnetmaskOrCIDRBetweenXAndY, minCidr, maxCidr));

            return;
        }

        var subnetCount = Subnetmask.GetSubnetCount(network, newCidr);

        if (subnetCount > GlobalStaticConfiguration.SubnetCalculator_MaxSubnetCount)
        {
            ShowStatusMessage(string.Format(Strings.SubnettingTooManySubnetsMessage, subnetCount.ToString("N0"),
                GlobalStaticConfiguration.SubnetCalculator_MaxSubnetCount.ToString("N0")));

            return;
        }

        IsRunning = true;

        try
        {
            if (subnetCount > GlobalStaticConfiguration.SubnetCalculator_ConfirmSubnetCount &&
                !await DialogHelper.ShowConfirmationMessageAsync(Application.Current.MainWindow, Strings.Subnetting,
                    string.Format(Strings.SubnettingManySubnetsMessage, subnetCount.ToString("N0")),
                    ChildWindowIcon.Warn, Strings.Calculate))
                return;

            // Created in the background and added at once, the previous results are shown until then
            Results.ReplaceAll(await Task.Run(() =>
                network.Subnet((byte)newCidr).Select(x => new IPNetworkInfo(x)).ToList()));

            IsResultVisible = true;

            ListHelper.Modify(SettingsManager.Current.SubnetCalculator_Subnetting_SubnetHistory, Subnet.Trim(),
                SettingsManager.Current.General_HistoryListEntries);
            ListHelper.Modify(SettingsManager.Current.SubnetCalculator_Subnetting_NewSubnetmaskHistory,
                NewSubnetmask.Trim(), SettingsManager.Current.General_HistoryListEntries);
        }
        catch (Exception ex)
        {
            Log.Error($"Error while splitting {network} into /{newCidr}", ex);

            ShowStatusMessage(ex.Message);
        }
        finally
        {
            IsRunning = false;
        }
    }

    private void ShowStatusMessage(string message)
    {
        StatusMessage = message;
        StatusMessageLevel = StatusLevel.Error;
        IsStatusMessageDisplayed = true;
    }

    public void OnShutdown()
    {
    }

    #endregion
}