using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using NETworkManager.Controls;
using NETworkManager.Models.Network;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class SNTPLookupView : IDragablzTabItem
{
    private readonly SNTPLookupViewModel _viewModel;

    public SNTPLookupView(Guid tabId, string sntpServer = null, bool start = true)
    {
        InitializeComponent();

        _viewModel = new SNTPLookupViewModel(tabId, sntpServer, start);

        DataContext = _viewModel;

        Dispatcher.ShutdownStarted += Dispatcher_ShutdownStarted;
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
        var column = e.Column;

        if (column.SortMemberPath != nameof(SNTPLookupInfo.IPEndPoint))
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
        ((ListCollectionView)_viewModel.ResultsView).CustomSort = Comparer<SNTPLookupInfo>.Create((x, y) =>
            direction == ListSortDirection.Ascending
                ? SNTPLookupInfo.CompareIPEndPoints(x, y)
                : SNTPLookupInfo.CompareIPEndPoints(y, x));
    }
}