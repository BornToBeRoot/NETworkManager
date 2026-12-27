using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Data;
using NETworkManager.Models.Network;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class LLDPCDPCaptureView
{
    private readonly LLDPCDPCaptureViewModel _viewModel = new();

    public LLDPCDPCaptureView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    private void DataGrid_OnSorting(object sender, DataGridSortingEventArgs e)
    {
        var column = e.Column;

        if (column.SortMemberPath != nameof(LLDPCDPPackageInfo.IPAddress))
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
        ((ListCollectionView)_viewModel.ResultsView).CustomSort = Comparer<LLDPCDPPackageInfo>.Create((x, y) =>
            direction == ListSortDirection.Ascending
                ? LLDPCDPPackageInfo.CompareAddresses(x, y)
                : LLDPCDPPackageInfo.CompareAddresses(y, x));
    }

    public void OnViewHide()
    {
        _viewModel.OnViewHide();
    }

    public void OnClose()
    {
        _viewModel.OnClose();
    }

    public void OnViewVisible()
    {
        _viewModel.OnViewVisible();
    }
}
