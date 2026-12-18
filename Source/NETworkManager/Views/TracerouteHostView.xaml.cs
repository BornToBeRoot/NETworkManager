using NETworkManager.Navigation;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class TracerouteHostView : IApplicationRequestHandler
{
    private readonly TracerouteHostViewModel _viewModel = new();

    public TracerouteHostView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    public void Open(ApplicationRequest request)
    {
        if (request.Profile != null)
            _viewModel.AddTab(request.Profile, request.Start);
        else
            _viewModel.AddTab(request.Target, request.Start, (request as TracerouteRequest)?.Mode);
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
