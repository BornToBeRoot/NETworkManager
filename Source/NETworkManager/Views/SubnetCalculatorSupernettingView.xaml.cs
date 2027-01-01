using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class SubnetCalculatorSupernettingView
{
    private readonly SubnetCalculatorSupernettingViewModel _viewModel = new();

    public SubnetCalculatorSupernettingView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    public void Calculate(string subnet1, string subnet2, bool start)
    {
        _viewModel.Calculate(subnet1, subnet2, start);
    }
}