using System.Windows;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class WiFiWidgetView
{
    /// <summary>
    ///     From this width the values are shown in two columns (channel and link speed next to network, BSSID and
    ///     signal): its own row, or 1/3 of a wide window next to the network connection.
    /// </summary>
    private const double WideWidth = 620;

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
                IsWide = e.NewSize.Width >= WideWidth;
        };
    }

    /// <summary>
    ///     The values are shown in two columns (the widget is wide enough), see <see cref="WideWidth" />.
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

    /// <summary>
    ///     Starts again if it runs and removes the signal chart (e.g. after a network change).
    /// </summary>
    public void Restart()
    {
        _viewModel.Restart();
    }
}
