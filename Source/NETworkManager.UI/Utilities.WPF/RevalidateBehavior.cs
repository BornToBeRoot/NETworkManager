using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;

namespace NETworkManager.Utilities.WPF;

/// <summary>
///     Validates the text of a <see cref="TextBox" /> or <see cref="ComboBox" /> again when another value changes that the
///     validation depends on (e.g. the type of a query). Raising a property change of the source instead would replace
///     a text that was invalid until now with the last valid one.
/// </summary>
public static class RevalidateBehavior
{
    /// <summary>
    ///     Value the validation depends on.
    /// </summary>
    public static readonly DependencyProperty TriggerProperty = DependencyProperty.RegisterAttached(
        "Trigger", typeof(object), typeof(RevalidateBehavior), new PropertyMetadata(null, OnTriggerChanged));

    public static void SetTrigger(DependencyObject element, object value)
    {
        element.SetValue(TriggerProperty, value);
    }

    public static object GetTrigger(DependencyObject element)
    {
        return element.GetValue(TriggerProperty);
    }

    private static void OnTriggerChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        // The initial value
        if (e.OldValue == null)
            return;

        var property = d is ComboBox ? ComboBox.TextProperty : TextBox.TextProperty;

        // After the bindings of the validation rules were updated. Updates the source if the text is valid now.
        d.Dispatcher.BeginInvoke(() => BindingOperations.GetBindingExpression(d, property)?.UpdateSource(),
            DispatcherPriority.Loaded);
    }
}
