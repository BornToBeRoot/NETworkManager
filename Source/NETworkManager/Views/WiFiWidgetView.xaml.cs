using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class WiFiWidgetView
{
    private readonly WiFiWidgetViewModel _viewModel = new();

    public WiFiWidgetView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    /// <summary>
    ///     Starts reading the connection (the dashboard is shown).
    /// </summary>
    public void Start()
    {
        _viewModel.Start();
    }

    /// <summary>
    ///     Stops reading the connection (dashboard hidden, window minimized, widget hidden).
    /// </summary>
    public void Stop()
    {
        _viewModel.Stop();
    }

    /// <summary>
    ///     Starts again if it runs and removes the signal chart (e.g. after a network change).
    /// </summary>
    public void Restart()
    {
        _viewModel.Restart();
    }
}
