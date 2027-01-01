using System;
using System.Globalization;
using NETworkManager.Converters;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Converters;

public class SubnetCalculatorModeToStringConverterTests
{
    [Fact]
    public void EveryModeHasAText()
    {
        foreach (var mode in Enum.GetValues<SubnetCalculatorMode>())
            Assert.NotEqual("-/-", new SubnetCalculatorModeToStringConverter().Convert(mode, typeof(string), null,
                CultureInfo.InvariantCulture));
    }
}
