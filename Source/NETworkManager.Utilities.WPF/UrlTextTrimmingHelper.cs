using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NETworkManager.Utilities.WPF;

/// <summary>
///     Attached property to show a URL in a <see cref="TextBlock" /> that is trimmed by the available width: the longest
///     form of <see cref="UrlTrimming.GetCandidates" /> that fits (e.g. "https://example.com/…/healthz"), otherwise the
///     URL trimmed at the end (set <see cref="TextBlock.TextTrimming" /> to <c>CharacterEllipsis</c>). Use
///     <see cref="UrlProperty" /> instead of <see cref="TextBlock.Text" />; the TextBlock must get its width from the
///     layout (e.g. a star column), not from its text.
/// </summary>
public static class UrlTextTrimmingHelper
{
    /// <summary>
    ///     URL to show.
    /// </summary>
    public static readonly DependencyProperty UrlProperty = DependencyProperty.RegisterAttached(
        "Url", typeof(string), typeof(UrlTextTrimmingHelper), new PropertyMetadata(null, OnUrlChanged));

    public static string GetUrl(DependencyObject element)
    {
        return (string)element.GetValue(UrlProperty);
    }

    public static void SetUrl(DependencyObject element, string value)
    {
        element.SetValue(UrlProperty, value);
    }

    private static void OnUrlChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock textBlock)
            return;

        textBlock.SizeChanged -= TextBlock_SizeChanged;

        if (e.NewValue != null)
            textBlock.SizeChanged += TextBlock_SizeChanged;

        Update(textBlock);
    }

    private static void TextBlock_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.WidthChanged)
            Update((TextBlock)sender);
    }

    private static void Update(TextBlock textBlock)
    {
        var candidates = UrlTrimming.GetCandidates(GetUrl(textBlock));

        if (candidates.Count == 0)
        {
            textBlock.Text = string.Empty;
            return;
        }

        var width = textBlock.ActualWidth - textBlock.Padding.Left - textBlock.Padding.Right;

        // Not measured yet: the full URL (updated on the first size change)
        var text = candidates[0];

        if (width > 0)
        {
            var typeface = new Typeface(textBlock.FontFamily, textBlock.FontStyle, textBlock.FontWeight,
                textBlock.FontStretch);
            var pixelsPerDip = PresentationSource.FromVisual(textBlock)?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;

            foreach (var candidate in candidates)
            {
                var formattedText = new FormattedText(candidate, CultureInfo.CurrentUICulture,
                    textBlock.FlowDirection, typeface, textBlock.FontSize, Brushes.Black, pixelsPerDip);

                if (formattedText.WidthIncludingTrailingWhitespace <= width)
                {
                    text = candidate;
                    break;
                }
            }
        }

        // Nothing fits: the URL, trimmed at the end by the TextBlock (TextTrimming)
        if (textBlock.Text != text)
            textBlock.Text = text;
    }
}
