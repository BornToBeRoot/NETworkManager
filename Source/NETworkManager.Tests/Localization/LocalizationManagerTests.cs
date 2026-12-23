using System;
using System.Globalization;
using System.Linq;
using NETworkManager.Localization;
using NETworkManager.Localization.Resources;
using Xunit;

namespace NETworkManager.Tests.Localization;

public class LocalizationManagerTests
{
    static LocalizationManagerTests()
    {
        // The flags have pack URIs, the scheme is only known once WPF is loaded
        if (!UriParser.IsKnownScheme("pack"))
            UriParser.Register(new GenericUriParser(GenericUriParserOptions.GenericAuthority), "pack", -1);
    }

    [Fact]
    public void HasATranslationForEveryLanguage()
    {
        // English is the neutral language (Strings.resx). A file with a wrong name (e.g. tr_TR instead of tr-TR) isn't
        // found and the application stays English.
        var missing = LocalizationManager.List
            .Select(x => x.Code)
            .Where(code => code != "en-US" &&
                           Strings.ResourceManager.GetResourceSet(new CultureInfo(code), true, false) == null);

        Assert.Empty(missing);
    }

    [Theory]
    [InlineData("de-DE", "de-DE")]
    [InlineData("de-AT", "de-DE")]
    [InlineData("en-GB", "en-US")]
    [InlineData("es-MX", "es-ES")]
    [InlineData("fr-CA", "fr-FR")]
    [InlineData("pt-BR", "pt-BR")]
    [InlineData("pt-PT", "pt-PT")]
    [InlineData("pt-AO", "pt-PT")]
    [InlineData("zh-CN", "zh-CN")]
    [InlineData("zh-SG", "zh-CN")]
    [InlineData("zh-TW", "zh-TW")]
    [InlineData("zh-HK", "zh-TW")]
    [InlineData("nn-NO", "nb-NO")]
    [InlineData("he-IL", "en-US")]
    [InlineData("", "en-US")]
    public void DetectsTheLanguage(string culture, string expected)
    {
        Assert.Equal(expected, LocalizationManager.Detect(new CultureInfo(culture)).Code);
    }
}
