using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Models.Network;

namespace NETworkManager.Converters;

/// <summary>
///     Convert <see cref="HostMonitorMethod" /> to the text of the protocol drop-downs of the Ping Monitor: "ICMP",
///     "TCP" and "HTTP(S)" (one method for http and https URLs). Technical names, not translated.
/// </summary>
public sealed class HostMonitorMethodToStringConverter : IValueConverter
{
    /// <summary>
    ///     Convert <see cref="HostMonitorMethod" /> to its text.
    /// </summary>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value switch
        {
            HostMonitorMethod.HTTP => "HTTP(S)",
            HostMonitorMethod method => method.ToString(),
            _ => "-/-"
        };
    }

    /// <summary>
    ///     !!! Method not implemented !!!
    /// </summary>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
