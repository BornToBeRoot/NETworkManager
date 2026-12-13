using System.Windows;
using System.Windows.Controls.Primitives;

namespace NETworkManager.Utilities.WPF;

/// <summary>
/// Attached-property helper to open the context menu of a button (e.g. the actions menu "⋯" in the header of a list) on
/// a normal click (not just right-click), so it works the same way for mouse, touch and keyboard.
/// <see cref="System.Windows.Controls.ContextMenu.PlacementTarget"/> is set explicitly since it isn't populated when the
/// menu is opened this way; menu items may rely on it (e.g. <c>PlacementTarget.Tag</c>).
/// </summary>
public static class ContextMenuButtonHelper
{
    /// <summary>
    /// Open the context menu of the button on click.
    /// </summary>
    public static readonly DependencyProperty OpenOnClickProperty =
        DependencyProperty.RegisterAttached(
            "OpenOnClick",
            typeof(bool),
            typeof(ContextMenuButtonHelper),
            new PropertyMetadata(false, OnOpenOnClickChanged));

    public static void SetOpenOnClick(ButtonBase element, bool value) =>
        element.SetValue(OpenOnClickProperty, value);

    public static bool GetOpenOnClick(ButtonBase element) =>
        (bool)element.GetValue(OpenOnClickProperty);

    private static void OnOpenOnClickChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ButtonBase button)
            return;

        button.Click -= Button_Click;

        if ((bool)e.NewValue)
            button.Click += Button_Click;
    }

    private static void Button_Click(object sender, RoutedEventArgs e)
    {
        var button = (ButtonBase)sender;

        if (button.ContextMenu == null)
            return;

        button.ContextMenu.PlacementTarget = button;
        button.ContextMenu.IsOpen = true;
    }
}
