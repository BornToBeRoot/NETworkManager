using System;
using System.Net;
using System.Threading.Tasks;
using NETworkManager.Models.IPApi;
using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

/// <summary>
///     Lookups without a request (no DNS server or ip-api.com needed).
/// </summary>
public class TracerouteHopLookupTests
{
    private static readonly IPAddress PrivateAddress = IPAddress.Parse("10.0.0.1");

    [Fact]
    public async Task RetryDoesntResolveTheHostname()
    {
        var (hostname, result, retryAfter) = await new TracerouteHopLookup(true, false)
            .LookupAsync(PrivateAddress, TestContext.Current.CancellationToken, true);

        // null: the hostname of the first lookup is kept
        Assert.Null(hostname);
        Assert.Null(result.Info);
        Assert.Null(retryAfter);
    }

    [Fact]
    public async Task WithoutResolveHostnameIsEmpty()
    {
        var (hostname, _, _) = await new TracerouteHopLookup(false, false)
            .LookupAsync(PrivateAddress, TestContext.Current.CancellationToken);

        Assert.Equal(string.Empty, hostname);
    }

    [Fact]
    public async Task PrivateAddressHasNoIPGeolocation()
    {
        var (_, result, retryAfter) = await new TracerouteHopLookup(false, true)
            .LookupAsync(PrivateAddress, TestContext.Current.CancellationToken);

        // Not checked: no error, no rate limit, nothing to check again
        Assert.Null(result.Info);
        Assert.False(result.HasError);
        Assert.False(result.RateLimitIsReached);
        Assert.Null(retryAfter);
    }

    [Fact]
    public async Task WithoutReplyHasNoIPGeolocation()
    {
        var (_, result, retryAfter) = await new TracerouteHopLookup(true, true)
            .LookupAsync(null, TestContext.Current.CancellationToken);

        Assert.Null(result.Info);
        Assert.Null(retryAfter);
    }

    [Fact]
    public void PausedResultOfAnErrorIsTheError()
    {
        var error = new Exception("No connection");
        var cause = new IPGeolocationResult(error) { ErrorMessage = "No connection" };

        var result = TracerouteHopLookup.CreatePausedResult(cause, TimeSpan.FromSeconds(30));

        Assert.True(result.HasError);
        Assert.Same(error, result.Error);
        Assert.Equal("No connection", result.ErrorMessage);
        Assert.Equal(-1, result.ErrorCode);
        Assert.False(result.RateLimitIsReached);
    }

    [Theory]
    [InlineData(1200, 2)]
    [InlineData(30000, 30)]
    [InlineData(1, 1)]
    public void PausedResultOfTheRateLimitHasTheRemainingSeconds(int milliseconds, int seconds)
    {
        var result = TracerouteHopLookup.CreatePausedResult(new IPGeolocationResult(true, 60),
            TimeSpan.FromMilliseconds(milliseconds));

        Assert.True(result.RateLimitIsReached);
        Assert.Equal(seconds, result.RateLimitRemainingTime);
        Assert.False(result.HasError);
    }

    [Fact]
    public void PausedResultWithoutCauseIsTheRateLimit()
    {
        Assert.True(TracerouteHopLookup.CreatePausedResult(null, TimeSpan.FromSeconds(5)).RateLimitIsReached);
    }
}
