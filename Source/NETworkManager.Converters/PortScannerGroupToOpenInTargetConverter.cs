using System;
using System.Globalization;
using System.Linq;
using System.Windows.Data;
using NETworkManager.Models;
using NETworkManager.Models.Network;

namespace NETworkManager.Converters;

/// <summary>
///     Convert the group of a host in the Port Scanner (<see cref="CollectionViewGroup" /> of
///     <see cref="PortScannerPortInfo" />) to its <see cref="OpenInTarget" /> ("Open in" menu of the group header).
/// </summary>
public sealed class PortScannerGroupToOpenInTargetConverter : IValueConverter
{
    /// <summary>
    ///     Convert the group of a host to its <see cref="OpenInTarget" />.
    /// </summary>
    /// <param name="value">Group as <see cref="CollectionViewGroup" />.</param>
    /// <param name="targetType"></param>
    /// <param name="parameter"></param>
    /// <param name="culture"></param>
    /// <returns>Host of the group, null if it has no ports.</returns>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is CollectionViewGroup group
            ? PortScannerPortInfo.GetOpenInTarget(group.Items.OfType<PortScannerPortInfo>().ToList())
            : null;
    }

    /// <summary>
    ///     !!! Method not implemented !!!
    /// </summary>
    /// <param name="value"></param>
    /// <param name="targetType"></param>
    /// <param name="parameter"></param>
    /// <param name="culture"></param>
    /// <returns></returns>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
