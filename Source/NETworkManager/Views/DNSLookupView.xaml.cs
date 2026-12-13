using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using DnsClient;
using NETworkManager.Controls;
using NETworkManager.Models.Network;
using NETworkManager.Utilities.WPF;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class DNSLookupView : IDragablzTabItem
{
    private readonly DNSLookupViewModel _viewModel;

    public DNSLookupView(Guid tabId, string host = null, string dnsServer = null, QueryType? queryType = null,
        bool start = true, string message = null)
    {
        InitializeComponent();

        _viewModel = new DNSLookupViewModel(tabId, host, dnsServer, queryType, start, message);

        DataContext = _viewModel;

        Dispatcher.ShutdownStarted += Dispatcher_ShutdownStarted;

        // A host picked from the history gets the DNS server and type it was last looked up with (not a typed host)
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
        // Grouped by DNS server (and query): they stay in the order of the input, a column sorts the records of each
        // query
        var direction = e.Column.SortDirection != ListSortDirection.Ascending
            ? ListSortDirection.Ascending
            : ListSortDirection.Descending;

        var comparer = DNSLookupResultSort.Create(e.Column.SortMemberPath, direction == ListSortDirection.Descending);

        // Prevent the built-in sort from sorting (it would clear the order of the DNS servers and queries)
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