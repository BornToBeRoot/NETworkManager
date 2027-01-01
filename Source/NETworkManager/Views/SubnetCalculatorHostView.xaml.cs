using NETworkManager.Navigation;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class SubnetCalculatorHostView : IApplicationRequestHandler
{
    private readonly SubnetCalculatorHostViewModel _viewModel = new();

    public SubnetCalculatorHostView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    public void Open(ApplicationRequest request)
    {
        _viewModel.AddTab(request);
    }

    public void OnViewHide()
    {
        _viewModel.OnViewHide();
    }

    public void OnViewVisible()
    {
        _viewModel.OnViewVisible();
    }
}