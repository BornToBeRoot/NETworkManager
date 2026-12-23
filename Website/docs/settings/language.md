---
sidebar_position: 3
description: "Change the NETworkManager user interface language. Available in 29 languages with community translations via Transifex."
keywords: [NETworkManager, language settings, localization, translations, multilingual, Transifex]
---

# Language

### Language

Language for the user interface of the application.

**Type:** `NETworkManager.Localization.LocalizationInfo`

**Default:** Display language of Windows, or `English` (`en-US`) if it is not available

**Possible values:**

- `English` (`en-US`)
- `German (Germany)` (`de-DE`)
- `Luxembourgish (Luxembourg)` (`lb-LU`)
- `Chinese (China)` (`zh-CN`)
- `Chinese (Taiwan)` (`zh-TW`)
- `Czech (Czech Republic)` (`cs-CZ`)
- `Danish (Denmark)` (`da-DK`)
- `Dutch (Netherlands)` (`nl-NL`)
- `Finnish (Finland)` (`fi-FI`)
- `French (France)` (`fr-FR`)
- `Greek (Greece)` (`el-GR`)
- `Hungarian (Hungary)` (`hu-HU`)
- `Indonesian (Indonesia)` (`id-ID`)
- `Italian (Italy)` (`it-IT`)
- `Japanese (Japan)` (`ja-JP`)
- `Korean (Korea)` (`ko-KR`)
- `Norwegian (Norway)` (`nb-NO`)
- `Polish (Poland)` (`pl-PL`)
- `Portuguese (Brazil)` (`pt-BR`)
- `Portuguese (Portugal)` (`pt-PT`)
- `Romanian (Romania)` (`ro-RO`)
- `Russian (Russia)` (`ru-RU`)
- `Slovak (Slovakia)` (`sk-SK`)
- `Slovenian (Slovenia)` (`sl-SI`)
- `Spanish (Spain)` (`es-ES`)
- `Swedish (Sweden)` (`sv-SE`)
- `Turkish (Turkey)` (`tr-TR`)
- `Ukrainian (Ukraine)` (`uk-UA`)
- `Vietnamese (Vietnam)` (`vi-VN`)

:::note

Until a language is selected, the display language of Windows is used. If only another region of the language is available, that one is used (e.g. `German (Germany)` for German (Austria)). Changes to this value will take effect after restarting the application.

:::

:::info

English, German and Luxembourgish are provided as official languages. Other languages are provided by the community. If you want to help translate the application, you can join the project on [Transifex](https://transifex.com/BornToBeRoot/NETworkManager). Please report any issues with the translations on [GitHub](https://github.com/BornToBeRoot/NETworkManager/issues/new/choose). See also the [contribution guidelines](https://github.com/BornToBeRoot/NETworkManager/blob/main/CONTRIBUTING.md).

:::
