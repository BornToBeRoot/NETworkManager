using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace NETworkManager.Converters;

/// <summary>
///     Shows an element only if a width (e.g. the <see cref="FrameworkElement.ActualWidth" /> of the window) is at
///     least the minimum width in the converter parameter (e.g. <c>ConverterParameter=1000</c>), otherwise collapses it.
/// </summary>
public sealed class WidthToVisibilityCollapsedConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return IsAtLeast(value, parameter) ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }

    /// <summary>
    ///     <see langword="true" /> if the width is at least the minimum width (a number or a string in the invariant
    ///     culture, as written in XAML); <see langword="false" /> if one of them is missing or not a number.
    /// </summary>
    public static bool IsAtLeast(object width, object minWidth)
    {
        return width is double value &&
               double.TryParse(System.Convert.ToString(minWidth, CultureInfo.InvariantCulture), NumberStyles.Float,
                   CultureInfo.InvariantCulture, out var min) &&
               value >= min;
    }
}
