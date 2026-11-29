using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace NETworkManager.Utilities.WPF;

/// <summary>
///     Reports an entry that is picked from the drop-down list of a <see cref="ComboBox" />: a click on an entry, or Enter
///     on the highlighted entry while the list is open. Not when typed text matches an entry - an editable ComboBox
///     selects that entry while typing (e.g. a host of the history that gets its options, see HostHistoryOptions).
/// </summary>
public static class ComboBoxPickHelper
{
    /// <summary>
    ///     Calls <paramref name="picked" /> with the selected item when an entry was picked from the list.
    /// </summary>
    /// <param name="comboBox">ComboBox with a drop-down list (e.g. a history).</param>
    /// <param name="picked">Action that gets the picked item.</param>
    public static void OnItemPicked(ComboBox comboBox, Action<object> picked)
    {
        var pickPending = false;

        // Also handled events: the ComboBoxItem handles the click, the ComboBox handles Enter
        comboBox.AddHandler(UIElement.PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler((_, e) =>
        {
            if (comboBox.IsDropDownOpen && e.OriginalSource is DependencyObject source &&
                ItemsControl.ContainerFromElement(comboBox, source) is ComboBoxItem)
                pickPending = true;
        }), true);

        comboBox.AddHandler(UIElement.PreviewKeyDownEvent, new KeyEventHandler((_, e) =>
        {
            if (comboBox.IsDropDownOpen && e.Key == Key.Enter)
                pickPending = true;
        }), true);

        // The selection is changed before the list is closed
        comboBox.DropDownClosed += (_, _) =>
        {
            if (!pickPending)
                return;

            pickPending = false;

            if (comboBox.SelectedItem is { } item)
                picked(item);
        };
    }
}
