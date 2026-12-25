using NETworkManager.Models.HostsFileEditor;
using NETworkManager.ViewModels;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace NETworkManager.Views;

public partial class HostsFileEditorView
{
    private readonly HostsFileEditorViewModel _viewModel = new();

    public HostsFileEditorView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    public void OnViewHide()
    {
        _viewModel.OnViewHide();
    }

    public void OnViewVisible()
    {
        _viewModel.OnViewVisible();
    }

    private void ContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        _viewModel.OnContextMenuOpened();
    }

    private void DataGridRow_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_viewModel.EditEntryCommand.CanExecute(null))
            _viewModel.EditEntryCommand.Execute(null);
    }

    private void DataGrid_OnSorting(object sender, DataGridSortingEventArgs e)
    {
        var column = e.Column;

        if (column.SortMemberPath != nameof(HostsFileEntry.IPAddress))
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
        ((ListCollectionView)_viewModel.ResultsView).CustomSort = Comparer<HostsFileEntry>.Create((x, y) =>
            direction == ListSortDirection.Ascending
                ? HostsFileEntry.CompareIPAddresses(x, y)
                : HostsFileEntry.CompareIPAddresses(y, x));
    }
}
