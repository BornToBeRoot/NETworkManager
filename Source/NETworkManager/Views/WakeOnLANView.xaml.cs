using NETworkManager.Navigation;
using NETworkManager.Profiles;
using NETworkManager.Utilities.WPF;
using NETworkManager.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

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

        // A click on the profile that is already selected (e.g. by the search) doesn't change the selection, but fills
        // it in as well. Also handled events: the ListBoxItem handles the click
        ProfilePanel.AddHandler(MouseLeftButtonUpEvent, new MouseButtonEventHandler((_, e) =>
        {
            if (e.OriginalSource is DependencyObject source &&
                ItemsControl.ContainerFromElement(null, source) is ListBoxItem { DataContext: ProfileInfo profile } &&
                profile == _viewModel.SelectedProfile)
                _viewModel.FillInSelectedProfile();
        }), true);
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
