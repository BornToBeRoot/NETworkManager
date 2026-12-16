using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NETworkManager.Utilities;
using NETworkManager.Utilities.WPF;

namespace NETworkManager.Controls;

/// <summary>
///     Status message of a tool (e.g. below the input: an error, "canceled by user", "magic packet sent"): an icon and
///     the text in the color of the <see cref="Level" /> - info gray (<see cref="StatusLevel.None" />), success green,
///     warning yellow, error red. A message with more than <see cref="MaxLines" /> lines (e.g. one error per host) shows
///     the first lines and a link to show all. The look is defined by the style <c>DefaultStatusMessageText</c> of the
///     application (TextBlockStyles.xaml, implicit style).
/// </summary>
public class StatusMessageText : Control
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text),
        typeof(string), typeof(StatusMessageText), new PropertyMetadata(null, OnTextChanged));

    public static readonly DependencyProperty LevelProperty = DependencyProperty.Register(nameof(Level),
        typeof(StatusLevel), typeof(StatusMessageText), new PropertyMetadata(StatusLevel.None));

    public static readonly DependencyProperty MaxLinesProperty = DependencyProperty.Register(nameof(MaxLines),
        typeof(int), typeof(StatusMessageText), new PropertyMetadata(5, OnDisplayChanged));

    public static readonly DependencyProperty IsExpandedProperty = DependencyProperty.Register(nameof(IsExpanded),
        typeof(bool), typeof(StatusMessageText), new PropertyMetadata(false, OnDisplayChanged));

    private static readonly DependencyPropertyKey DisplayTextPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(DisplayText), typeof(string), typeof(StatusMessageText), new PropertyMetadata(null));

    public static readonly DependencyProperty DisplayTextProperty = DisplayTextPropertyKey.DependencyProperty;

    private static readonly DependencyPropertyKey HiddenLineCountPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(HiddenLineCount), typeof(int), typeof(StatusMessageText), new PropertyMetadata(0));

    public static readonly DependencyProperty HiddenLineCountProperty = HiddenLineCountPropertyKey.DependencyProperty;

    private static readonly DependencyPropertyKey LinkTextPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(LinkText), typeof(string), typeof(StatusMessageText), new PropertyMetadata(null));

    public static readonly DependencyProperty LinkTextProperty = LinkTextPropertyKey.DependencyProperty;

    public static readonly DependencyProperty ShowMoreTextFormatProperty = DependencyProperty.Register(
        nameof(ShowMoreTextFormat), typeof(string), typeof(StatusMessageText),
        new PropertyMetadata("Show {0} more", OnDisplayChanged));

    public static readonly DependencyProperty ShowLessTextProperty = DependencyProperty.Register(nameof(ShowLessText),
        typeof(string), typeof(StatusMessageText), new PropertyMetadata("Show less", OnDisplayChanged));

    /// <summary>
    ///     Message (can have several lines).
    /// </summary>
    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>
    ///     Level of the message (icon and color).
    /// </summary>
    public StatusLevel Level
    {
        get => (StatusLevel)GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    /// <summary>
    ///     Lines shown until the message is expanded (default 5), 0 for all lines.
    /// </summary>
    public int MaxLines
    {
        get => (int)GetValue(MaxLinesProperty);
        set => SetValue(MaxLinesProperty, value);
    }

    /// <summary>
    ///     All lines are shown. Collapsed again when the message is cleared (e.g. a new scan).
    /// </summary>
    public bool IsExpanded
    {
        get => (bool)GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    /// <summary>
    ///     Text that is shown: the first <see cref="MaxLines" /> lines, or all if expanded.
    /// </summary>
    public string DisplayText => (string)GetValue(DisplayTextProperty);

    /// <summary>
    ///     Number of lines that are hidden (0 if expanded or the message is short).
    /// </summary>
    public int HiddenLineCount => (int)GetValue(HiddenLineCountProperty);

    /// <summary>
    ///     Text of the link below the message ("Show 3 more" / "Show less"), null if the message is short.
    /// </summary>
    public string LinkText => (string)GetValue(LinkTextProperty);

    /// <summary>
    ///     Format of the link text to show all lines, {0} = number of hidden lines (set by the style, localized).
    /// </summary>
    public string ShowMoreTextFormat
    {
        get => (string)GetValue(ShowMoreTextFormatProperty);
        set => SetValue(ShowMoreTextFormatProperty, value);
    }

    /// <summary>
    ///     Link text to show only the first lines again (set by the style, localized).
    /// </summary>
    public string ShowLessText
    {
        get => (string)GetValue(ShowLessTextProperty);
        set => SetValue(ShowLessTextProperty, value);
    }

    /// <summary>
    ///     Shows all lines / only the first lines.
    /// </summary>
    public ICommand ToggleExpandedCommand => new RelayCommand(_ => IsExpanded = !IsExpanded);

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (StatusMessageText)d;

        // A new message (cleared before a new scan) starts collapsed
        if (string.IsNullOrEmpty((string)e.NewValue))
            control.IsExpanded = false;

        control.UpdateDisplayText();
    }

    private static void OnDisplayChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((StatusMessageText)d).UpdateDisplayText();
    }

    private void UpdateDisplayText()
    {
        var firstLines = StringHelper.GetFirstLines(Text, MaxLines, out var hiddenLines);

        SetValue(DisplayTextPropertyKey, IsExpanded ? Text : firstLines);
        SetValue(HiddenLineCountPropertyKey, IsExpanded ? 0 : hiddenLines);
        SetValue(LinkTextPropertyKey, hiddenLines == 0
            ? null
            : IsExpanded
                ? ShowLessText
                : string.Format(ShowMoreTextFormat ?? "{0}", hiddenLines));
    }
}
