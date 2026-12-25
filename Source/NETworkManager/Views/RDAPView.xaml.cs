using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NETworkManager.Controls;
using NETworkManager.Models.RDAP;
using NETworkManager.Utilities.WPF;
using NETworkManager.ViewModels;
using VisualTreeHelper = System.Windows.Media.VisualTreeHelper;

namespace NETworkManager.Views;

public partial class RDAPView : IDragablzTabItem
{
    private readonly RDAPViewModel _viewModel;

    public RDAPView(Guid tabId, string query = null, RDAPQueryType? queryType = null, bool start = true)
    {
        InitializeComponent();

        _viewModel = new RDAPViewModel(tabId, query, queryType, start);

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

    private void UserControl_OnLoaded(object sender, RoutedEventArgs e)
    {
        _viewModel.OnLoaded();
    }

    private void Dispatcher_ShutdownStarted(object sender, EventArgs e)
    {
        _viewModel.OnClose();
    }

    // The menus of the tables work with the selected rows of the table they were opened on (there are tables for each
    // response)
    private void DataGrid_OnContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var dataGrid = (DataGrid)sender;

        var row = ItemsControl.ContainerFromElement(dataGrid, (DependencyObject)e.OriginalSource) as DataGridRow;

        // A right-click in the details of a contact doesn't select its row.
        if (row is { IsSelected: false })
            dataGrid.SelectedItem = row.Item;

        // "Open in" opens the clicked nameserver, also if several are selected.
        _viewModel.SelectedNameserver = row?.Item as RDAPNameserverItem;
        _viewModel.SelectedRows = dataGrid.Items.GetSelectedItemsInViewOrder<object>(dataGrid.SelectedItems);
    }

    // Fix mouse wheel when using DataGrid (https://stackoverflow.com/a/16235785/4986782)
    private void ScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        var scrollViewer = (ScrollViewer)sender;

        // A table with its own scrollbar (networks, AS numbers) is scrolled first, until it reaches its end.
        for (var element = e.OriginalSource as DependencyObject; element != null && element != scrollViewer;
             element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element))
        {
            if (element is ScrollViewer inner && (e.Delta > 0
                    ? inner.VerticalOffset > 0
                    : inner.VerticalOffset < inner.ScrollableHeight))
                return;
        }

        scrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset - e.Delta);

        e.Handled = true;
    }
}
