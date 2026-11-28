using System.Windows;
using NETworkManager.ViewModels;

namespace NETworkManager.Views;

public partial class LatencyWidgetView
{
    /// <summary>
    ///     Below this width the targets are shown one below the other also in their own row (narrow window).
    /// </summary>
    private const double CompactWidth = 500;

    /// <summary>
    ///     From this width the targets are shown in two columns next to another widget (1/3 of a big screen), if there
    ///     are more than <see cref="MaxTargetsInOneColumn" />.
    /// </summary>
    private const double TwoColumnsWidth = 600;

    /// <summary>
    ///     Up to this number of targets they are always one below the other next to another widget.
    /// </summary>
    private const int MaxTargetsInOneColumn = 3;

    /// <summary>
    ///     The widget is shown next to another widget (1/3 of the width), see <see cref="SetNextToOtherWidget" />.
    /// </summary>
    private bool _isNextToOtherWidget;

    public static readonly DependencyProperty IsCompactProperty = DependencyProperty.Register(nameof(IsCompact),
        typeof(bool), typeof(LatencyWidgetView), new PropertyMetadata(false));

    public static readonly DependencyProperty CompactColumnsProperty = DependencyProperty.Register(
        nameof(CompactColumns), typeof(int), typeof(LatencyWidgetView), new PropertyMetadata(1));

    private readonly LatencyWidgetViewModel _viewModel = new();

    public LatencyWidgetView()
    {
        InitializeComponent();
        DataContext = _viewModel;

        SizeChanged += (_, e) =>
        {
            if (e.WidthChanged)
                UpdateIsCompact();
        };

        // Two columns depend on the number of targets
        _viewModel.Targets.CollectionChanged += (_, _) => UpdateIsCompact();
    }

    /// <summary>
    ///     The targets are shown one below the other: next to another widget (always, also in a wide window) or if the
    ///     widget is narrow; otherwise side by side (own row).
    /// </summary>
    public bool IsCompact
    {
        get => (bool)GetValue(IsCompactProperty);
        private set => SetValue(IsCompactProperty, value);
    }

    /// <summary>
    ///     Number of columns of the targets while they are one below the other (<see cref="IsCompact" />): 2 next to
    ///     another widget on a big screen with more than 3 targets, otherwise 1.
    /// </summary>
    public int CompactColumns
    {
        get => (int)GetValue(CompactColumnsProperty);
        private set => SetValue(CompactColumnsProperty, value);
    }

    /// <summary>
    ///     Called by the dashboard when the widget is placed next to another widget (the speed test) or in its own row.
    /// </summary>
    /// <param name="isNextToOtherWidget">The widget is shown next to another widget.</param>
    public void SetNextToOtherWidget(bool isNextToOtherWidget)
    {
        _isNextToOtherWidget = isNextToOtherWidget;

        UpdateIsCompact();
    }

    private void UpdateIsCompact()
    {
        IsCompact = _isNextToOtherWidget || ActualWidth < CompactWidth;

        // Narrow (own row): always one column
        CompactColumns = _isNextToOtherWidget && ActualWidth >= TwoColumnsWidth &&
                         _viewModel.Targets.Count > MaxTargetsInOneColumn
            ? 2
            : 1;
    }

    /// <summary>
    ///     Starts the pings (the dashboard is shown and the check is enabled).
    /// </summary>
    public void Start()
    {
        _viewModel.Start();
    }

    /// <summary>
    ///     Stops the pings (dashboard hidden, window minimized, widget hidden or check disabled).
    /// </summary>
    public void Stop()
    {
        _viewModel.Stop();
    }

    /// <summary>
    ///     Starts again if it runs (e.g. after a network change).
    /// </summary>
    public void Restart()
    {
        _viewModel.Restart();
    }
}
