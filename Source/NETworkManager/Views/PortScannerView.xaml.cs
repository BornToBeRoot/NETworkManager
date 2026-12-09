using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using NETworkManager.Controls;
using NETworkManager.Models.Network;
using NETworkManager.Utilities.WPF;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class PortScannerView : IDragablzTabItem
{
    private readonly PortScannerViewModel _viewModel;

    public PortScannerView(Guid tabId, string host = null, string ports = null, bool start = true,
        string message = null)
    {
        InitializeComponent();

        _viewModel = new PortScannerViewModel(tabId, host, ports, start, message);

        DataContext = _viewModel;

        Dispatcher.ShutdownStarted += Dispatcher_ShutdownStarted;

        // A host picked from the history gets the options it was last used with (not a typed host)
        ComboBoxPickHelper.OnItemPicked(ComboBoxHost, item =>
        {
            if (item is string host)
                _viewModel.ApplyHostHistory(host);
        });
    }

    public void CloseTab()
    {
        // Detach the app-lifetime handler so this transient tab view (and its view model)
        // can be collected after the tab is closed.
        Dispatcher.ShutdownStarted -= Dispatcher_ShutdownStarted;

        _viewModel.OnClose();
    }

    private void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        _viewModel.OnLoaded();
    }

    private void Dispatcher_ShutdownStarted(object sender, EventArgs e)
    {
        _viewModel.OnClose();
    }

    private void DataGrid_OnSorting(object sender, DataGridSortingEventArgs e)
    {
        // Grouped by host: the hosts stay in the order of their IP address, a column sorts the ports of each host
        var direction = e.Column.SortDirection != ListSortDirection.Ascending
            ? ListSortDirection.Ascending
            : ListSortDirection.Descending;

        var comparer = PortScannerResultSort.Create(e.Column.SortMemberPath, direction == ListSortDirection.Descending);

        // Prevent the built-in sort from sorting (also for a column without a comparer: it would clear the order of
        // the hosts)
        e.Handled = true;

        if (comparer == null)
            return;

        // Update the sort direction (only one column is sorted)
        foreach (var column in ((DataGrid)sender).Columns)
            column.SortDirection = null;

        e.Column.SortDirection = direction;

        ((ListCollectionView)CollectionViewSource.GetDefaultView(((DataGrid)sender).ItemsSource)).CustomSort = comparer;
    }
}
