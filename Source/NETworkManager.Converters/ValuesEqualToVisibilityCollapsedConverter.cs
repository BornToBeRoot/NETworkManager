using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Data;

namespace NETworkManager.Converters;

/// <summary>
///     Convert values to <see cref="Visibility.Visible" /> if all are equal (e.g. the sort column of a list and the column
///     of a header), otherwise <see cref="Visibility.Collapsed" />.
/// </summary>
public sealed class ValuesEqualToVisibilityCollapsedConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        return values.Length > 0 && values.All(x => Equals(x, values[0])) ? Visibility.Visible : Visibility.Collapsed;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
