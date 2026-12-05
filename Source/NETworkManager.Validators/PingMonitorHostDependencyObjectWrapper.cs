using System.Windows;
using NETworkManager.Models.Network;

namespace NETworkManager.Validators;

/// <summary>
///     Protocol of the input of the Ping Monitor for <see cref="PingMonitorHostValidator" /> (bound in XAML).
/// </summary>
public class PingMonitorHostDependencyObjectWrapper : DependencyObject
{
    public static readonly DependencyProperty MethodProperty = DependencyProperty.Register(nameof(Method),
        typeof(HostMonitorMethod),
        typeof(PingMonitorHostDependencyObjectWrapper));

    public HostMonitorMethod Method
    {
        get => (HostMonitorMethod)GetValue(MethodProperty);
        set => SetValue(MethodProperty, value);
    }
}
