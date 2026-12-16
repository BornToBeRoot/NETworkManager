using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using NETworkManager.Utilities;

namespace NETworkManager.Utilities.WPF;

/// <summary>
///     Attached properties that convert text pasted (or dropped) into a TextBox or an editable ComboBox:
///     <list type="bullet">
///         <item>
///             <see cref="ConvertMultilineToSemicolonProperty" />: multiline text (e.g. a column pasted from Excel)
///             becomes a semicolon-separated single line. Without this the single-line TextBox
///             (<see cref="TextBox.AcceptsReturn" /> is <c>false</c>) drops everything after the first line.
///         </item>
///         <item>
///             <see cref="ConvertUrlsToHostsProperty" />: a URL (e.g. "https://borntoberoot.net/docs", copied from a
///             browser) becomes its host, see <see cref="InputConverter.ConvertUrlsToHosts" />.
///         </item>
///     </list>
///     The data of the paste is replaced in <see cref="DataObject.PastingEvent" /> and the default paste inserts it, so
///     undo, read-only inputs and drag &amp; drop work as usual and the system clipboard is never modified.
/// </summary>
public static class PasteBehavior
{
    public static readonly DependencyProperty ConvertMultilineToSemicolonProperty =
        DependencyProperty.RegisterAttached(
            "ConvertMultilineToSemicolon",
            typeof(bool),
            typeof(PasteBehavior),
            new PropertyMetadata(false, OnChanged));

    public static void SetConvertMultilineToSemicolon(UIElement element, bool value) =>
        element.SetValue(ConvertMultilineToSemicolonProperty, value);

    public static bool GetConvertMultilineToSemicolon(UIElement element) =>
        (bool)element.GetValue(ConvertMultilineToSemicolonProperty);

    public static readonly DependencyProperty ConvertUrlsToHostsProperty =
        DependencyProperty.RegisterAttached(
            "ConvertUrlsToHosts",
            typeof(bool),
            typeof(PasteBehavior),
            new PropertyMetadata(false, OnChanged));

    public static void SetConvertUrlsToHosts(UIElement element, bool value) =>
        element.SetValue(ConvertUrlsToHostsProperty, value);

    public static bool GetConvertUrlsToHosts(UIElement element) =>
        (bool)element.GetValue(ConvertUrlsToHostsProperty);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        // The pasting event bubbles from the editable text box inside the ComboBox template.
        if (d is not (ComboBox or TextBox))
            return;

        // Added once, also if both properties are set.
        DataObject.RemovePastingHandler(d, OnPasting);

        if (GetConvertMultilineToSemicolon((UIElement)d) || GetConvertUrlsToHosts((UIElement)d))
            DataObject.AddPastingHandler(d, OnPasting);
    }

    private static void OnPasting(object sender, DataObjectPastingEventArgs e)
    {
        if (sender is not UIElement element)
            return;

        string text;

        try
        {
            text = e.SourceDataObject.GetData(DataFormats.UnicodeText, true) as string;
        }
        catch (ExternalException)
        {
            // Clipboard is locked by another process or its data can't be read (COMException) - default paste.
            return;
        }

        if (text == null)
            return;

        var converted = text;

        // URLs first, line by line (a ";" in a URL belongs to the URL, a line break ends it).
        if (GetConvertUrlsToHosts(element))
            converted = InputConverter.ConvertUrlsToHosts(converted);

        if (GetConvertMultilineToSemicolon(element))
            converted = InputConverter.ConvertMultilineToSemicolon(converted);

        if (converted == text)
            return;

        // The default paste inserts the converted text instead.
        e.DataObject = new DataObject(DataFormats.UnicodeText, converted);
        e.FormatToApply = DataFormats.UnicodeText;
    }
}
