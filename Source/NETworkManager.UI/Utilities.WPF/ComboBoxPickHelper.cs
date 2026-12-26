using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace NETworkManager.Utilities.WPF;

/// <summary>
///     Reports an entry that is picked from the drop-down list of a <see cref="ComboBox" />: a click on an entry, or Enter
///     on an entry that was highlighted with the arrow keys while the list is open, or Up / Down, Page Up / Page Down or
///     the mouse wheel while the list is closed (selects the next / previous entry). Not when typed text matches an
///     entry - an editable ComboBox selects that entry while typing (e.g. a host of the history that gets its options,
///     see HostHistoryOptions).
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

        // An entry was highlighted with the arrow keys (Enter picks it); typing resets it - an editable ComboBox also
        // selects an entry that matches the typed text
        var navigatedWithKeyboard = false;

        comboBox.DropDownOpened += (_, _) => navigatedWithKeyboard = false;
        comboBox.AddHandler(UIElement.PreviewTextInputEvent,
            new TextCompositionEventHandler((_, _) => navigatedWithKeyboard = false), true);

        // Also handled events: the ComboBoxItem handles the click, the ComboBox handles Enter
        comboBox.AddHandler(UIElement.PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler((_, e) =>
        {
            if (comboBox.IsDropDownOpen && e.OriginalSource is DependencyObject source &&
                ItemsControl.ContainerFromElement(comboBox, source) is ComboBoxItem)
                pickPending = true;
        }), true);

        comboBox.AddHandler(UIElement.PreviewKeyDownEvent, new KeyEventHandler((_, e) =>
        {
            if (!comboBox.IsDropDownOpen)
                return;

            switch (e.Key)
            {
                case Key.Up or Key.Down or Key.PageUp or Key.PageDown:
                    navigatedWithKeyboard = true;
                    break;
                case Key.Back or Key.Delete:
                    navigatedWithKeyboard = false;
                    break;
                case Key.Enter when navigatedWithKeyboard:
                    pickPending = true;
                    break;
            }
        }), true);

        // List closed: the keys and the wheel change the selection directly
        var isWheel = false;

        comboBox.AddHandler(UIElement.PreviewMouseWheelEvent, new MouseWheelEventHandler((_, _) =>
        {
            isWheel = true;

            // Reset after this wheel input, before the next input. Not in MouseWheel: it isn't raised if the preview
            // event was handled (e.g. read-only, see ComboBoxReadOnlyBehavior)
            comboBox.Dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(() => isWheel = false));
        }), true);

        comboBox.SelectionChanged += (_, _) =>
        {
            if (comboBox.IsDropDownOpen || !comboBox.IsKeyboardFocusWithin || comboBox.SelectedItem == null ||
                !isWheel && !IsNavigationKeyDown())
                return;

            // After the ComboBox has updated its text, but before the next input (e.g. Enter)
            comboBox.Dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(() =>
            {
                if (comboBox.SelectedItem is { } item)
                    picked(item);
            }));
        };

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

    private static bool IsNavigationKeyDown()
    {
        return Keyboard.IsKeyDown(Key.Up) || Keyboard.IsKeyDown(Key.Down) || Keyboard.IsKeyDown(Key.PageUp) ||
               Keyboard.IsKeyDown(Key.PageDown);
    }
}
