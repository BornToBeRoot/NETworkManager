using System;
using System.Windows;
using System.Windows.Threading;

namespace NETworkManager.Views;

public partial class PingMonitorPortProfileChildWindow
{
    public PingMonitorPortProfileChildWindow()
    {
        InitializeComponent();
    }

    private void ChildWindow_OnLoaded(object sender, RoutedEventArgs e)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(delegate
        {
            TextBoxName.Focus();
            TextBoxName.CaretIndex = TextBoxName.Text.Length;
        }));
    }
}
