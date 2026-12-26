using NETworkManager.Navigation;
using NETworkManager.Utilities.WPF;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class WakeOnLANView : IApplicationRequestHandler
{
    private readonly WakeOnLANViewModel _viewModel = new();

    public WakeOnLANView()
    {
        InitializeComponent();
        DataContext = _viewModel;

        // A MAC address picked from the history gets the broadcast address it was last used with (not a typed one)
        ComboBoxPickHelper.OnItemPicked(ComboBoxMACAddress, item =>
        {
            if (item is string macAddress)
                _viewModel.ApplyMACAddressHistory(macAddress);
        });
    }

    public void Open(ApplicationRequest request)
    {
        if (request.Profile != null)
            _viewModel.WakeUp(request.Profile, request.Start);
        else
            _viewModel.WakeUp(request.Target, (request as WakeOnLANRequest)?.Broadcast, request.Start);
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
