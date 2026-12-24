using System;
using System.Windows;
using System.Windows.Threading;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.Views;

public partial class PuTTYConnectChildWindow
{
    public PuTTYConnectChildWindow()
    {
        InitializeComponent();
    }

    private void ChildWindow_OnLoaded(object sender, RoutedEventArgs e)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(delegate
        {
            // The serial line replaces the host if "Serial" is the default connection mode
            FocusHelper.FocusAtEnd(ComboBoxHost.Visibility == Visibility.Visible ? ComboBoxHost : ComboBoxSerialLine);
        }));
    }
}
