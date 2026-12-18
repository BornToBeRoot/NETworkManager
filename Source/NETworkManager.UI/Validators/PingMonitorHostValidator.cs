using System.Globalization;
using System.Windows.Controls;
using NETworkManager.Localization.Resources;
using NETworkManager.Models.Network;
using NETworkManager.Utilities;

namespace NETworkManager.Validators;

/// <summary>
///     Validates the input of the Ping Monitor by its protocol: hosts and ranges for ICMP / TCP (see
///     <see cref="MultipleHostsRangeValidator" />), one or more http(s) URLs for HTTP(S) (e.g.
///     "https://borntoberoot.net/health; http://10.0.0.1:8080").
/// </summary>
public class PingMonitorHostValidator : ValidationRule
{
    public PingMonitorHostDependencyObjectWrapper Wrapper { get; set; }

    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        if (Wrapper?.Method != HostMonitorMethod.HTTP)
            return new MultipleHostsRangeValidator().Validate(value, cultureInfo);

        return HttpUrlHelper.TryParseList(value as string, out _)
            ? ValidationResult.ValidResult
            : new ValidationResult(false, Strings.EnterValidUrls);
    }
}
