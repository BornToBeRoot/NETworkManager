using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;

namespace NETworkManager.Converters;

/// <summary>
///     Formats the response of a DNS Lookup query for the header of the query: type, response code (or timeout / error)
///     and response time, e.g. "A · NOERROR · 12 ms".
/// </summary>
public sealed class DNSLookupResponseToStringConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not DNSLookupResponseInfo response)
            return string.Empty;

        List<string> parts = [response.QueryType];

        parts.Add(response.Status switch
        {
            DNSLookupStatus.Timeout => Strings.Timeout,
            DNSLookupStatus.Error => Strings.Error,
            _ => response.ResponseCode
        });

        if (response.ResponseTime is { } time)
            parts.Add($"{time} ms");

        return string.Join(" · ", parts);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
