using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Localization;
using NETworkManager.Models.Network;

namespace NETworkManager.Converters;

/// <summary>
///     Convert <see cref="HttpContentTarget" /> to translated <see cref="string" /> (e.g. "Body").
/// </summary>
public sealed class HttpContentTargetToStringConverter : IValueConverter
{
    /// <summary>
    ///     Convert <see cref="HttpContentTarget" /> to translated <see cref="string" />.
    /// </summary>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is not HttpContentTarget item
            ? "-/-"
            : ResourceTranslator.Translate(ResourceIdentifier.HttpContentTarget, item);
    }

    /// <summary>
    ///     !!! Method not implemented !!!
    /// </summary>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
