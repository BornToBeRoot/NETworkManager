using System.Windows.Controls;

namespace NETworkManager.Utilities.WPF;

/// <summary>
/// Sets the focus to an input, e.g. the first one when a dialog is opened.
/// </summary>
public static class FocusHelper
{
    /// <summary>
    /// Focuses a <see cref="TextBox"/> or an editable <see cref="ComboBox"/> with the cursor after the existing text.
    /// <c>Focus()</c> alone leaves it at the start of a text box and selects the whole text of a combo box (the next key
    /// would replace e.g. a pre-filled host).
    /// </summary>
    /// <param name="input">Text box or editable combo box (visible and loaded).</param>
    public static void FocusAtEnd(Control input)
    {
        var textBox = input as TextBox ?? input.Template?.FindName("PART_EditableTextBox", input) as TextBox;

        if (textBox == null)
        {
            input.Focus();
            return;
        }

        textBox.Focus();
        textBox.CaretIndex = textBox.Text.Length;
    }
}
