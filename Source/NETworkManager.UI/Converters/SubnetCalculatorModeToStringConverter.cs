using System;
using System.Globalization;
using System.Windows.Data;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;

namespace NETworkManager.Converters;

/// <summary>
///     Convert <see cref="SubnetCalculatorMode" /> to the translated text of the mode drop-down of the Subnet Calculator.
/// </summary>
public sealed class SubnetCalculatorModeToStringConverter : IValueConverter
{
    /// <summary>
    ///     Convert <see cref="SubnetCalculatorMode" /> to its translated text.
    /// </summary>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value switch
        {
            SubnetCalculatorMode.Calculator => Strings.Calculator,
            SubnetCalculatorMode.Subnetting => Strings.Subnetting,
            SubnetCalculatorMode.Supernetting => Strings.Supernetting,
            _ => "-/-"
        };
    }

    /// <summary>
    ///     !!! Method not implemented !!!
    /// </summary>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
