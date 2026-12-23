using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class IPScannerSettingsView
{
    private readonly IPScannerSettingsViewModel _viewModel = new();

    public IPScannerSettingsView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    private void DataGridRow_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel.EditCustomCommandCommand.CanExecute(null))
            _viewModel.EditCustomCommandCommand.Execute(null);
    }
}