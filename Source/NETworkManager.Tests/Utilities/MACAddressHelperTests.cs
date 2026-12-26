using System.Net.NetworkInformation;
using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class MACAddressHelperTests
{
    private static readonly byte[] Bytes = [0x00, 0x1A, 0x2B, 0x3C, 0x4D, 0x5E];

    [Theory]
    [InlineData("00:1A:2B:3C:4D:5E")]
    [InlineData("00-1a-2b-3c-4d-5e")]
    [InlineData("001A.2B3C.4D5E")]
    [InlineData("001A2B3C4D5E")]
    [InlineData(" 00:1A:2B:3C:4D:5E ")]
    public void ValidFormats(string macAddress)
    {
        Assert.True(MACAddressHelper.IsMACAddress(macAddress));
        Assert.Equal(Bytes, MACAddressHelper.ConvertStringToByteArray(macAddress));
        Assert.Equal("00:1A:2B:3C:4D:5E", MACAddressHelper.GetDefaultFormat(macAddress));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("00:1A:2B:3C:4D")]
    [InlineData("00:1A:2B:3C:4D:5G")]
    [InlineData("00:1A:2B:3C:4D:5E:6F")]
    [InlineData("00 1A 2B 3C 4D 5E")]
    public void InvalidFormats(string macAddress)
    {
        Assert.False(MACAddressHelper.IsMACAddress(macAddress));
    }

    [Theory]
    [InlineData("001A2B3C4D5E", true)]
    [InlineData("000000000000", false)]
    [InlineData("FFFFFFFFFFFF", false)]
    [InlineData("01005E0000FB", false)]
    [InlineData("333300000001", false)]
    [InlineData("001A2B3C4D5E6F70", false)]
    [InlineData("", false)]
    public void IsUnicast(string macAddress, bool expected)
    {
        Assert.Equal(expected, MACAddressHelper.IsUnicast(PhysicalAddress.Parse(macAddress)));
    }

    [Fact]
    public void IsUnicast_Null()
    {
        Assert.False(MACAddressHelper.IsUnicast(null));
    }
}
