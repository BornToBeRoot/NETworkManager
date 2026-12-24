using NETworkManager.Navigation;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class SNTPLookupHostView : IApplicationRequestHandler
{
    private readonly SNTPLookupHostViewModel _viewModel = new();

    public SNTPLookupHostView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    public void Open(ApplicationRequest request)
    {
        _viewModel.AddTab(request.Target, request.Start);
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