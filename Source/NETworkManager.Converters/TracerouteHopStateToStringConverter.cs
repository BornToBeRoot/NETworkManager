using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;

namespace NETworkManager.Converters;

/// <summary>
///     Convert a <see cref="TracerouteHopState" /> to the explanation of the state (tooltip of the status of a hop).
/// </summary>
public sealed class TracerouteHopStateToStringConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value switch
        {
            TracerouteHopState.Ok => Strings.TracerouteHopStateOkMessage,
            TracerouteHopState.Loss => Strings.TracerouteHopStateLossMessage,
            TracerouteHopState.RateLimited => Strings.TracerouteHopStateRateLimitedMessage,
            TracerouteHopState.NoReply => Strings.TracerouteHopStateNoReplyMessage,
            TracerouteHopState.Down => Strings.TracerouteHopStateDownMessage,
            TracerouteHopState.Unreachable => Strings.TracerouteHopStateUnreachableMessage,
            _ => null
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
