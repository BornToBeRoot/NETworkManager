using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class HostRangeHelperInputTests
{
    [Theory]
    [InlineData("10.0.0.1", "10.0.0.1")]
    [InlineData(" 10.0.0.1 ;example.com;; 10.0.0.0 / 24 ", "10.0.0.1|example.com|10.0.0.0/24")]
    [InlineData("10.0.0.1 - 10.0.0.5; ! 10.0.0.2", "10.0.0.1-10.0.0.5|!10.0.0.2")]
    [InlineData("10.0.[0 - 10, 20].1", "10.0.[0-10,20].1")]
    [InlineData("10.0.0.1\r\n 10.0.0.2 \r\n", "10.0.0.1|10.0.0.2")]
    [InlineData(" ; ", "")]
    public void CreateListFromInput(string input, string expected)
    {
        var hosts = HostRangeHelper.CreateListFromInput(input).ToList();

        Assert.Equal(expected, string.Join("|", hosts));
        Assert.DoesNotContain(hosts, x => HostRangeHelper.Parse(x.TrimStart('!')).Kind == HostRangeInputKind.Invalid);
    }

    [Theory]
    [InlineData("10.0.0.1 2")]
    [InlineData("10.0.0.1 10.0.0.2")]
    [InlineData("10.0.0.0/24 10.0.1.0/24")]
    [InlineData("10.0.0.1-5 0")]
    [InlineData("server1 server2")]
    [InlineData("10.0.0.1\t2")]
    [InlineData("2001:db8::1 2001:db8::2")]
    [InlineData("server1 2001:db8::1")]
    public void SpaceInAnInputIsInvalid(string input)
    {
        var host = Assert.Single(HostRangeHelper.CreateListFromInput(input));

        Assert.Equal(HostRangeInputKind.Invalid, HostRangeHelper.Parse(host).Kind);
    }

    [Theory]
    // TODO (2028): Remove these two with the case Invalid of HostRangeHelper.ResolveAsync (space in a host of an old profile)
    [InlineData("10.0.0.1; 192.168. 1.0/24", "10.0.0.1", "192.168. 1.0/24")]
    [InlineData("10.0.0. 1", "", "10.0.0. 1")]
    // An invalid exclusion: nothing is scanned
    [InlineData("10.0.0.0/29; !10.0.0. 5", "", "10.0.0. 5")]
    [InlineData("10.0.0.0/29; !10.0. 0.0/30", "", "10.0. 0.0")]
    public async Task ResolveAsync_ReportsInvalidInputs(string input, string expectedHosts, string expectedNotResolved)
    {
        var (hosts, notResolved, _) = await HostRangeHelper.ResolveAsync(HostRangeHelper.CreateListFromInput(input),
            true, false, CancellationToken.None);

        Assert.Equal(expectedHosts, string.Join("|", hosts.Select(x => x.ipAddress)));
        Assert.Equal(expectedNotResolved, string.Join("|", notResolved));
    }
}
