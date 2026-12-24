using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace NETworkManager.Views;

public partial class ImportProfilesChildWindow
{
    public ImportProfilesChildWindow()
    {
        InitializeComponent();
    }

    private void ChildWindow_OnLoaded(object sender, RoutedEventArgs e)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(delegate
        {
            // The selected source, so it can be changed with the arrow keys
            (ListBoxMethods.ItemContainerGenerator.ContainerFromItem(ListBoxMethods.SelectedItem) as ListBoxItem)?.Focus();
        }));
    }
}
