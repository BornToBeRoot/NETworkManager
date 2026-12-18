using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;

namespace NETworkManager.Converters;

/// <summary>
///     Formats the summary of a DNS server in the DNS Lookup, e.g. "3/3 answered · avg 12 ms · max 20 ms".
/// </summary>
/// <remarks>
///     Bound as a <see cref="MultiBinding" /> with the <see cref="CollectionViewGroup" /> of the DNS server as the first
///     value, its <see cref="CollectionViewGroup.ItemCount" /> as the second and the summaries per DNS server (updated by
///     the view model before the rows of a response are added) as the third. The second value isn't used directly, it
///     only forces re-evaluation when a row is added.
/// </remarks>
public sealed class DNSLookupServerSummaryConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 3 || values[0] is not CollectionViewGroup group ||
            values[2] is not IReadOnlyDictionary<string, DNSLookupServerSummary> summaries ||
            !summaries.TryGetValue($"{group.Name}", out var summary))
            return string.Empty;

        var text = string.Format(culture, Strings.XOfXAnswered, summary.Responses, summary.Queries);

        if (summary.AverageResponseTime is { } average && summary.MaximumResponseTime is { } maximum)
            text += " · " + string.Format(culture, Strings.AverageXMsMaximumXMs, average, maximum);

        return text;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
