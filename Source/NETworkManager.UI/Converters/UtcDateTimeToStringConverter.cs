using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Utilities;

namespace NETworkManager.Converters;

/// <summary>
///     Converts a time in UTC and a boolean (show the local time) to a string.
/// </summary>
public sealed class UtcDateTimeToStringConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        return values is [DateTime dateTime, bool showLocalTime]
            ? DateTimeHelper.DateTimeToFullDateTimeString(showLocalTime ? dateTime.ToLocalTime() : dateTime)
            : "-/-";
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
