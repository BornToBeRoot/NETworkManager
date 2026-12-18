using NETworkManager.Navigation;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class DNSLookupHostView : IApplicationRequestHandler
{
    private readonly DNSLookupHostViewModel _viewModel = new();

    public DNSLookupHostView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    public void Open(ApplicationRequest request)
    {
        // E.g. a click on a notification of the tab
        if (request is ShowTabRequest showTabRequest)
        {
            _viewModel.SelectTab(showTabRequest.TabId);
            return;
        }

        if (request.Profile != null)
        {
            _viewModel.AddTab(request.Profile, request.Start);
            return;
        }

        var dnsLookupRequest = request as DNSLookupRequest;

        _viewModel.AddTab(request.Target, dnsLookupRequest?.DNSServer, dnsLookupRequest?.QueryType, request.Start);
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
