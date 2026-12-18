using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;

namespace NETworkManager.Converters;

/// <summary>
///     Convert the <see cref="DNSLookupRecordChange" /> of a row of the DNS Lookup (since the previous lookup) to a
///     translated <see cref="string" /> (e.g. "New").
/// </summary>
public sealed class DNSLookupRecordChangeToStringConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is DNSLookupRecordChange change ? ToLocalizedString(change) : string.Empty;
    }

    /// <summary>
    ///     Gets the translated change of a row.
    /// </summary>
    /// <param name="change">Change of the row.</param>
    /// <returns>Translated change, empty for <see cref="DNSLookupRecordChange.None" />.</returns>
    public static string ToLocalizedString(DNSLookupRecordChange change)
    {
        return change switch
        {
            DNSLookupRecordChange.New => Strings.HostChange_New,
            DNSLookupRecordChange.Gone => Strings.HostChange_Gone,
            DNSLookupRecordChange.Changed => Strings.RecordChange_Changed,
            _ => string.Empty
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
