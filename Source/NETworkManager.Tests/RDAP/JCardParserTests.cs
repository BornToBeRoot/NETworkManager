using NETworkManager.Models.RDAP;
using Newtonsoft.Json.Linq;
using Xunit;

namespace NETworkManager.Tests.RDAP;

public class JCardParserTests
{
    private static RDAPContact Parse(string property) => JCardParser.Parse(JArray.Parse($"[\"vcard\", [{property}]]"));

    [Theory]
    [InlineData("""["adr", {}, "text", ["PO 1", "", "Street 1", "City", "ST", "12345", "US"]]""", "PO 1|Street 1|12345 City|ST|US")]
    [InlineData("""["adr", {}, "text", ["", "", ["Street 1", "Floor 2"], "City", "", "", ""]]""", "Street 1|Floor 2|City")]
    [InlineData("""["adr", { "cc": "DE" }, "text", ["", "", "Street 1", "City", "", "", ""]]""", "Street 1|City|DE")]
    [InlineData("""["adr", { "label": "Street 1\nCity" }, "text", ["", "", "", "", "", "", ""]]""", "Street 1|City")]
    [InlineData("""["adr", { "label": ["Street 1", "City"] }, "text", ""]""", "Street 1|City")]
    [InlineData("""["adr", {}, "text", "", "", "Street 1", "City", "ST", "12345", "US"]""", "Street 1|12345 City|ST|US")]
    [InlineData("""["adr", {}, "text", ["Street 1", "City"]]""", "Street 1|City")]
    [InlineData("""["adr", { "cc": "DE" }, "text", ["Street 1", "City"]]""", "Street 1|City|DE")]
    [InlineData("""["adr", { "cc": "DE" }, "text", ["Street 1", "DE"]]""", "Street 1|DE")]
    [InlineData("""["adr", {}, "text", "Street 1\nCity"]""", "Street 1|City")]
    [InlineData("""["adr", {}, "text", { "street": "Street 1", "city": "City" }]""", "Street 1|City")]
    public void Parse_ReadsAddresses(string property, string expected)
    {
        Assert.Equal(expected, string.Join('|', Assert.Single(Parse(property).Addresses)));
    }

    [Fact]
    public void Parse_IgnoresEmptyAddresses()
    {
        Assert.Empty(Parse("""["adr", {}, "text", ["", "", "", "", "", "", ""]]""").Addresses);
    }

    [Fact]
    public void Parse_ReadsPhoneNumbersWithTheirType()
    {
        var phone = Assert.Single(Parse("""["tel", { "type": ["work", "fax"] }, "uri", "tel:+1.234"]""").Phones);

        Assert.Equal("+1.234", phone.Value);
        Assert.Equal(["work", "fax"], phone.Types);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""["vcard"]""")]
    [InlineData("""["vcard", "x"]""")]
    public void Parse_ReturnsNullWithoutAJCard(string json)
    {
        Assert.Null(JCardParser.Parse(JToken.Parse(json)));
    }
}
