# Dashboard widgets

Read this before changing or adding a widget (linked from `AGENTS.md`).

The dashboard (`Views/DashboardView.xaml(.cs)`) hosts the widgets: network connection, latency, speed test, WiFi,
IP geolocation, DNS resolver. Each widget is `<Name>WidgetView` + `<Name>WidgetViewModel` in a `CardBorder`.

**Look**: header with a 32 px Lucide icon + title (`MessageTextBlock`) and icon buttons on the right (Copy all, Refresh
for widgets that check once); content margin 10; rows 26 high with a gap of 5 (label normal, value bold, technical
values in `Fonts.Family.Mono`, states with `StatusDot`); values open in other tools via a context menu
(`NavigationManager.Open`) + Copy.

## Show / enable
- `Dashboard_Show<Name>Widget` shows / hides a widget (default shown). The view is created when it is shown the
  first time (`ShowWidget`); a hidden widget doesn't check or send anything.
- Privacy defaults: a single connectivity ping per check is on by default (network connection: `Dashboard_PingPublicIPAddress`,
  can be disabled). Anything that sends the IP address to a web service (ipify, ip-api.com) or runs continuously
  (latency pings) is opt-in: `Dashboard_Check<Name>` off by default; while it is off the widget shows what it would
  do and an **Enable** button that sets the setting (the network connection shows the pinged address instead).
  Local reads that send nothing (WiFi widget, no scan) are on by default without a check setting.
  A changed default only applies to new installations (saved settings keep their value).
- Settings > Dashboard has one section per widget in the order of the dashboard; the check switch is disabled while
  the widget is hidden (the value is kept).

## When widgets check
- *One-shot widgets* (network connection, IP geolocation, DNS resolver) never check in their constructor. The
  dashboard calls `Check()` (`CheckWidgets`): at the start, after a network change, when a setting in `CheckSettings`
  changed (marked outdated, checked in `OnViewVisible`), and when the dashboard / window is shown again and the last
  check is at least `Dashboard_RecheckInterval` (60 s) old. "Shown again" = another tool / the settings were shown, or
  the window is restored from minimized / the tray - not maximize / restore down. A check requested while one runs
  is queued (`_recheckPending`) and dropped if the widget was hidden meanwhile.
- *Live widgets* (latency, WiFi) only run while the widget is shown and enabled, the dashboard is the selected view
  and the main window is shown (`UpdateLiveWidgets`; `OnViewHide`, `OnMainWindowHidden` from `MainWindow` on
  minimize / tray). They keep the values of their time window (60 s, `Dashboard_LatencyWindow` /
  `Dashboard_WiFiWindow`, chart: `LiveTimeChart`) across pauses (a gap in the chart, not counted as lost) and start
  empty after a network change or when their check is disabled. The WiFi widget has no check setting (local data
  only, no scan: `WiFi.GetCurrentConnection`) and keeps its chart across network changes until another SSID connects.
- The speed test only runs when started; hiding it cancels a running test.

## Sizes / layout
- The widgets are rows of a `StackPanel` with a gap of 10 between the visible rows (not below the last one). A row
  that can hold two widgets is a `Grid` with the columns `* 10 * 10 *` and two rows: `ArrangeRow(row, first, second,
  sideBySide)` puts them side by side (first 2/3, second 1/3) or one below the other with the full width (gap 10); a
  hidden widget leaves no space, the other one spans the row.
- Side by side only if both fit: `IsSideBySide` checks first ≥ 2/3 (`FirstWidgetMinWidth` 660: network connection,
  speed test, IP geolocation) and second ≥ 1/3 (`SecondWidgetMinWidth` 280: WiFi, latency, DNS resolver) of the row.
  All rows use the same widths and switch together (~995 px), so the widgets of the rows always have the same
  widths. These are not `MinWidth`s of the widgets: in their own row they get the window width.
- Two columns inside a widget (WiFi values, latency targets next to the network connection) from the same width for all
  widgets: `DashboardView.TwoColumnsMinWidth` 560 (own row, or 1/3 of a big screen).
- Widgets side by side have the same height: the row stretches both content controls, so the root of a widget must
  fill its height (a `Border`, or a `Grid` with a `*` row - not `Auto`).
- The layout is arranged again only when the rows change between side by side and stacked (`SizeChanged` of the
  widgets panel compares `IsSideBySide`), and after setting changes (`ApplyWidgetSettings` in `OnViewVisible`).
- A widget whose content depends on its place is told by the dashboard (e.g. `LatencyWidgetView
  .SetNextToOtherWidget`: targets one below the other next to the network connection), not only by its own width (1/3 of a
  maximized window is wide); its own width only decides in its own row (`IsCompact` below 500 px).
- Rows: network connection + latency, speed test + WiFi, IP geolocation + DNS resolver (the 1/3 widgets have about
  the height of the 2/3 widget next to them with the default settings).
- Position settings per widget (`DashboardWidgetPosition`: `Dashboard_LatencyWidgetPosition` next to the network
  connection / own row below it, `Dashboard_WiFiWidgetPosition` next to the speed test / own row above it, also in a narrow window) instead
  of a free layout. Next to another widget = right (1/3), like the DNS resolver next to the IP geolocation.

**New widget**: settings (`Show`, opt-in `Check` if it contacts a third party, defaults in
`GlobalStaticConfiguration`) → view model + view (look above, `ScreenshotData` sample values) → `DashboardView` (content
control in a row, `ShowWidget`, min width + `ArrangeRow` if it shares a row, check or start / stop like the existing
widgets) → settings section → `Website/docs/application/dashboard.md` (widget section + `### <Name>
{#settings-<name>}` with explicit ids, the widget names repeat) → changelog → manual test.

