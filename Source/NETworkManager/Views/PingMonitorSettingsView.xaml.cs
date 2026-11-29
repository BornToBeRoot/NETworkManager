using System.Windows.Input;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class PingMonitorSettingsView
{
    private readonly PingMonitorSettingsViewModel _viewModel = new();

    public PingMonitorSettingsView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    private void DataGridRow_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel.EditPortProfileCommand.CanExecute(null))
            _viewModel.EditPortProfileCommand.Execute(null);
    }
}
