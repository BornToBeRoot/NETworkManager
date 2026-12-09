using System;
using System.Windows;
using System.Windows.Controls;

namespace NETworkManager.Controls;

/// <summary>
///     Part of a <see cref="ResultHeaderPanel" />, set with <see cref="ResultHeaderPanel.SlotProperty" />.
/// </summary>
public enum ResultHeaderSlot
{
    /// <summary>Header text on the left (e.g. "Result").</summary>
    Title,

    /// <summary>Counters of the result (e.g. "● 10 up · ● 2 down"), right of the title or on the second line.</summary>
    Summary,

    /// <summary>Gets the remaining width (e.g. "Last scan at ..." - trims first).</summary>
    Fill,

    /// <summary>Controls on the right (e.g. automatic scan, search, actions).</summary>
    Tools
}

/// <summary>
///     Header of a result (IP Scanner, Port Scanner, Ping Monitor, WiFi): title, summary (counters), fill and tools in
///     one line. If the line is too narrow for all of them (the fill with at least <see cref="MinFillWidth" />), the
///     summary moves to a second line below the title - counters are never trimmed. Each child sets its part with
///     <see cref="SlotProperty" />; collapsed children take no space. Parts are centered vertically including their
///     margin, so the title (`HeaderTextBlock`) needs `Margin="0"`.
/// </summary>
public class ResultHeaderPanel : Panel
{
    public static readonly DependencyProperty SlotProperty =
        DependencyProperty.RegisterAttached(
            "Slot",
            typeof(ResultHeaderSlot),
            typeof(ResultHeaderPanel),
            new FrameworkPropertyMetadata(ResultHeaderSlot.Title, FrameworkPropertyMetadataOptions.AffectsParentMeasure));

    public static void SetSlot(UIElement element, ResultHeaderSlot value) => element.SetValue(SlotProperty, value);

    public static ResultHeaderSlot GetSlot(UIElement element) => (ResultHeaderSlot)element.GetValue(SlotProperty);

    /// <summary>
    ///     Horizontal space between the parts.
    /// </summary>
    public static readonly DependencyProperty SpacingProperty =
        DependencyProperty.Register(nameof(Spacing), typeof(double), typeof(ResultHeaderPanel),
            new FrameworkPropertyMetadata(20.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double Spacing
    {
        get => (double)GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    /// <summary>
    ///     Space between the first line and the summary on the second line.
    /// </summary>
    public static readonly DependencyProperty RowSpacingProperty =
        DependencyProperty.Register(nameof(RowSpacing), typeof(double), typeof(ResultHeaderPanel),
            new FrameworkPropertyMetadata(10.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double RowSpacing
    {
        get => (double)GetValue(RowSpacingProperty);
        set => SetValue(RowSpacingProperty, value);
    }

    /// <summary>
    ///     Width the fill keeps in one line (less if it needs less) before the summary moves to the second line.
    /// </summary>
    public static readonly DependencyProperty MinFillWidthProperty =
        DependencyProperty.Register(nameof(MinFillWidth), typeof(double), typeof(ResultHeaderPanel),
            new FrameworkPropertyMetadata(150.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double MinFillWidth
    {
        get => (double)GetValue(MinFillWidthProperty);
        set => SetValue(MinFillWidthProperty, value);
    }

    // Layout of the last measure (used by the arrange)
    private bool _isSummaryInline = true;
    private double _firstLineHeight;

    protected override Size MeasureOverride(Size availableSize)
    {
        var unlimited = new Size(double.PositiveInfinity, double.PositiveInfinity);

        foreach (UIElement child in InternalChildren)
            child.Measure(unlimited);

        var title = Get(ResultHeaderSlot.Title);
        var summary = Get(ResultHeaderSlot.Summary);
        var fill = Get(ResultHeaderSlot.Fill);
        var tools = Get(ResultHeaderSlot.Tools);

        var fillMin = Math.Min(WidthOf(fill), MinFillWidth);
        var inlineWidth = SumWithSpacing(WidthOf(title), WidthOf(summary), fillMin, WidthOf(tools));

        _isSummaryInline = !IsShown(summary) || double.IsPositiveInfinity(availableSize.Width) ||
                           inlineWidth <= availableSize.Width;

        // The fill gets what is left of the line
        if (IsShown(fill))
        {
            var others = _isSummaryInline
                ? SumWithSpacing(WidthOf(title), WidthOf(summary), WidthOf(tools))
                : SumWithSpacing(WidthOf(title), WidthOf(tools));
            var fillWidth = double.IsPositiveInfinity(availableSize.Width)
                ? double.PositiveInfinity
                : Math.Max(0, availableSize.Width - others - Spacing);

            fill.Measure(new Size(fillWidth, availableSize.Height));
        }

        _firstLineHeight = Math.Max(Math.Max(HeightOf(title), HeightOf(tools)), HeightOf(fill));

        if (_isSummaryInline)
            _firstLineHeight = Math.Max(_firstLineHeight, HeightOf(summary));

        var height = _isSummaryInline ? _firstLineHeight : _firstLineHeight + RowSpacing + HeightOf(summary);

        var width = double.IsPositiveInfinity(availableSize.Width)
            ? SumWithSpacing(WidthOf(title), WidthOf(summary), WidthOf(fill), WidthOf(tools))
            : availableSize.Width;

        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var title = Get(ResultHeaderSlot.Title);
        var summary = Get(ResultHeaderSlot.Summary);
        var fill = Get(ResultHeaderSlot.Fill);
        var tools = Get(ResultHeaderSlot.Tools);

        var x = 0.0;

        // Left: title, summary (if in the first line)
        if (IsShown(title))
        {
            ArrangeInLine(title, x, WidthOf(title));
            x += WidthOf(title) + Spacing;
        }

        if (IsShown(summary))
        {
            if (_isSummaryInline)
            {
                ArrangeInLine(summary, x, WidthOf(summary));
                x += WidthOf(summary) + Spacing;
            }
            else
            {
                summary.Arrange(new Rect(0, _firstLineHeight + RowSpacing, WidthOf(summary), HeightOf(summary)));
            }
        }

        // Right: tools, the fill between
        var toolsX = Math.Max(x, finalSize.Width - WidthOf(tools));

        if (IsShown(tools))
            ArrangeInLine(tools, toolsX, WidthOf(tools));

        if (IsShown(fill))
        {
            var fillRight = IsShown(tools) ? toolsX - Spacing : finalSize.Width;

            ArrangeInLine(fill, x, Math.Max(0, fillRight - x));
        }

        // Not shown: children without a known slot, a second child of a slot, or a part without width (e.g. the fill in
        // a narrow header). Arranged empty, otherwise WPF keeps them at their last position (over the other parts)
        foreach (UIElement child in InternalChildren)
        {
            if ((child == title || child == summary || child == fill || child == tools) && IsShown(child))
                continue;

            child.Arrange(new Rect(0, 0, 0, 0));
        }

        return finalSize;
    }

    // Centered vertically in the first line
    private void ArrangeInLine(UIElement element, double x, double width)
    {
        var height = Math.Min(element.DesiredSize.Height, _firstLineHeight);

        element.Arrange(new Rect(x, (_firstLineHeight - height) / 2, width, height));
    }

    // First visible child of the slot
    private UIElement Get(ResultHeaderSlot slot)
    {
        foreach (UIElement child in InternalChildren)
        {
            if (child.Visibility != Visibility.Collapsed && GetSlot(child) == slot)
                return child;
        }

        return null;
    }

    private static bool IsShown(UIElement element) => element != null && element.DesiredSize.Width > 0;

    private static double WidthOf(UIElement element) => IsShown(element) ? element.DesiredSize.Width : 0;

    private static double HeightOf(UIElement element) => element?.DesiredSize.Height ?? 0;

    // Sum of the widths of the shown parts and the spacing between them
    private double SumWithSpacing(params double[] widths)
    {
        var sum = 0.0;
        var count = 0;

        foreach (var width in widths)
        {
            if (width <= 0)
                continue;

            sum += width;
            count++;
        }

        return count > 1 ? sum + (count - 1) * Spacing : sum;
    }
}
