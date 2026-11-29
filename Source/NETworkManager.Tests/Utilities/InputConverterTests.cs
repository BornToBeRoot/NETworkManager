using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class InputConverterTests
{
    [Theory]
    [InlineData("10.0.0.1\r\n10.0.0.2\r\n", "10.0.0.1;10.0.0.2")]
    [InlineData("10.0.0.1\n\n 10.0.0.2 \n", "10.0.0.1;10.0.0.2")]
    [InlineData("10.0.0.1\r10.0.0.2", "10.0.0.1;10.0.0.2")]
    [InlineData("10.0.0.1;10.0.0.2", "10.0.0.1;10.0.0.2")]
    [InlineData(" 10.0.0.1 ", " 10.0.0.1 ")]
    [InlineData("", "")]
    [InlineData(null, null)]
    public void ConvertMultilineToSemicolon(string text, string expected)
    {
        Assert.Equal(expected, InputConverter.ConvertMultilineToSemicolon(text));
    }

    [Theory]
    [InlineData("https://borntoberoot.net", "borntoberoot.net")]
    [InlineData("https://borntoberoot.net/query?x=1#top", "borntoberoot.net")]
    [InlineData(" https://BornToBeRoot.net/ ", "borntoberoot.net")]
    [InlineData("http://10.0.0.1:8080/", "10.0.0.1")]
    [InlineData("https://[2001:db8::1]/", "2001:db8::1")]
    [InlineData("https://[2001:db8::1]:8443/path", "2001:db8::1")]
    [InlineData("https://user:password@server-01/", "server-01")]
    [InlineData("ssh://admin@server-01:2222", "server-01")]
    [InlineData("rdp://server-01", "server-01")]
    [InlineData("ftp://ftp.borntoberoot.net/file.txt", "ftp.borntoberoot.net")]
    [InlineData("https://bücher.de/", "xn--bcher-kva.de")]
    [InlineData("https://borntoberoot.net./docs", "borntoberoot.net")]
    public void TryGetHostFromUrl(string entry, string host)
    {
        Assert.True(InputConverter.TryGetHostFromUrl(entry, out var result));
        Assert.Equal(host, result);
    }

    [Theory]
    [InlineData("borntoberoot.net")]
    [InlineData("server-01")]
    [InlineData("10.0.0.1")]
    [InlineData("10.0.0.0/24")]
    [InlineData("borntoberoot.net/24")]
    [InlineData("2001:db8::1")]
    [InlineData("server-01:3389")]
    [InlineData("localhost:8080")]
    [InlineData("!10.0.0.1")]
    [InlineData("mailto:admin@borntoberoot.net")]
    [InlineData("file:///C:/temp/test.txt")]
    [InlineData(@"\\server-01\share")]
    [InlineData("https://")]
    [InlineData("")]
    [InlineData(null)]
    public void TryGetHostFromUrlNoUrl(string entry)
    {
        Assert.False(InputConverter.TryGetHostFromUrl(entry, out var host));
        Assert.Null(host);
    }

    [Theory]
    [InlineData("https://borntoberoot.net/docs", "borntoberoot.net")]
    [InlineData("https://borntoberoot.net;10.0.0.1;http://server-01:8080", "borntoberoot.net;10.0.0.1;server-01")]
    [InlineData("10.0.0.1;https://borntoberoot.net/docs", "10.0.0.1;borntoberoot.net")]
    // A ";" in the path or query of a URL belongs to the URL, unless a new URL follows.
    [InlineData("https://shop.borntoberoot.net/cart;jsessionid=ABC123", "shop.borntoberoot.net")]
    [InlineData("https://borntoberoot.net/a?x=1;y=2", "borntoberoot.net")]
    [InlineData("https://borntoberoot.net/docs;https://example.com/a;b", "borntoberoot.net;example.com")]
    [InlineData("https://borntoberoot.net/page;v2", "borntoberoot.net")]
    // A link is pasted as one entry: what follows a URL with a path belongs to it.
    [InlineData("https://borntoberoot.net/docs;10.0.0.1", "borntoberoot.net")]
    // Line breaks end a URL and are kept (one entry per line, e.g. pasted from Excel).
    [InlineData("https://borntoberoot.net/docs\r\n10.0.0.1\r\nhttps://example.com/a;b=1", "borntoberoot.net\r\n10.0.0.1\r\nexample.com")]
    [InlineData("https://borntoberoot.net/docs\n", "borntoberoot.net\n")]
    [InlineData("10.0.0.0/24;!10.0.0.1", "10.0.0.0/24;!10.0.0.1")]
    [InlineData("server-01; 10.0.0.1", "server-01; 10.0.0.1")]
    [InlineData("", "")]
    [InlineData(null, null)]
    public void ConvertUrlsToHosts(string input, string expected)
    {
        Assert.Equal(expected, InputConverter.ConvertUrlsToHosts(input));
    }
}
