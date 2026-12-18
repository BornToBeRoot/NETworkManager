using System.Windows;
using System.Windows.Controls;
using NETworkManager.Navigation;
using NETworkManager.Utilities.WPF;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class PingMonitorHostView : IApplicationRequestHandler
{
    private readonly PingMonitorHostViewModel _viewModel = new();

    public PingMonitorHostView()
    {
        InitializeComponent();
        DataContext = _viewModel;

        // The text as shown, also if it is invalid for the protocol (converted when the protocol is switched)
        ComboBoxHost.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,
            new TextChangedEventHandler((_, e) =>
            {
                if (e.OriginalSource is TextBox textBox)
                    _viewModel.SetHostText(textBox.Text);
            }));

        // A host picked from the history gets the options it was last used with (not a typed host)
        ComboBoxPickHelper.OnItemPicked(ComboBoxHost, item =>
        {
            if (item is string host)
                _viewModel.ApplyHostHistory(host);
        });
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
}
