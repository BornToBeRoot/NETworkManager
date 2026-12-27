using System.Windows.Input;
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

    private void DataGridRow_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel.EditConsoleCommand.CanExecute(null))
            _viewModel.EditConsoleCommand.Execute(null);
    }
}
