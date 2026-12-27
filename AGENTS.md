# NETworkManager - Repository Guide for AI Agents

**NETworkManager** is a network management and troubleshooting application for Windows (C#, .NET 10, WPF with
`MahApps.Metro`): remote access (Remote Desktop, PuTTY, Terminal, TigerVNC, Web Console), scanners (IP Scanner, Port
Scanner, WiFi), diagnostics (Ping Monitor, Traceroute, DNS Lookup, ...) and system tools (Firewall, Hosts File Editor,
...), with profiles for hosts and groups.

- **Repository**: https://github.com/BornToBeRoot/NETworkManager · **Docs**: https://borntoberoot.net/NETworkManager
- **License**: GNU General Public License v3 · **Platform**: Windows 10 / Server (22H2 or later) and Windows 11, x64 and ARM64
- **Maintainer**: BornToBeRoot; contributions see `CONTRIBUTING.md`, security reports see `SECURITY.md`

## Project Structure

```
Source/                           # Solution NETworkManager.sln (6 projects; references: application -> UI -> Core)
├── NETworkManager/               # WPF application (Views, ViewModels, Controls, Resources/Styles; helpers by area:
│                                 # Animations, Charts, Dialogs, Navigation, Notifications, RunCommand)
├── NETworkManager.Core/          # Logic and data without WPF / WinForms; a folder per area, namespace = folder:
│   ├── Models/                   #   business logic and data models (network tools, export, run command parser)
│   ├── Utilities/                #   helpers (ObservableRangeCollection, StatusLevel, native methods, ...)
│   ├── Settings/                 #   settings (SettingsInfo, GlobalStaticConfiguration, SettingsManager)
│   ├── Profiles/                 #   profiles and groups
│   ├── Localization/             #   Strings.resx (+ translations from Transifex)
│   ├── Documentation/            #   help links, licenses of third-party code
│   └── Update/                   #   update check
├── NETworkManager.UI/            # WPF building blocks without dependencies on the application (namespace = folder):
│   ├── Controls/                 #   custom controls (LucideIcon, StatusMessageText, ApplicationIconManager, ...)
│   ├── Converters/               #   value converters
│   ├── Validators/               #   input validation (one validator per input format)
│   ├── Utilities.WPF/            #   WPF helpers (attached properties, behaviors, RelayCommand)
│   └── Appearance/               #   themes and accents (AppearanceManager, ThemeVariants, own theme files)
├── NETworkManager.Setup/         # WiX installer
├── NETworkManager.Tests/         # xUnit tests (run by AppVeyor)
└── 3rdparty/Dragablz/            # Dragablz (MIT), stripped to what we use, modified (README.md / CHANGELOG.md)
Website/                          # Docusaurus website: docs/application (tools), docs/settings, docs/faq, docs/changelog, docs/img
Scripts/                          # PowerShell scripts (PreBuildEventCommandLine.ps1: pre-build event of the application)
├── Maintenance/                  #   update lists (OUI, ports, WHOIS servers, public suffixes, world map), Lucide icons,
│                                 #   flags, PNG optimization
└── Release/                      #   Prepare-Release.ps1: SHA256SUMS, update of the Chocolatey package, table for the release notes
Tests/Environments/               # Test environments for manual testing (SNMP, Active Directory)
.claude/skills/feature-review/    # Review skill + the app's conventions (references/conventions.md, dashboard.md)
```

Also: `Chocolatey/` (package definition; the WinGet manifests are in `microsoft/winget-pkgs`), `Images/`.

**Key libraries**: MahApps.Metro 3 (incl. the child windows), Dragablz (tabs), gong-wpf-dragdrop, LiveChartsCore (charts),
DnsClient, IPNetwork2, Lextm.SharpSnmpLib, Microsoft.PowerShell.SDK, Microsoft.Windows.CsWinRT (e.g. WiFi), WebView2,
Octokit (update check), log4net, System.Text.Json (settings / profiles), Newtonsoft.Json (JSON export), NetBeauty2
(dependency folder), WiX (installer). Distribution: setup (MSI), portable and archive on GitHub Releases, Chocolatey,
WinGet, Evergreen.

## Build, Test and CI

- **Windows only**: the solution can't be built on Linux / macOS (WPF, Windows SDK, CsWinRT). Say so when a change
  couldn't be compiled, and list what must be tested on Windows.
- Prerequisites: .NET 10 SDK (version pinned in `Source/global.json`, updated by Dependabot), Visual Studio 2026 with
  `.NET desktop development` and `Universal Windows Platform development` (or Rider + the UWP workload).
- `Source/Directory.Build.props`: target `net10.0-windows`, `TargetPlatformVersion` `10.0.22621.0` (not in the TFM -
  otherwise Dependabot can't update the NuGet packages), the version from `GlobalAssemblyInfo.cs`; runtime identifiers
  `win-x64` / `win-arm64` (application). CS0108 / CS0114 (a member hiding an inherited one) are errors: WPF binds by
  name, a hiding property silently replaces e.g. `ProfileSearch` of `ProfileHostViewModelBase`.
- Line endings: `.gitattributes` normalizes to LF in the repository (`* text=auto`).

```powershell
dotnet build .\Source\NETworkManager.sln --configuration Release
dotnet test --project .\Source\NETworkManager.Tests
cd Website; yarn install; yarn start     # docs preview (Node.js LTS); yarn build = production build
```

**AppVeyor** (`appveyor.yml`, Visual Studio 2022 image): restores, builds Release and runs the unit tests. PRs build
x64 and only `NETworkManager.csproj` (the setup only if `Source/NETworkManager.Setup/` changed); branch builds only
for `main` and tags; tags build x64 + ARM64 (setup, portable, archive), signed via SignPath.io. Builds that only change
`Website/`, `.github/`, `.claude/`, `Images/`, `Chocolatey/`, `Tests/Environments/`, `*.md` or `LICENSE` end
green without building (branch builds only for squash merges, subject ends with `(#1234)`). Version: the tag (release) or
`yyyy.M.d.0` (build date).

**GitHub Actions**: CodeQL (`codeql.yml`, weekly / on demand), website (`deploy_website.yml`: Node.js 22 + yarn,
Docusaurus Faster; all `@docusaurus/*` packages must have the same version; build on PRs, deploy only from `main` /
releases; `onBrokenAnchors` fails the build), label / milestone automation (`label.yml`, `milestone.yml`).

**Bots**: Dependabot (weekly NuGet, .NET SDK, npm, Actions; label `:heavy_check_mark: dependencies`), Mergify
(`mergify.yml`: merges PRs with `LGTM` after AppVeyor passes, bot PRs automatically except major Dependabot updates;
website changes also need `Build Website`), Transifex (`transifex.yml`: syncs the RESX files).

## Code Conventions

- MVVM: views in `Source/NETworkManager/Views/`, view models (`ViewModelBase`, `RelayCommand`) in `ViewModels/`. No logic
  in code-behind, no DI container. Style: `Source/.editorconfig`.
- Where code goes: see Project Structure (logic and data in `Core`, reusable WPF code in `UI`). Helpers of the
  application go in the folder of their area in `Source/NETworkManager/` (e.g. `Charts/`, `Dialogs/`), not in its root.
- **UI and code conventions** (commands, refresh / modify, admin rights, context menus, dialogs, tooltips, layout,
  export, settings, profiles, HTTP requests, PowerShell, shared helpers): `.claude/skills/feature-review/references/conventions.md`
  - read it before changing UI or view model code. Follow existing patterns; keep the code simple (no abstraction for a
  single use).
- **Localization**: never hard-code user-visible text (also not in Models: map exceptions to localized strings in the
  view model). Add strings only to `Strings.resx` (English) and, in alphabetical order, to `Strings.Designer.cs`;
  reuse existing strings. Translations come from [Transifex](https://app.transifex.com/BornToBeRoot/NETworkManager/dashboard/).
- **Icons**: Lucide only - `{icons:Lucide Kind=Router}` (`xmlns:icons="clr-namespace:NETworkManager.Controls;assembly=NETworkManager.UI"`),
  usually as `Visual` of a `VisualBrush` (opacity mask of a 16 × 16 `Rectangle`, fill `MahApps.Brushes.Gray3`), in C#
  `new LucideIcon { Kind = LucideIconKind.Router }`. A new icon: add it to `$Icons` in `Scripts/Maintenance/Create-LucideIcons.ps1` and
  run the script (don't edit `LucideIcons.cs`).
- **XAML prefixes**: one prefix per namespace - `icons` (`NETworkManager.Controls` of `NETworkManager.UI`: Lucide and
  the shared controls), `internalControls` (controls of the application), `profileViews` (`NETworkManager.Profiles` of
  the application), `mah` (`http://metro.mahapps.com/winfx/xaml/controls`), `models`, `system`.
- **Third-party code**: license in `Source/NETworkManager.Core/Documentation/Licenses/` (+ `Content` entry in the csproj), an
  entry in `LibraryManager` and in the README; embedded single files keep their license header (e.g. `AirspacePanel.cs`).
  `Source/3rdparty/Dragablz`: change only when needed, keep changes small, don't reformat, add an entry to its `CHANGELOG.md`.
- **Generated lists** (OUI, ports, WHOIS servers, public suffixes, world map, Lucide icons) are updated with the scripts
  in `Scripts/Maintenance/`, not by hand.
- **Tests**: xUnit in `Source/NETworkManager.Tests/<Area>/<Class>Tests.cs`. Put testable logic (parsing, mapping,
  decisions) in small public static methods in `NETworkManager.Core` (no `InternalsVisibleTo`), also the logic of the
  controls in `NETworkManager.UI` (e.g. `InputConverter`).
  UI, system APIs and network behaviour are tested manually on Windows.
- **Plans and reviews**: local, not committed: `.claude/plans/` and `.claude/reviews/` (e.g. `ping-monitor.md`). Read the
  file of the area first - it records verified findings, decisions and open items.

## UI Design System

Calm look on top of MahApps.Metro (no WPF Fluent / WPF-UI). Use the existing tokens and styles instead of local colors,
sizes or templates; theme-dependent brushes always with `DynamicResource`.

**Themes** (`Appearance/` in `NETworkManager.UI`): MahApps `Light` / `Dark` plus own themes from `ThemeVariants` (dark Black,
Midnight, Steel, Indigo; light Mist, Soft, Paper) and own accents (Sky, Ocean, Mint, Rose, Coral, Gold, Lavender,
Slate, Graphite), created on demand in `AppearanceManager.ChangeTheme` (on failure: the default theme). A theme is dark
by the brightness of its background (`ThemeVariants.IsDark`), not by its name. Default accent: Mint. Settings:
`Appearance_Theme`, `Appearance_Accent`, `Appearance_AccentGlowIntensity` (Off / Subtle / Medium (default) / Strong),
`Appearance_Animations` (System / On / Off). The embedded consoles get the theme colors
(`AppearanceManager.ConsoleBackground` / `ConsoleForeground` / `ConsoleBoldForeground`, event `ConsoleColorsChanged`).

**Brushes** computed by `AppearanceManager` on every theme change:

| Key | Use |
|---|---|
| `Brushes.Surface.Frame` | window frame, title bar, navigation |
| `Brushes.Surface.Window` / `.Inactive` | `FrameWindow` background with the accent glow (half when inactive) |
| `Brushes.Surface.Border` | all lines and surface borders (boxes, cards, separators, tabs, grid headers, popups, tooltips, dialogs); inputs / check boxes keep `MahApps.Brushes.Gray8` |
| `Brushes.Navigation.Selected` | selected tool in the navigation |
| `Brushes.Control.MouseOver` / `.Pressed` / `.Border.MouseOver` | hover / pressed of icon buttons, lists, tabs; input border on hover |
| `Brushes.Button.Background` / `.MouseOver` / `.Pressed` | secondary buttons, title bar fields |
| `Brushes.Status.Success` / `.Warning` / `.Error` | status icons, texts, validation - never hard-code these colors |
| `MahApps.Brushes.DataGrid.Selection.*` | data grid selection (accent tinted) |

Charts use `ChartColors` (theme-aware palettes, gradient `AreaFill`).

**Tokens** (`Resources/Styles/Theme.xaml`): font `Segoe UI Variable Text, Segoe UI`; `Fonts.Family.Mono` (`Cascadia Mono,
Consolas`) for technical values (IP / MAC addresses, hostnames, ports, subnets, DNS servers, BSSID, OIDs, URLs, DNS
records, raw output and inputs with such a watermark) - names, descriptions, states, times and paths use the UI font.
Corner radii `CornerRadius.Control` 4, `.Control.Inner` 3, `.Overlay` / `.Card` 8. `Brushes.Overlay` (dialog overlay),
`FocusVisual.Ring` (gray, no accent). Type scale (`TextBlockStyles.xaml`): `DefaultTextBlock` 14, `HeaderTextBlock` 16
SemiBold, `MessageTextBlock` 16 gray.

**Layout**: the window frame (`FrameWindow`) holds the navigation and rounded boxes (`ViewBox`, gap 6, content in a `ClippedContent` grid) for the view and
the profiles; host views set `ViewLayoutHelper.HasOwnBoxes`. Cards (dashboard widgets, Ping Monitor hosts):
`CardBorder`; groups: `SectionExpander`. Headers 36 high. Tabs (VS Code-like, Dragablz): change the tab look only in
`DragablzStyles.xaml`; a single tab is shown as the view title; dragged-out tabs merge on the whole tab bar
(`MergeTargetArea="HeaderPanel"`, `ShowMergeHint`) - features of our modified Dragablz. Data grids: rows 30 high; list design (rows 36 high, chevron, details as part of the row, groups with `ListDataGridGroupExpander`): `ListDataGrid` (`ListDataGridStyles.xaml`,
first used by the Traceroute).
Navigation lists (main window, settings, pages of the profile / group dialog): rounded pill on mouse over / selected and
an accent indicator of the selected item (`NavigationListBoxItem`, `ListBoxStyles.xaml`); lists and tables keep a
full-width row highlight.
Windows have rounded corners on Windows 11 (`WindowCornerHelper.RoundCorners`).

**Controls**:
- Buttons: `HighlightedButton` (accent, the main button of a dialog, e.g. **Save**), `DefaultButton` / `ImageWithTextButton`
  (min. width 100), `ImageButton` / `ImageDropDownButton` (transparent icon buttons). Status labels in the title bar
  (update available, restart required): `TitleBarBadgeButton` (accent tint, icon + text, text only in a wide window).
- Disabled = `Opacity 0.55`, no veil. Read-only inputs while a task runs: `IsReadOnly` + `ComboBoxReadOnlyBehavior`.
- Drop-downs: `ComboBoxPopupBehavior`. Dialogs: `DefaultChildWindow` for all dialogs.
- Progress: `DefaultMetroProgressBar`, `ProgressRingSmall` / `Medium` / `Large` (16 inline / 24 dialogs / 48 centered);
  scanner progress and countdowns via `SmoothProgress.Value`.
- Status values in lists: `StatusDot` (`Tag` = `StatusLevel` via a `*ToStatusLevelConverter`; template columns set
  `ClipboardContentBinding`).
- Empty areas: `EmptyStateMessage` (`Icon`, `Text`); loading texts stay `MessageTextBlock`. Not elevated:
  `AdminNotice` (`*AdminMessage` + restart button) below the list.
- Status messages below the input: `StatusMessageText` (`Text`, `Level` = `StatusLevel`); the view model sets
  `StatusMessageLevel` with every `StatusMessage`. Never the accent color for messages. Long messages collapse on
  their own - append one line per error, don't cap it yourself.
- Template copies of MahApps (keep in sync when updating the package): ComboBox toggle, ToolTip,
  ContextMenu / submenu, scrollbar thumb, `DefaultChildWindowTemplate`, `MahApps.Styles.DataGridRow`.

**Motion**: only `Opacity` / `RenderTransform`, 150-250 ms, quadratic ease-out, no bounce, no staggered lists, no view
transitions when switching tools; check `AppearanceManager.AnimationsEnabled` when an animation starts. Existing:
`ChildWindowAnimation`, `SelectionIndicatorAnimation`, `ExpanderAnimation`, `SmoothProgress`, notification slide-in, tab
reorder slide (Dragablz `StackOrganiser`, `Canvas.Left`, switch set in `App.xaml.cs`). Short color / opacity fades
(hover layers, tooltip, overlay) are always shown. The accent glow is only in the window frame. Native windows (Remote
Desktop, PuTTY, Terminal, TigerVNC, WebView2) can't be animated, clipped or put in per-pixel transparent windows
(`AllowsTransparency`); the whole window can be transparent (`WindowTransparencyHelper`, uniform alpha).

## Architecture

- **Profiles**: JSON files (legacy XML migrated), optionally AES-encrypted (`.encrypted`); settings are JSON too.
  Profile fields `<Tool>_*` in `ProfileInfo`, group defaults in `GroupInfo` (profile → group → settings), resolved in
  `NETworkManager.Core/Profiles/Application/<Tool>.cs`. A reference to a named list entry of the settings (DNS server, port
  profile) stores its ID and the values as fallback (`INamedReference`, `NamedReferenceInput`), so a renamed entry is
  still found and a shared profile file works without it. The tool lists of the profile / group dialog are sorted by
  the `ProfileName` / `GroupViewName` enum value: add a new value at its visible position.
- **Settings**: `<Tool>_<Name>` in `SettingsInfo`, defaults in `GlobalStaticConfiguration`. Migrations in
  `SettingsManager`: `UpgradeToLatest` runs on **every** update until the release - its blocks move into the dated
  `UpgradeTo_<version>` method at release, otherwise e.g. deleted default entries come back. Default list entries with
  an ID are added on the first start / in the upgrade step, not in the property initializer (new IDs on every start
  would break references). A changed default only applies to new installations. The position of the main window is
  saved per device in the local settings (`LocalSettingsInfo.Window_Placement`, `MainWindowPlacementSettings`; the
  settings can be shared between devices).
- **Open a tool from code**: `NavigationManager.Open(new ApplicationRequest(ApplicationName.X) { Target = ... })` or a
  derived request (`Navigation/ApplicationRequest.cs`: `PortScannerRequest`, `DNSLookupRequest`, `RDAPRequest`, `WakeOnLANRequest`,
  `SubnetCalculatorRequest`, `LookupRequest`). Results of the tools use the shared **Open in** context menu
  (`OpenInMenuItem` + `OpenInTarget`). `Profile` runs a profile, `Start = false` only fills in the input.
  `MainWindow` calls `IApplicationRequestHandler.Open(request)` on the tool's view (host views: `AddTab(...)`). Don't
  reference other tools' views or view models.
- **Run command** (`Ctrl+Shift+P`, title bar box, optional global hotkey): parser in `NETworkManager.Core/Models/RunCommand/`,
  commands, validation and requests in `Source/NETworkManager/RunCommand/RunCommandManager.cs`, dialog `RunCommandViewModel` /
  `RunCommandChildWindow`, docs `Website/docs/run-command.md`. A target is validated with the same validator as the
  tool's input field and profile dialog.
- **Large lists**: `ObservableRangeCollection<T>.ReplaceAll(items)` for lists that are reloaded completely (one
  `Reset`); results appended while a scan runs are buffered and flushed by a timer (`IPScannerViewModel`).
- **Setup** (`NETworkManager.Setup`, WiX, per-machine): an update removes the old version and installs all files regardless
  of their file version (`REINSTALLMODE=amus`, otherwise a library with a lower file version is missing afterwards). The
  installation folder is found by the component GUID of `NETworkManager.exe` - never change it. `DESKTOPSHORTCUT=0` is saved in
  `HKLM\SOFTWARE\NETworkManager`.
- **Embedded tools**: Remote Desktop (`AxMSTSCLib`, `WindowsFormsHost`), PuTTY, Terminal and TigerVNC (process
  window embedding with `WindowsFormsHost`), Web Console (WebView2).
- **Terminal** (named PowerShell up to 2026.12.18.1, old files are upgraded by `PowerShellRename`): the consoles of the
  settings (`Terminal_Consoles`, `ConsoleManager`; only `pwsh`, `powershell`, `cmd` and `wsl`, others can't be embedded).
  Detected consoles have fixed IDs - never change them. Remote console, command and execution policy only exist for
  PowerShell; a console that isn't configured shows a message, never another console.
- **Dashboard**: widgets `<Name>WidgetView` + `<Name>WidgetViewModel` in `Views/DashboardView.xaml(.cs)`. Privacy:
  anything that sends the IP address to a web service or runs continuously is opt-in. Rules for showing / checking,
  sizes and layout and adding a widget: `.claude/skills/feature-review/references/dashboard.md`.
- **Security / privacy**: no telemetry; optional third-party services (GitHub API, ipify.org, ip-api.com, Cloudflare);
  official binaries signed via SignPath.io; vulnerability reports via `SECURITY.md`.

## Common Scenarios

**New network tool**
1. Model in `NETworkManager.Core/Models/`, view model in `ViewModels/`, view in `Views/`.
2. Register it in `ApplicationName` / `ApplicationManager`, show / hide it in `MainWindow.xaml.cs`
   (`OnApplicationViewVisible` / `OnApplicationViewHide`) and add it to the application list of existing users in
   `SettingsManager` (upgrade step).
3. A tool that accepts a target or profile: implement `IApplicationRequestHandler` in its (host) view and add a run
   command in `RunCommandManager` (command, aliases, the input field's validator, `TargetApplications`).
4. Docs in `Website/docs/application/` (+ the command table in `run-command.md`), mapped in `DocumentationManager`;
   strings and a changelog entry.

**New setting**
1. `<Tool>_<Name>` in `SettingsInfo` + default in `GlobalStaticConfiguration`.
2. UI on the tool's settings page (`<Tool>SettingsView.xaml` + view model). A new settings page: register it in
   `SettingsViewManager` (`SettingsName.<Tool>`), `SettingsViewModel` and `DocumentationManager`.
3. A tool that must react while it is open subscribes to `SettingsManager.Current.PropertyChanged` (reference:
   `FirewallViewModel`). Options that need explanation get a help icon (`HelpImageRectangle` + `HelpMessage_*`).
4. Document it in the `## Settings` section of `Website/docs/application/<tool>.md` and add a changelog entry.

**New language**
1. Entry in `LocalizationManager.List` and the flag `Source/NETworkManager/Resources/Flags/<code>.png`. A second variant
   of a language (e.g. `fr-CA` next to `fr-FR`) also needs a rule in `LocalizationManager.Detect` for the other regions
   (e.g. `fr-BE`) and a test case.
2. Mapping in `.github/transifex.yml` (`fr_CA: fr-CA`) **before** the first sync, otherwise the file is named
   `Strings.fr_CA.resx` and never used. `LocalizationManagerTests` checks that the list and the files match.
3. Code signing: the `artifacts` configuration on SignPath.io (not in the repository, changed by the maintainer) lists
   every language three times (zip files, x64 setup, ARM64 setup). Update it after the merge and before the next release
   tag, otherwise the `NETworkManager.Core.resources.dll` of the language isn't signed.
4. Docs: list and number of languages in `Website/docs/settings/language.md`, number in `README.md` (two places) and
   `Website/docs/introduction.mdx`, and a changelog entry.

## Documentation

- Docs in `Website/docs/` (Markdown / MDX, relative links, code blocks with a language), screenshots in
  `Website/docs/img/` (`../img/<name>.png` from `docs/application/`), new sections in `Website/sidebars.js`.
  `docs/application/<tool>.md` documents toolbar, context menu, shortcuts and every setting / dialog field (Type /
  Default / Example). Broken anchors fail the website build.
- **Changelog** (`Website/docs/changelog/next-release.md`): every user-visible change gets an entry with a PR or commit
  link. Keep it short and simple - users skim it:
  - One line per change, usually one sentence (at most two), written for users: what changed and why it matters, not
    how it was implemented (no thread counts, internal class names, timings, translation details).
  - Merge related changes of one tool into one entry (e.g. several fixes of one area); a merged entry keeps all its PR /
    commit links. Prefer merging over dropping.
  - Put an entry under the tool it affects (`**Tool**` heading). A change in several tools gets an entry under each
    tool (don't list several tools in one entry); only changes of the whole application (e.g. all host inputs, all
    dialogs) go at the top of the section.
  - Breaking changes keep every fact users need to adapt (renamed settings, export columns / keys, changed formats).
  - Link the docs (`See [Section](../application/<tool>.md#anchor)`) only for new features or settings, with existing
    anchors.
