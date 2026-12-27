using System;
using System.Windows;
using System.Windows.Threading;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.Views;

public partial class TerminalConnectChildWindow
{
    public TerminalConnectChildWindow()
    {
        InitializeComponent();
    }

    private void ChildWindow_OnLoaded(object sender, RoutedEventArgs e)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(delegate
        {
            if (ComboBoxHost.Visibility == Visibility.Visible)
                FocusHelper.FocusAtEnd(ComboBoxHost);
            else if (TextBoxCommand.Visibility == Visibility.Visible)
                FocusHelper.FocusAtEnd(TextBoxCommand);
            else
                FocusHelper.FocusAtEnd(TextBoxAdditionalCommandLine);
        }));
    }
}
