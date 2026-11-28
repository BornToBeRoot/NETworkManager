using System.Windows;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class WiFiWidgetView
{
    public static readonly DependencyProperty IsWideProperty = DependencyProperty.Register(nameof(IsWide),
        typeof(bool), typeof(WiFiWidgetView), new PropertyMetadata(false));

    private readonly WiFiWidgetViewModel _viewModel = new();

    public WiFiWidgetView()
    {
        InitializeComponent();
        DataContext = _viewModel;

        SizeChanged += (_, e) =>
        {
            if (e.WidthChanged)
                IsWide = e.NewSize.Width >= DashboardView.TwoColumnsMinWidth;
        };
    }

    /// <summary>
    ///     The values are shown in two columns (channel and link speed next to network, BSSID and signal): the widget
    ///     is wide enough, see <see cref="DashboardView.TwoColumnsMinWidth" />.
    /// </summary>
    public bool IsWide
    {
        get => (bool)GetValue(IsWideProperty);
        private set => SetValue(IsWideProperty, value);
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
}
