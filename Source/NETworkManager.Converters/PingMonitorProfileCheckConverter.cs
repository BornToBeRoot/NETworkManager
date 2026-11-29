using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Profiles;
using PingMonitorProfile = NETworkManager.Profiles.Application.PingMonitor;

namespace NETworkManager.Converters;

/// <summary>
///     Converts a <see cref="ProfileInfo" /> to its check in the Ping Monitor ("icmp", "22/tcp", "HTTPS · 443/tcp"),
///     null if the profile and its group don't override the protocol (tooltip of the profile).
/// </summary>
public sealed class PingMonitorProfileCheckConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not ProfileInfo profile)
            return null;

        try
        {
            return PingMonitorProfile.GetCheckText(profile);
        }
        catch (Exception)
        {
            // Only a tooltip (e.g. the profile file is being switched)
            return null;
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
