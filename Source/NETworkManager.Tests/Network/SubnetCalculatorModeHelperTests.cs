using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class SubnetCalculatorModeHelperTests
{
    [Theory]
    [InlineData("10.0.0.0/16", null, SubnetCalculatorMode.Calculator)]
    [InlineData("10.0.0.0/16", "", SubnetCalculatorMode.Calculator)]
    [InlineData("2001:db8::/32", null, SubnetCalculatorMode.Calculator)]
    [InlineData("10.0.0.0/16", "/24", SubnetCalculatorMode.Subnetting)]
    [InlineData("10.0.0.0/16", "24", SubnetCalculatorMode.Subnetting)]
    [InlineData("10.0.0.0/16", "255.255.255.0", SubnetCalculatorMode.Subnetting)]
    [InlineData("2001:db8::/32", "/48", SubnetCalculatorMode.Subnetting)]
    [InlineData("10.0.0.0/24", "10.0.1.0/24", SubnetCalculatorMode.Supernetting)]
    [InlineData("2001:db8::/48", "2001:db8:1::/48", SubnetCalculatorMode.Supernetting)]
    public void GetMode_Valid(string subnet, string value, SubnetCalculatorMode expected)
    {
        Assert.Equal(expected, SubnetCalculatorModeHelper.GetMode(subnet, value));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("10.0.0.0", null)]
    [InlineData("10.0.0.0/33", "/24")]
    // Larger than the subnet, IPv4 mask for IPv6
    [InlineData("10.0.0.0/16", "/8")]
    [InlineData("2001:db8::/32", "255.255.255.0")]
    // Second subnet incomplete or of the other address family
    [InlineData("10.0.0.0/24", "10.0.1.0")]
    [InlineData("10.0.0.0/24", "2001:db8::/48")]
    public void GetMode_Invalid(string subnet, string value)
    {
        Assert.Null(SubnetCalculatorModeHelper.GetMode(subnet, value));
    }
}
