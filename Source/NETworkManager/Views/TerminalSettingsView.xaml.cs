using System.Windows;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class TerminalSettingsView
{
    private readonly TerminalSettingsViewModel _viewModel = new();

    public TerminalSettingsView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    private void TextBoxApplicationFilePath_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            return;

        var files = (string[])e.Data.GetData(DataFormats.FileDrop);

        if (files != null)
            _viewModel.SetFilePathFromDragDrop(files[0]);
    }

    private void TextBoxApplicationFilePath_PreviewDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
    }
}