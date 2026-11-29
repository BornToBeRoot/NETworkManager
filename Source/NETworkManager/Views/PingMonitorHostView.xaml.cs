using System.Windows;
using System.Windows.Controls;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class PingMonitorHostView : IApplicationRequestHandler
{
    private readonly PingMonitorHostViewModel _viewModel = new();

    public PingMonitorHostView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    public void Open(ApplicationRequest request)
    {
        if (request.Profile != null)
            _viewModel.AddHost(request.Profile, request.Start);
        else
            _viewModel.AddHost(request.Target, request.Start, (request as PingMonitorRequest)?.Port);
    }

    public void OnViewHide()
    {
        _viewModel.OnViewHide();
    }

    public void OnViewVisible()
    {
        _viewModel.OnViewVisible();
    }

    /// <summary>
    ///     Opens the actions context menu (all hosts / group) on a normal click (not just right-click), so it
    ///     works the same way for mouse, touch and keyboard activation. PlacementTarget is set
    ///     explicitly since it isn't populated automatically when opening the menu this way, and
    ///     the menu items rely on it to reach the group name (see Button.Tag in the XAML).
    /// </summary>
    private void ActionsButton_Click(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        button.ContextMenu.PlacementTarget = button;
        button.ContextMenu.IsOpen = true;
    }

    /// <summary>
    ///     Restores the state of a group (expanded / collapsed by the user): the group containers are created again when
    ///     the hosts are filtered.
    /// </summary>
    private void GroupExpander_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is Expander { Tag: { } group } expander)
            expander.IsExpanded = _viewModel.IsGroupExpanded(group.ToString());
    }

    private void GroupExpander_Expanded(object sender, RoutedEventArgs e)
    {
        // Only the group itself, not the expander of a host inside it (routed event)
        if (ReferenceEquals(e.OriginalSource, sender) && sender is Expander { Tag: { } group })
            _viewModel.SetGroupExpanded(group.ToString(), true);
    }

    private void GroupExpander_Collapsed(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, sender) && sender is Expander { Tag: { } group })
            _viewModel.SetGroupExpanded(group.ToString(), false);
    }

    /// <summary>
    ///     A host picked from the open history list gets the options it was last used with (a typed host that matches an
    ///     entry of the history is not changed).
    /// </summary>
    private void ComboBoxHost_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox { IsDropDownOpen: true } && e.AddedItems is [string host])
            _viewModel.ApplyHostHistory(host);
    }
}
