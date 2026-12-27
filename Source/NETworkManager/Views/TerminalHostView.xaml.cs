using NETworkManager.Controls;
using NETworkManager.Navigation;
using NETworkManager.Utilities.WPF;
using NETworkManager.ViewModels;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace NETworkManager.Views;

public partial class TerminalHostView : IApplicationRequestHandler
{
    private readonly TerminalHostViewModel _viewModel = new();

    public TerminalHostView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    private void TabLayout_IsEmptyChanged(object sender, RoutedPropertyChangedEventArgs<bool> e)
    {
        // After a tab was moved to a split area, or an empty split area was removed
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            StartPage.Visibility = DragablzTabItem.GetTabItems(TabLayout).Any()
                ? Visibility.Collapsed
                : Visibility.Visible;
        });
    }

    public async void Open(ApplicationRequest request)
    {
        // Wait for the interface to load, before displaying the dialog to connect a new profile...
        // MahApps will throw an exception...
        if (!await this.WaitForLoadedAsync())
            return;

        if (!_viewModel.HasConsoles)
            return;

        if (request.Profile != null)
            _viewModel.ConnectProfile(request.Profile);
        else
            _viewModel.Open(request.Target, (request as TerminalRequest)?.Console);
    }

    public void OnViewHide()
    {
        _viewModel.OnViewHide();
    }

    public void OnViewVisible()
    {
        _viewModel.OnViewVisible();
    }

    public void FocusEmbeddedWindow()
    {
        _viewModel.FocusEmbeddedWindow();
    }
}
