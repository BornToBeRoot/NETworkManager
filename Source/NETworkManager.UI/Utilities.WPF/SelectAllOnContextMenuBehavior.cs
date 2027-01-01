using System.Windows;
using System.Windows.Controls;

namespace NETworkManager.Utilities.WPF;

/// <summary>
///     Attached property for a read-only TextBox that looks like text (TextBlockAsTextBox): without a selection, the
///     whole text is selected when the context menu opens, so <b>Copy</b> copies the value (it is disabled otherwise).
/// </summary>
public static class SelectAllOnContextMenuBehavior
{
    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(SelectAllOnContextMenuBehavior),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static void SetIsEnabled(TextBox element, bool value) => element.SetValue(IsEnabledProperty, value);

    public static bool GetIsEnabled(TextBox element) => (bool)element.GetValue(IsEnabledProperty);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox textBox)
            return;

        textBox.ContextMenuOpening -= OnContextMenuOpening;

        if ((bool)e.NewValue)
            textBox.ContextMenuOpening += OnContextMenuOpening;
    }

    private static void OnContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var textBox = (TextBox)sender;

        if (textBox.SelectionLength > 0)
            return;

        // The command of the menu item is executed by the focused element
        textBox.Focus();
        textBox.SelectAll();
    }
}
