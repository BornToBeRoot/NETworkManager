using System.Windows;
using System.Windows.Controls;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class NetworkInterfaceView : IApplicationRequestHandler
{
    private readonly NetworkInterfaceViewModel _viewModel = new();

    public NetworkInterfaceView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    public void OnViewHide()
    {
        _viewModel.OnViewHide();
    }

    public void OnViewVisible()
    {
        _viewModel.OnViewVisible();
    }

    public void Open(ApplicationRequest request)
    {
        _viewModel.Open(request);
    }

    /// <summary>
    ///     Opens the actions of the interface (network connections, IP Scanner, export) below the button, like the
    ///     Traceroute.
    /// </summary>
    private void ActionsButton_Click(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        button.ContextMenu.PlacementTarget = button;
        button.ContextMenu.IsOpen = true;
    }
}
