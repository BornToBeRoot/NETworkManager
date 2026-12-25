using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Data;
using NETworkManager.Models.Network;
using NETworkManager.Navigation;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class MDNSDiscoveryView : IApplicationRequestHandler
{
    private readonly MDNSDiscoveryViewModel _viewModel = new();

    public MDNSDiscoveryView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    private void DataGrid_OnSorting(object sender, DataGridSortingEventArgs e)
    {
        var column = e.Column;

        if (column.SortMemberPath != nameof(MDNSServiceInfo.Addresses))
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

        // Sort the view by the IP address, not by its text
        ((ListCollectionView)_viewModel.ResultsView).CustomSort = Comparer<MDNSServiceInfo>.Create((x, y) =>
            direction == ListSortDirection.Ascending
                ? MDNSServiceInfo.CompareAddresses(x, y)
                : MDNSServiceInfo.CompareAddresses(y, x));
    }

    public void OnViewVisible() => _viewModel.OnViewVisible();
    public void OnViewHide() => _viewModel.OnViewHide();
    public void Open(ApplicationRequest request) => _ = _viewModel.OpenAsync(request);
}
