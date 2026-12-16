using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;

namespace NETworkManager.Converters;

/// <summary>
///     Convert <see cref="DashboardWidgetPosition" /> to translated <see cref="string" />. The parameter is the text of
///     <see cref="DashboardWidgetPosition.NextToOtherWidget" /> (e.g. "Next to the speed test"), it depends on the
///     widget.
/// </summary>
public sealed class DashboardWidgetPositionToStringConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value switch
        {
            DashboardWidgetPosition.NextToOtherWidget => parameter as string ?? "-/-",
            DashboardWidgetPosition.OwnRow => Strings.OwnRow,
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
