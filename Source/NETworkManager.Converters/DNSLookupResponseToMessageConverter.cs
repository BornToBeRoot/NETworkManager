using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;
using NETworkManager.Settings;

namespace NETworkManager.Converters;

/// <summary>
///     Gets the message of a DNS Lookup query without records, shown in its row (e.g. "DNS server did not respond within
///     4 seconds.").
/// </summary>
public sealed class DNSLookupResponseToMessageConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not DNSLookupResponseInfo response)
            return string.Empty;

        return response.Status switch
        {
            // Timeout after all retries
            DNSLookupStatus.Timeout => string.Format(Strings.XXXDidNotRespondWithinXXXSecondsMessage,
                Strings.DNSServer,
                SettingsManager.Current.DNSLookup_Timeout * (SettingsManager.Current.DNSLookup_Retries + 1)),
            DNSLookupStatus.NoRecords => string.Format(Strings.NoDNSRecordFoundCheckYourInputAndSettings,
                response.Query),
            DNSLookupStatus.Error => response.ErrorMessage,
            // Response code, e.g. NXDOMAIN
            _ => response.ResponseCode
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
