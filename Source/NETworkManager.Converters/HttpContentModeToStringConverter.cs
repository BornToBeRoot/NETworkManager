using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Localization;
using NETworkManager.Models.Network;

namespace NETworkManager.Converters;

/// <summary>
///     Convert <see cref="HttpContentMode" /> to translated <see cref="string" /> (e.g. "Must contain").
/// </summary>
public sealed class HttpContentModeToStringConverter : IValueConverter
{
    /// <summary>
    ///     Convert <see cref="HttpContentMode" /> to translated <see cref="string" />.
    /// </summary>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is not HttpContentMode item
            ? "-/-"
            : ResourceTranslator.Translate(ResourceIdentifier.HttpContentMode, item);
    }

    /// <summary>
    ///     !!! Method not implemented !!!
    /// </summary>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
