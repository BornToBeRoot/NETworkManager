using NETworkManager.Models.Network;
using Xunit;

namespace NETworkManager.Tests.Network;

public class HttpCheckOptionsTests
{
    private static readonly HttpCheckOptions Default = new() { StatusCodes = "200-399" };

    [Fact]
    public void IsValid_Default()
    {
        Assert.True(Default.IsValid);
        Assert.False(Default.HasContentCheck);
    }

    [Fact]
    public void IsValid_InvalidStatusCodes()
    {
        Assert.False((Default with { StatusCodes = "" }).IsValid);
    }

    [Theory]
    [InlineData(HttpCheckMethod.GET, HttpContentTarget.Body, true)]
    [InlineData(HttpCheckMethod.GET, HttpContentTarget.Headers, true)]
    [InlineData(HttpCheckMethod.HEAD, HttpContentTarget.Headers, true)]
    [InlineData(HttpCheckMethod.HEAD, HttpContentTarget.Body, false)]
    public void IsValid_ContentTargetOfTheMethod(HttpCheckMethod method, HttpContentTarget target, bool expected)
    {
        Assert.Equal(expected, (Default with { Method = method, Content = "OK", ContentTarget = target }).IsValid);

        // Without a text there is no content check: the target doesn't matter
        Assert.True((Default with { Method = method, ContentTarget = target }).IsValid);
    }

    [Fact]
    public void GetContentTargets_HeadHasNoBody()
    {
        Assert.Equal([HttpContentTarget.Body, HttpContentTarget.Headers],
            HttpCheckOptions.GetContentTargets(HttpCheckMethod.GET));
        Assert.Equal([HttpContentTarget.Headers], HttpCheckOptions.GetContentTargets(HttpCheckMethod.HEAD));
    }

    [Theory]
    [InlineData(null, HttpContentMode.Contains, "anything", true)]
    [InlineData("", HttpContentMode.NotContains, "anything", true)]
    [InlineData("ok", HttpContentMode.Contains, "Status: OK", true)]
    [InlineData("ok", HttpContentMode.Contains, "Status: down", false)]
    [InlineData("Maintenance", HttpContentMode.NotContains, "Under MAINTENANCE", false)]
    [InlineData("Maintenance", HttpContentMode.NotContains, "Welcome", true)]
    [InlineData("ok", HttpContentMode.Contains, null, false)]
    public void IsContentMatch(string content, HttpContentMode mode, string text, bool expected)
    {
        Assert.Equal(expected, (Default with { Content = content, ContentMode = mode }).IsContentMatch(text));
    }
}
