using System;
using System.Windows;
using NETworkManager.Controls;
using NETworkManager.Navigation;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class SubnetCalculatorView : IDragablzTabItem
{
    private readonly SubnetCalculatorViewModel _viewModel;

    public SubnetCalculatorView(Guid tabId, ApplicationRequest request = null)
    {
        InitializeComponent();

        _viewModel = new SubnetCalculatorViewModel(tabId, request);

        DataContext = _viewModel;
    }

    public void CloseTab()
    {
        _viewModel.OnClose();
    }

    private void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        _viewModel.OnLoaded();
    }
}
