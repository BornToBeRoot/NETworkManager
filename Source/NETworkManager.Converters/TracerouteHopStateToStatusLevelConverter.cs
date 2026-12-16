using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Controls;
using NETworkManager.Models.Network;
using NETworkManager.Utilities;

namespace NETworkManager.Converters;

/// <summary>
///     Convert a <see cref="TracerouteHopState" /> to <see cref="StatusLevel" />: loss that continues to the following
///     hops is a warning (no reply at all an error), loss only on the hop (rate limiting) is neutral.
/// </summary>
public sealed class TracerouteHopStateToStatusLevelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value switch
        {
            TracerouteHopState.Ok => StatusLevel.Success,
            TracerouteHopState.Loss => StatusLevel.Warning,
            TracerouteHopState.Down or TracerouteHopState.Unreachable => StatusLevel.Error,
            _ => StatusLevel.None
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
