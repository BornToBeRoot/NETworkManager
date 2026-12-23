using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace NETworkManager.Localization;

/// <summary>
///     Class provides variables/methods to manage localization.
/// </summary>
public class LocalizationManager
{
    /// <summary>
    ///     Constant for the default culture code.
    /// </summary>
    private const string DefaultCultureCode = "en-US";

    /// <summary>
    ///     Constant with the path to the flag images.
    /// </summary>
    private const string BaseFlagImageUri =
        @"pack://application:,,,/NETworkManager;component/Resources/Flags/";

    /// <summary>
    ///     Variable for the instance of the class.
    /// </summary>
    private static LocalizationManager _instance;

    /// <summary>
    ///     Create an instance and load the language based on the culture code.
    /// </summary>
    /// <param name="cultureCode">Culture code (default is "en-US"). See also <see cref="LocalizationInfo.Code" />.</param>
    private LocalizationManager(string cultureCode = DefaultCultureCode)
    {
        if (string.IsNullOrEmpty(cultureCode))
            cultureCode = Detect(CultureInfo.CurrentUICulture).Code;

        var info = GetLocalizationInfoBasedOnCode(cultureCode) ?? List.First();

        if (info.Code != List.First().Code)
        {
            Change(info);
        }
        else
        {
            Current = info;
            Culture = new CultureInfo(info.Code);
        }
    }

    /// <summary>
    ///     List with all <see cref="LocalizationInfo" />s.
    /// </summary>
    public static List<LocalizationInfo> List =>
    [
        // Official
        new("English", "English", GetImageUri("en-US"), "en-US", true),
        new("German (Germany)", "Deutsch", GetImageUri("de-DE"), "de-DE", true),
        new("Luxembourgish (Luxembourg)", "Lëtzebuergesch", GetImageUri("lb-LU"), "lb-LU", true),


        // Community            
        new("Chinese (China)", "大陆简体", GetImageUri("zh-CN"), "zh-CN"),
        new("Chinese (Taiwan)", "台灣正體", GetImageUri("zh-TW"), "zh-TW"),
        new("Czech (Czech Republic)", "Čeština", GetImageUri("cs-CZ"), "cs-CZ"),
        new("Danish (Denmark)", "Dansk", GetImageUri("da-DK"), "da-DK"),
        new("Dutch (Netherlands)", "Nederlands", GetImageUri("nl-NL"), "nl-NL"),
        new("Finnish (Finland)", "Suomi", GetImageUri("fi-FI"), "fi-FI"),
        new("French (France)", "Français", GetImageUri("fr-FR"), "fr-FR"),
        new("Greek (Greece)", "Ελληνικά", GetImageUri("el-GR"), "el-GR"),
        new("Hungarian (Hungary)", "Magyar", GetImageUri("hu-HU"), "hu-HU"),
        new("Indonesian (Indonesia)", "Bahasa Indonesia", GetImageUri("id-ID"), "id-ID"),
        new("Italian (Italy)", "Italiano", GetImageUri("it-IT"), "it-IT"),
        new("Japanese (Japan)", "日本語", GetImageUri("ja-JP"), "ja-JP"),
        new("Korean (Korea)", "한국어", GetImageUri("ko-KR"), "ko-KR"),
        new("Norwegian (Norway)", "Norsk (bokmål)", GetImageUri("nb-NO"), "nb-NO"),
        new("Polish (Poland)", "Język polski", GetImageUri("pl-PL"), "pl-PL"),
        new("Portuguese (Brazil)", "português brasileiro", GetImageUri("pt-BR"), "pt-BR"),
        new("Portuguese (Portugal)", "português europeu", GetImageUri("pt-PT"), "pt-PT"),
        new("Romanian (Romania)", "Română", GetImageUri("ro-RO"), "ro-RO"),
        new("Russian (Russia)", "Русский", GetImageUri("ru-RU"), "ru-RU"),
        new("Slovak (Slovakia)", "Slovenčina", GetImageUri("sk-SK"), "sk-SK"),
        new("Slovenian (Slovenia)", "slovenski jezik", GetImageUri("sl-SI"), "sl-SI"),
        new("Spanish (Spain)", "Español", GetImageUri("es-ES"), "es-ES"),
        new("Swedish (Sweden)", "Svenska", GetImageUri("sv-SE"), "sv-SE"),
        new("Turkish (Turkey)", "Türkçe", GetImageUri("tr-TR"), "tr-TR"),
        new("Ukrainian (Ukraine)", "Українська", GetImageUri("uk-UA"), "uk-UA"),
        new("Vietnamese (Vietnam)", "Tiếng Việt", GetImageUri("vi-VN"), "vi-VN"),
    ];

    /// <summary>
    ///     Variable with the currently used <see cref="LocalizationInfo" />.
    /// </summary>
    public LocalizationInfo Current { get; private set; } = new();

    /// <summary>
    ///     Variable with the currently used <see cref="CultureInfo" />.
    /// </summary>
    public CultureInfo Culture { get; private set; }

    /// <summary>
    ///     Returns the current instance of the class.
    ///     The language can be set on creation (first call), by passing a culture code (like "en-US") as parameter.
    ///     Use <see cref="Change(LocalizationInfo)" /> to change it later.
    /// </summary>
    /// <param name="cultureCode">Culture code (default is "en-US"). See also <see cref="LocalizationInfo.Code" />.</param>
    /// <returns>Instance of the class.</returns>
    public static LocalizationManager GetInstance(string cultureCode = DefaultCultureCode)
    {
        _instance ??= new LocalizationManager(cultureCode);

        return _instance;
    }

    /// <summary>
    ///     Method to build the uri for a flag image based on the culture code.
    /// </summary>
    /// <param name="cultureCode">Culture code like "en-US".</param>
    /// <returns>Uri of the flag image.</returns>
    private static Uri GetImageUri(string cultureCode)
    {
        return new Uri($"{BaseFlagImageUri}{cultureCode}.png");
    }

    /// <summary>
    ///     Method to get the <see cref="LocalizationInfo" /> based on the culture code.
    /// </summary>
    /// <param name="cultureCode"></param>
    /// <returns>Return the <see cref="LocalizationInfo" /> or null if not found.</returns>
    private static LocalizationInfo GetLocalizationInfoBasedOnCode(string cultureCode)
    {
        return List.FirstOrDefault(x => x.Code == cultureCode);
    }

    /// <summary>
    ///     Method to detect the language for a culture (e.g. the display language of Windows): the language with the same
    ///     code, otherwise the language of another region (e.g. German (Germany) for "de-AT"), otherwise English.
    /// </summary>
    /// <param name="culture">Culture to detect the language for.</param>
    /// <returns><see cref="LocalizationInfo" /> of the detected language.</returns>
    public static LocalizationInfo Detect(CultureInfo culture)
    {
        if (GetLocalizationInfoBasedOnCode(culture.Name) is { } exactMatch)
            return exactMatch;

        switch (culture.TwoLetterISOLanguageName)
        {
            // Outside of Brazil, Portuguese follows the European spelling
            case "pt":
                return GetLocalizationInfoBasedOnCode("pt-PT");
            // Norwegian (nynorsk), only bokmål is available
            case "nn":
                return GetLocalizationInfoBasedOnCode("nb-NO");
        }

        // The parent also contains the script (e.g. "zh-Hant" for "zh-HK" and "zh-TW")
        for (var parent = culture; parent.Name.Length > 0; parent = parent.Parent)
        {
            if (List.FirstOrDefault(x => new CultureInfo(x.Code).Parent.Name == parent.Name) is { } match)
                return match;
        }

        return List.First();
    }

    /// <summary>
    ///     Method to change the language.
    /// </summary>
    /// <param name="info">
    ///     <see cref="LocalizationInfo" />
    /// </param>
    public void Change(LocalizationInfo info)
    {
        Current = info;

        Culture = new CultureInfo(info.Code);
    }
}