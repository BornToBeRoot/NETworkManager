using NETworkManager.Models.RDAP;
using Xunit;

namespace NETworkManager.Tests.RDAP;

public class RDAPClientTests
{
    private static RDAPResponse Parse(string json) => RDAPClient.CreateResult(null, "https://rdap.example/x", json).Response;

    [Theory]
    [InlineData("""{ "country": ["US"], "handle": "H" }""", "US")]
    [InlineData("""{ "country": ["US", null, "CA"], "handle": "H" }""", "US, CA")]
    [InlineData("""{ "country": { "a": 1 }, "handle": "H" }""", null)]
    [InlineData("""{ "country": 1, "handle": "H" }""", "1")]
    [InlineData("""{ "country": [], "handle": "H" }""", null)]
    public void CreateResult_AcceptsOtherTypesForText(string json, string expected)
    {
        var response = Parse(json);

        Assert.Equal(expected, response.Country);
        Assert.Equal("H", response.Handle);
    }

    [Theory]
    [InlineData("\"startAutnum\": [1]")]
    [InlineData("\"startAutnum\": { \"a\": 1 }")]
    [InlineData("\"startAutnum\": \"x\"")]
    [InlineData("\"events\": \"x\"")]
    [InlineData("\"events\": { \"eventAction\": \"x\" }")]
    [InlineData("\"events\": [\"x\", [1]]")]
    [InlineData("\"secureDNS\": [1]")]
    [InlineData("\"secureDNS\": { \"delegationSigned\": [true], \"dsData\": [{ \"keyTag\": [1] }] }")]
    [InlineData("\"entities\": [{ \"publicIds\": { \"type\": \"x\" } }]")]
    public void CreateResult_KeepsTheOtherMembers(string member)
    {
        var response = Parse($$"""{ "handle": "H", {{member}}, "ldhName": "example.com" }""");

        Assert.Equal("H", response.Handle);
        Assert.Equal("example.com", response.LdhName);
    }

    [Theory]
    [InlineData("{}", RDAPErrorKind.InvalidResponse)]
    [InlineData("""{ "rdapConformance": ["rdap_level_0"], "notices": [] }""", RDAPErrorKind.InvalidResponse)]
    [InlineData("[]", RDAPErrorKind.InvalidResponse)]
    [InlineData("null", RDAPErrorKind.InvalidResponse)]
    [InlineData("<html>", RDAPErrorKind.InvalidResponse)]
    [InlineData("""{ "errorCode": 404, "title": "Not found" }""", RDAPErrorKind.NotFound)]
    [InlineData("""{ "errorCode": "500", "title": "Failed", "description": ["Text"] }""", RDAPErrorKind.HttpError)]
    public void CreateResult_ThrowsForErrorsAndEmptyResponses(string json, RDAPErrorKind expected)
    {
        Assert.Equal(expected, Assert.Throws<RDAPException>(() => Parse(json)).Kind);
    }
}
