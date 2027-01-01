using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Net;
using System.Windows.Controls;
using System.Windows.Data;
using NETworkManager.Models.Network;
using NETworkManager.Utilities;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class SubnetCalculatorSubnettingView
{
    private readonly SubnetCalculatorSubnettingViewModel _viewModel = new();

    public SubnetCalculatorSubnettingView()
    {
        InitializeComponent();
        DataContext = _viewModel;

        Dispatcher.ShutdownStarted += Dispatcher_ShutdownStarted;
    }

    public void Calculate(string subnet, string newSubnetmask, bool start)
    {
        _ = _viewModel.Calculate(subnet, newSubnetmask, start);
    }

    private void Dispatcher_ShutdownStarted(object sender, EventArgs e)
    {
        _viewModel.OnShutdown();
    }

    private void DataGrid_OnSorting(object sender, DataGridSortingEventArgs e)
    {
        var column = e.Column;

        Func<IPNetworkInfo, IPAddress> selector = column.SortMemberPath switch
        {
            nameof(IPNetworkInfo.Network) => x => x.Network,
            nameof(IPNetworkInfo.Broadcast) => x => x.Broadcast,
            nameof(IPNetworkInfo.Netmask) => x => x.Netmask,
            nameof(IPNetworkInfo.FirstUsable) => x => x.FirstUsable,
            nameof(IPNetworkInfo.LastUsable) => x => x.LastUsable,
            _ => null
        };

        // The other columns are numbers
        if (selector == null)
            return;

        // Prevent the built-in sort from sorting
        e.Handled = true;

        // Get the direction
        var direction = column.SortDirection == ListSortDirection.Ascending
            ? ListSortDirection.Descending
            : ListSortDirection.Ascending;

        // Update the sort direction (the built-in sort resets the other columns)
        foreach (var otherColumn in ((DataGrid)sender).Columns)
            otherColumn.SortDirection = null;

        column.SortDirection = direction;

        // Sort the view by the IP address (an IPAddress can't be compared by the built-in sort)
        ((ListCollectionView)_viewModel.ResultsView).CustomSort = Comparer<IPNetworkInfo>.Create((x, y) =>
            direction == ListSortDirection.Ascending
                ? IPAddressHelper.CompareIPAddresses(selector(x), selector(y))
                : IPAddressHelper.CompareIPAddresses(selector(y), selector(x)));
    }
}