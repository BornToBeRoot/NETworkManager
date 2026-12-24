using System;
using System.Windows;
using System.Windows.Threading;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.Views;

public partial class RemoteDesktopConnectChildWindow
{
    public RemoteDesktopConnectChildWindow()
    {
        InitializeComponent();
    }

    private void ChildWindow_OnLoaded(object sender, RoutedEventArgs e)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(delegate
        {
            // "Connect as...": name and host of the profile can't be changed
            FocusHelper.FocusAtEnd(ComboBoxHost.IsEnabled ? ComboBoxHost : TextBoxUsername);
        }));
    }
}
