using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;

namespace NETworkManager.Converters;

/// <summary>
///     Convert <see cref="TracerouteMode" /> to the translated text of the mode drop-downs of the Traceroute.
/// </summary>
public sealed class TracerouteModeToStringConverter : IValueConverter
{
    /// <summary>
    ///     Convert <see cref="TracerouteMode" /> to its translated text.
    /// </summary>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value switch
        {
            TracerouteMode.Trace => Strings.Trace,
            TracerouteMode.Continuous => Strings.Continuous,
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
