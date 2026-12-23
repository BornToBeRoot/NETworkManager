using System;
using System.Globalization;
using System.IO;
using System.IO.Packaging;
using System.Linq;
using System.Runtime.CompilerServices;
using NETworkManager.Localization;
using NETworkManager.Localization.Resources;
using Xunit;

namespace NETworkManager.Tests.Localization;

public class LocalizationManagerTests
{
    static LocalizationManagerTests()
    {
        // The flags have pack URIs, PackUriHelper registers the scheme (not registered here, WPF could do it at the
        // same time in another test)
        RuntimeHelpers.RunClassConstructor(typeof(PackUriHelper).TypeHandle);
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

    [Fact]
    public void HasNoTranslationWithoutALanguage()
    {
        // Every translation file is built into a folder with the culture of its file name (e.g. "tr_TR" for a file with a
        // wrong name, which is never used, or a language that is missing in the list)
        var fileName = $"{typeof(Strings).Assembly.GetName().Name}.resources.dll";

        var unknown = Directory.GetDirectories(AppContext.BaseDirectory)
            .Where(folder => File.Exists(Path.Combine(folder, fileName)))
            .Select(Path.GetFileName)
            .Except(LocalizationManager.List.Select(x => x.Code));

        Assert.Empty(unknown);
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
