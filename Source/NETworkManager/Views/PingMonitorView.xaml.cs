using System;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using NETworkManager.Models.Network;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class PingMonitorView : IPingMonitorHostStatus
{
    private readonly PingMonitorViewModel _viewModel;

    public PingMonitorView(Guid hostId, Action<Guid> removeHostByGuid, (IPAddress ipAddress, string hostname) host,
        string group, HostMonitorMethod method = HostMonitorMethod.ICMP, int port = 0, Uri url = null,
        HttpCheckOptions httpOptions = null)
    {
        InitializeComponent();

        _viewModel = new PingMonitorViewModel(hostId, removeHostByGuid, host, group, method, port, url, httpOptions);

        DataContext = _viewModel;

        Dispatcher.ShutdownStarted += Dispatcher_ShutdownStarted;
    }

    public Guid HostId => _viewModel.HostId;

    public string Group => _viewModel.Group;

    /// <summary>
    /// The underlying view model, exposed so <see cref="ViewModels.PingMonitorHostViewModel"/> can
    /// subscribe to <see cref="PingMonitorViewModel.PropertyChanged"/> for the group up/down
    /// summary. Prefer <see cref="IsReachable"/>/<see cref="IsRunning"/> (via
    /// <see cref="IPingMonitorHostStatus"/>) to just read the current status.
    /// </summary>
    public PingMonitorViewModel ViewModel => _viewModel;

    /// <inheritdoc />
    public bool IsReachable => _viewModel.IsReachable;

    /// <inheritdoc />
    public bool IsRunning => _viewModel.IsRunning;

    /// <inheritdoc />
    public bool IsPending => _viewModel.IsPending;

    public void Start()
    {
        _viewModel.Start();
    }

    public void Stop()
    {
        _viewModel.Stop();
    }

    /// <summary>
    /// Releases resources held by the view model. Must be called when the host is removed.
    /// </summary>
    public void Cleanup()
    {
        // Release the app-lifetime subscription so this transient per-host view (and its
        // view model) is not kept alive until the application shuts down.
        Dispatcher.ShutdownStarted -= Dispatcher_ShutdownStarted;

        _viewModel.Cleanup();
    }

    private void Dispatcher_ShutdownStarted(object sender, EventArgs e)
    {
        Stop();
    }

    /// <summary>
    /// The time of the last status change gets the date after midnight, also for a paused host (no pings).
    /// </summary>
    private void StatusIcon_ToolTipOpening(object sender, ToolTipEventArgs e)
    {
        _viewModel.RefreshStatusTimeText();
    }

    private void Expander_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        _viewModel.RefreshStatusTimeText();
    }

    /// <summary>
    /// Suppresses the host context menu while the pointer is over the chart, so a
    /// right-click drag can be used to zoom into a section instead of opening the menu.
    /// </summary>
    private void Chart_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        e.Handled = true;
    }

    /// <summary>
    /// Opens the context menu of the card below the actions button, without Pause / Resume and Close (the buttons are next
    /// to it; the button has Tag "Actions", see the XAML). Opening it from code doesn't raise ContextMenuOpening, so the
    /// status time is refreshed here too.
    /// </summary>
    private void ActionsButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.RefreshStatusTimeText();

        HostExpander.ContextMenu.PlacementTarget = (Button)sender;
        HostExpander.ContextMenu.IsOpen = true;
    }

    /// <summary>
    /// Clears the placement target set by the actions button, so a right-click on the card shows all actions again
    /// (WPF sets the placement target of a right-click only if it has no local value).
    /// </summary>
    private void ContextMenu_Closed(object sender, RoutedEventArgs e)
    {
        ((ContextMenu)sender).ClearValue(ContextMenu.PlacementTargetProperty);
    }
}