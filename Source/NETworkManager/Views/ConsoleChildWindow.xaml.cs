using System;
using System.Windows;
using System.Windows.Threading;
using NETworkManager.Utilities.WPF;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class ConsoleChildWindow
{
    public ConsoleChildWindow()
    {
        InitializeComponent();
    }

    private void ChildWindow_OnLoaded(object sender, RoutedEventArgs e)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(delegate
        {
            FocusHelper.FocusAtEnd(TextBoxName);
        }));
    }

    private void TextBoxFilePath_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files)
            ((ConsoleViewModel)DataContext).FilePath = files[0];
    }

    private void TextBoxFilePath_PreviewDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
    }
}
