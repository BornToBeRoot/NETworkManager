# Conventions of the application

Patterns the application already follows. Use them as the baseline for consistency findings and for
proposed fixes. Each entry names a reference implementation. If the reviewed feature does it differently,
check whether the difference is intended before reporting it. If the reference itself has a weakness,
report that too.

## Contents

- View model basics
- Long-running actions (scan, lookup, capture)
- Refresh and modify (tools that change system state)
- Admin rights
- Data grids, selection and context menus
- Dialogs and confirmations
- Tooltips and status messages
- Layout
- Export and history
- Settings and profiles
- Navigation and run command
- HTTP requests and web services
- PowerShell and external processes
- Shared helpers (reuse before writing new code)
- Strings, docs and changelog

## View model basics

- View models derive from `ViewModelBase` (`PropertyChangedBase` + `CopyDataToClipboardCommand`).
  Properties use the `field` keyword with `if (value == field) return; field = value; OnPropertyChanged();`.
- Commands: `public ICommand XCommand => new RelayCommand(_ => { _ = XAction(); }, X_CanExecute);` with an
  `async Task XAction()`. `async void` only for event handlers.
- `CanExecute` must be cheap: WPF re-evaluates it on every input. Don't copy collections or call services there.
- `OnViewVisible()` / `OnViewHide()` are called by the main window when switching tools. Auto-refresh timers
  stop on hide and restart on visible (reference: `ConnectionsViewModel`, `ListenersViewModel`, `WiFiViewModel`).

## Long-running actions (scan, lookup, capture)

Reference: `PortScannerViewModel`, `IPScannerViewModel`.

- `IsRunning` / `IsCanceling` flags, a `CancellationTokenSource` per run (dispose the old one), a Start/Cancel
  button that switches its text and icon, and `Enter` starts the action (start button with
  `IsDefault="{Binding IsRunning, Converter={StaticResource BooleanReverseConverter}}"`); inputs are
  read-only while running.
- Results arrive via model events and are added on the UI thread. Many small `Dispatcher.Invoke` calls per
  result are a performance smell for large scans.
- Status/error text below the input (`StatusMessage` + `IsStatusMessageDisplayed`).
- Inputs are added to a history (`ListHelper.Modify`, limited by
  `GlobalStaticConfiguration.General_HistoryListEntries`). An editable `ComboBox` also selects a history entry that
  matches the typed text: extra values restored from the history (e.g. ports of a host) are only applied when the entry
  was picked from the list (click, or arrow keys + `Enter`; `ComboBoxPickHelper.OnItemPicked`), not on `SelectionChanged`
  alone. Reference: Ping Monitor (protocol + port), Port Scanner (ports) with `HostHistoryOptions`.
- Very large inputs (e.g. a `/16`) need a confirmation above a threshold and are refused above a limit, with a message,
  instead of freezing the application (reference: Ping Monitor, 256 / 4,096 hosts).
- Continuous actions (Ping Monitor, auto refresh, live widgets) run as async loops, not one blocked thread per item. A
  failing iteration (e.g. the adapter was disabled) is counted as a result and the loop goes on; data kept per item (e.g.
  the ping history) has a limit, otherwise it grows without end.

## Refresh and modify (tools that change system state)

Reference: `HostsFileEditorViewModel`, `FirewallViewModel`.

- `IsRefreshing` and `IsModifying` flags. Refresh is blocked while modifying and modify actions are blocked
  while refreshing (`Refresh_CanExecute` / `Modify..._CanExecute`).
- Flags are reset in `finally` so an exception can't leave the UI disabled.
- After a change the list is reloaded, also after an error, and the error is shown after the reload
  (the reload overwrites the status message). Reference: `FirewallViewModel.ModifyRulesAsync`.
- Batch actions check that all selected items still exist before changing anything; items that are already
  in the target state are not rewritten when that would change formatting (hosts file).
- Refresh status in the header: `RefreshStatusControl` (the refresh icon spins while refreshing, then `ReloadedAtX`),
  with `GlobalStaticConfiguration.ApplicationUIRefreshInterval` delay for manual refreshes.
- Initial load: the grid is replaced by a centered `ProgressRing` (`ProgressRingLarge`) with a `*Dots`
  text below it (`IsLoading`, only for the first load). Later refreshes (after an action, F5, a changed setting)
  keep the list visible and only show the status bar indicator. Reference: `WiFiView.xaml`, `FirewallView.xaml`.
- Empty list: an `EmptyStateMessage` (icon + text) in the grid row when the source collection is empty and the initial load is done
  (bind to the source collection's `Count`, not the filtered view, so an empty search result doesn't show it).
  Reference: `WiFiView.xaml` (`NoWiFiNetworksFound`), `FirewallView.xaml` (`NoFirewallRulesFoundMessage`).

## Admin rights

Reference: `HostsFileEditorView.xaml`, `FirewallView.xaml`, `NetworkInterfaceView.xaml`.

- Actions that need elevation are disabled via `CanExecute` (`ConfigurationManager.Current.IsAdmin`, or a
  feature-specific permission like `HasPermissionToConfigure`).
- Disabled actions get `wpfHelpers:PermissionToolTipHelper.Text` (the tool's `*AdminMessage`) and
  `PermissionToolTipHelper.HasPermission` — on buttons, context menu items and profile menu items.
- A notice at the bottom (`icons:AdminNotice`: one row with shield + the `*AdminMessage`, **Restart as
  Administrator** button on the right) is shown when not elevated.

## Data grids, selection and context menus

Reference: `HostsFileEditorView.xaml`, `FirewallView.xaml`.

- `controls:MultiSelectDataGrid` with `SelectedItem` → `SelectedResult` and `SelectedItemsList` → `SelectedResults`.
  `SelectedResults` is changed in place (no change notification): selection-dependent properties are raised
  in `OnContextMenuOpened()` called from the view's `ContextMenu_Opened`.
- Two context menus: `RowContextMenu` (one row) and `MultiRowContextMenu` (several rows), switched by a
  `DataTrigger` on `SelectedItems.Count`.
- A context menu is not part of the visual tree and doesn't inherit the `DataContext`: the menu gets
  `DataContext="{Binding Data, Source={StaticResource BindingProxy}}"` in XAML, with
  `<wpfHelpers:BindingProxy x:Key="BindingProxy" Data="{Binding}" />` in the view's own resources, declared before
  the menus. The bindings inside the menu are plain bindings (`{Binding EditEntryCommand}`). Don't set the
  `DataContext` in `ContextMenu_Opened` (until the menu is opened, its bindings fail and are logged as XAML binding
  errors). `Opened` is only for extra work, e.g. `OnContextMenuOpened()` or the custom commands of the IP Scanner.
- No bindings that have no element to resolve against: no `VisualBrush` / `BitmapImage` with a binding in a style
  setter or as a freezable resource. Bind the property of the element with a converter instead
  (`VisualToVisualBrushConverter`, `ApplicationNameToIconBrushConverter`, `Image Source="{Binding Uri}"`). A static
  `VisualBrush` (`Visual="{icons:Lucide Kind=...}"`) is fine. `MenuItem`s created outside a menu (e.g. extra
  items in an `x:Array`) are fine: the implicit `DefaultMenuItem` style sets the content alignment directly instead
  of the MahApps binding to the parent. New `MenuItem` styles are `BasedOn="{StaticResource DefaultMenuItem}"`.
- Order: Enable / Disable (only the applicable one) → Edit... → Copy as... → Delete → separator → Copy
  (submenu, `CopyMenuItem` style) → Export...
- Icons (16×16 `Rectangle`, `MahApps.Brushes.Gray3`, `VisualBrush` with `{icons:Lucide Kind=...}`): Enable
  `ToggleRight`, Disable `ToggleLeft`, Edit `Pencil`, Copy as `CopyPlus`, Delete `X`, Export `FileOutput`, Refresh
  `RefreshCw`, Add `Plus`.
- Edit and Copy as work on a single item; Enable/Disable/Delete work on the selection (`GetTargetEntries()`).
  Exception: the Hosts File Editor has a bulk edit for the comment of several entries.
- Shortcuts: `F5` refresh, `F2` edit, `Del` delete; double-click a row = edit.
- Lists that are replaced completely on refresh (e.g. 1000+ firewall rules) use
  `ObservableRangeCollection<T>.ReplaceAll(items)` (`NETworkManager.Utilities`): one `Reset` notification,
  so the filtered/sorted view is rebuilt only once. Don't wrap `Clear()`/`Add()` in
  `ICollectionView.DeferRefresh()` — the DataGrid accesses the view (selection / current item) while the
  items change, which throws "Cannot change or check the contents or Current position of CollectionView
  while Refresh is being deferred". Reference: `FirewallViewModel.Refresh`.
  Other users: `RunCommandViewModel.Suggestions`. Not yet used (same `Clear()` + `ForEach(Results.Add)` pattern on every
  refresh / auto refresh): `ConnectionsViewModel`, `ListenersViewModel`, `NeighborTableViewModel`,
  `HostsFileEditorViewModel` — report as a performance finding when reviewing them.
- Chevrons of expandable items (expanders, rows with details): right (›) when collapsed, down when expanded
  (`ExpanderAnimation` rotates by 90 degrees).
- List design (opt-in, `Style="{StaticResource ListDataGrid}"`, `Resources/Styles/ListDataGridStyles.xaml`; reference:
  `TracerouteView.xaml`): no grid lines, one line below a row and its details, headers in the normal weight, numbers
  right aligned (`ListDataGridNumberColumnHeader` / `ListDataGridNumberTextBlock`), a chevron column
  (`ListDataGridDetailsToggleButton`, `IsChecked` bound to the row view model; the details are always "visible", the root of
  the `RowDetailsTemplate` (`ListDataGridDetailsBorder`: rounded panel with a background, no frame) binds its `Visibility` - a binding of `DataGridRow.DetailsVisibility` isn't reliable)
  and the details as part of the row (`ListDataGridDetailsGrid`: sections with `ListDataGridDetailsSectionTextBlock`,
  `ListDataGridDetailsListView` / `ListDataGridDetailsRow` / `ListDataGridDetailsValueTextBox`, like the IP Scanner).
- Column widths: no star (`Width="*"`) columns in a `DataGrid` — with a visible star column WPF only lets a column
  grow by taking the width from the columns to its right, so columns can't be made wider than the window (#3557).
  Use `wpfHelpers:DataGridHelper.FillRemainingWidth="True"` on the grid: the last visible column (or the one marked with
  `wpfHelpers:DataGridHelper.IsFillColumn="True"`) fills the remaining width with a pixel width, every column can be
  resized freely and the grid scrolls horizontally. Give the fill column a `MinWidth`.
- Bindings on items that implement `INotifyPropertyChanged` (e.g. `IPScannerHostInfo`, view models via `BindingProxy`)
  use **plain paths** (`IsPingPending`, `PingInfo.Status`, `Data.ScanOptions.ResolveHostname`), not the typed form
  `(network:Type.Property)`. WPF registers a `PropertyChanged` listener with the property name the path parser stored;
  for a typed part that name stays `null` if the owner type can't be resolved early (templates, child bindings of a
  `MultiBinding`) → `ArgumentNullException` (`Parameter 'key'`) in `PropertyChangedEventManager.AddListener` as soon as
  the item is shown. The typed form is only safe on plain (non-notifying) items.
- Don't use a `Reset` for results that are *appended* while a scan runs (IP Scanner, Port Scanner, Traceroute): with a
  sorted view every `Reset` re-sorts the whole list and the grid loses its selection / scroll position. Those tools buffer
  results and flush them with a `DispatcherTimer` (reference: `IPScannerViewModel.FlushResultsBuffer`).

## Dialogs and confirmations

- Child windows: dialog view models get OK/Cancel actions, both set `childWindow.IsOpen = false` first (before awaited
  work). No own "dialog is open" flag: MahApps sets `IsAnyDialogOpen` of the window.
- The window a dialog is shown in: `Application.Current.MainWindow`, or `DialogHelper.GetActiveWindow()` for tools with
  tabs that can be dragged out.
- **Every** command that opens a dialog (also only a message) or runs behind one (scan, refresh, auto refresh, modify)
  checks `!DialogHelper.IsAnyDialogOpen()` in its `CanExecute`, no own copy. The dialog gets the focus a moment later:
  without the check, `F2` or a fast second click opens it again. Don't check in the method that shows the dialog
  (follow-up dialogs would be lost while the previous one fades out). Work awaited before the dialog needs its own flag
  (reference: `SettingsSettingsViewModel.ChangeLocation_CanExecute`). Code-behind uses the command with `CanExecute`.
- Store the selected item before a dialog is awaited, the selection can change (reference:
  `SettingsProfilesViewModel.DeleteProfileFileAction`).
- Add/edit/copy dialogs share one view model with `EditMode` (`Add`, `Edit`, `Copy`; profiles use
  `ProfileEditMode`). Copy appends `" - " + Strings.CopyNoun` to a name where names identify items.
- Deletes are confirmed with `DialogHelper.ShowConfirmationMessageAsync(..., ChildWindowIcon.Info, Strings.Delete)`.
  Single item: `"Delete <item>"` title + the item in the message. Multiple: `"Delete <items> ({0})"` title +
  `DialogHelper.FormatItemList(...)` (first 10, then `(+N more)`).
- Lists in dialog messages are bulleted: `DialogHelper.FormatItemList` prefixes each item with `- `. Single items
  in a list-like message (e.g. "The selected rule is permanently deleted:") get the bullet too, so single and
  multiple selection look the same. Reference: `FirewallViewModel.DeleteRules`, `HostsFileEditorViewModel`.
- Menu items and buttons that open a dialog end with `...` (`*Dots` strings).

## Tooltips and status messages

- Long tooltip text uses `WrapToolTip` (max. 400px, wrapping); help/warn/error icons use `HelpToolTip`,
  `WarnToolTip`, `ErrorToolTip` (`ToolTipStyles.xaml`, `RectangleStyles.xaml`).
- Status messages: `StatusMessageText` (`Text`, `Level` = `StatusLevel`: icon + color), shown via
  `IsStatusMessageDisplayed`; the view model sets `StatusMessageLevel` with every message (appended messages:
  `StatusLevel.MostSevere`). Never the accent color for messages. Long messages (more than `MaxLines`, default 5
  lines) show the first lines and a "Show x more" / "Show less" link (scrolls when expanded); reset when the
  message is cleared. Tools that append one line per host / server rely on it instead of their own limit.

## Layout

- Tool view: `Grid Margin="10"`, 10px spacer rows/columns. Header row: `HeaderTextBlock` left, refresh
  (`CleanButton` with `ReloadAnimationHelper.IsReloading`) and search (`SearchTextBox`, width 250) right.
- Header of a result with counters (IP Scanner, Port Scanner, WiFi, Ping Monitor): `icons:ResultHeaderPanel` with
  `ResultHeaderPanel.Slot` Title (`HeaderTextBlock` with `Margin="0"`, otherwise its bottom margin moves the
  counters below the middle of the title) / Summary (counters, `StatusDot` + gray text, `·` between) / Fill (`RefreshStatusControl`,
  trimmed first) / Tools. The counters are right of the title and move to a second line only if the header is too
  narrow - never trimmed. Counters that filter the list: `StatusFilterToggleButton` (Ping Monitor).
- Search box (`SearchTextBox`): filters while typing. Lists that can be large or slow to filter use a delay
  (`DispatcherTimer` with `GlobalStaticConfiguration.SearchDispatcherTimerTimeSpan`, reference: `FirewallViewModel`),
  short fixed lists filter on every key press. `Enter` only filters: `wpfHelpers:SearchTextBoxHelper.EnterCommand`
  (delayed search, e.g. `ApplySearchCommand` = stop the timer + `Refresh()`) or `SearchTextBoxHelper.HandleEnter="True"`
  (immediate search), so `Enter` never triggers the default button of the view / dialog / window. Exception: the
  profile panel search runs the selected profile on `Enter` (`ProfileExpanderPanel`).
- Bottom row: secondary actions left (e.g. Open hosts file, Windows Firewall settings), primary action right
  (e.g. Add entry...), `ImageWithTextButton`.
- Dialog: two-column grid (`1*`, 10, `2*`), 10px spacing between rows, OK (`HighlightedButton`, `IsDefault`)
  and Cancel (`IsCancel`) bottom right, focus on the first usable input
  (visible and enabled) in `ChildWindow_OnLoaded` with `FocusHelper.FocusAtEnd` (text box, editable combo box: cursor after
  pre-filled text).

## Export and history

- `ExportCommand` → `ExportChildWindow` with the supported file types (CSV/XML/JSON, sometimes TXT),
  "all" vs. "selected", last type/path stored in `<Tool>_ExportFileType` / `<Tool>_ExportFilePath`.
- Export logic in `ExportManager.<Tool>*.cs`.

## Settings and profiles

- Settings are properties `<Tool>_<Name>` in `SettingsInfo` with defaults in `GlobalStaticConfiguration`;
  renamed/removed settings are migrated in `SettingsManager`. Every setting shown in the UI must be used,
  and every behaviour-relevant constant that users might want to change should be considered as a setting.
- A tool that depends on a setting changed elsewhere (e.g. on its settings page) subscribes to
  `SettingsManager.Current.PropertyChanged`, marks the data as outdated and reloads it in `OnViewVisible()`
  (the settings are opened in place of the tool, so it is hidden while the setting changes). If a refresh or
  modification is running, reload once it has finished. Reference: `FirewallViewModel` (`Firewall_ShowAllRules`).
- Profile fields `<Tool>_*` in `ProfileInfo`; many can be overridden per group (`GroupInfo`), with fallback
  profile → group → settings. The same option should have the same label, default and validation in the
  settings page, the profile dialog and the group dialog.
- References to named entries of the settings (DNS servers, port profiles): the profile stores the ID and the values as
  fallback (`INamedReference`, `NamedReferenceInput`), so a renamed entry is still found and a shared profile file works
  without it (with a note). Open tabs that show the name should follow a rename. Default entries with an ID are added
  on the first start / in the upgrade step, never in the property initializer (new IDs on every start).
- Upgrade steps: `SettingsManager.UpgradeToLatest` runs on every update until the release; its blocks move into the
  dated `UpgradeTo_<version>` at release - a block left there re-adds e.g. deleted default entries on every update.
- Override sections in the profile / group dialog ("Override default settings"): a checkbox per option enables its input.
  A field that belongs to another one is indented (`Margin="24,0,0,0"`, `DisabledTextBlock`, reference: gateway server of
  Remote Desktop); a field that doesn't apply to the selected option is hidden (spacing as margin of the field, so no empty
  row is left), a field that applies but isn't enabled is disabled. The tool lists of both dialogs are sorted by the
  `ProfileName` / `GroupViewName` enum value.

## Navigation and run command

Reference: `NavigationManager`, `ApplicationRequest`, `IPScannerHostView.Open`, `RunCommandManager`.

- Results of a tool (rows, group headers) open in other tools with the shared **Open in** submenu:
  `<internalControls:OpenInMenuItem Source="<Tool>" Target="{Binding SelectedResult.OpenInTarget}" />`. The row only
  provides an `OpenInTarget` (IP address, hostname, AS number, port, Web Console URL; built in `NETworkManager.Models`,
  tested); `OpenInTarget` decides the tools (one list, the tool itself hidden) and the value each tool gets (entries
  without a value are disabled). No redirect commands per tool.
- Other "open in" actions (buttons, dashboard widgets) call `NavigationManager.Open(new ApplicationRequest(app) { Target = ... })`
  or a derived request with the tool's extra options (`PortScannerRequest.Ports`, `DNSLookupRequest`, `RDAPRequest`,
  `WakeOnLANRequest`, ...). Don't reference other view models or views directly.
- The main window switches to the tool and calls `IApplicationRequestHandler.Open(request)` on its view; host views
  turn it into `AddTab(target or profile, start: request.Start)`. `Start = false` only fills in the input (the user can
  adjust options first). A request for a hidden application shows an error.
- Every tool that accepts a target has a run command (`RunCommandManager.CreateCommands`: lowercase English command +
  aliases, translated syntax). The target is validated with the **same validator** as the tool's input field and the
  profile dialog (`ValidateTarget`); drift between these is a finding (see `.claude/reviews/run-command.md`).
- A new tool option that is useful from the keyboard can become a run command argument/type (and a property on a derived
  request); update the command table in `Website/docs/run-command.md` and `TargetApplications` (suggestions for a target
  without a command) when the accepted targets change.
- A request with `Start = true` must not start more than the user asked for: values filled in from the history or the
  last use (e.g. the last scanned ports) are only for a new, empty input, not for a target opened from another tool.
- Values passed to another tool come from the result (e.g. hostname from DNS/NetBIOS). Pass a value the other tool can
  actually use (e.g. the IP address when the name is not resolvable by the app's DNS client).

## HTTP requests and web services

Reference: `IPGeolocationService`, `DNSResolverService`, `SpeedTestService`, `NetworkConnectionWidgetViewModel`.

- Set a `Timeout` (the `HttpClient` default is 100 seconds; ip-api.com 10 s, speed test 15 s).
- Checks that must reflect the current network use a new connection per request (`ConnectionClose = true`): a
  kept-alive connection of the previous network (e.g. before a VPN connected) returns old answers.
- Show a translated message (no response within N seconds, the HTTP status code), never `Exception.Message` (English
  .NET text). An empty answer is an error, not an empty result. A failed optional request leaves its value empty and
  doesn't end the whole check.
- Rate limits: handle HTTP 429 with the time left reported by the service; don't depend on headers a proxy may remove;
  show when the service can be requested again.
- Validate the answer (success status code, expected format): a captive portal or proxy may answer with an HTML page or
  close the connection.
- Privacy: anything that sends the IP address to a third party or runs continuously is opt-in, with the service named in
  the help text.

## PowerShell and external processes

Reference: `Source/NETworkManager.Core/Models/Firewall/Firewall.cs`.

- PowerShell runs on a shared runspace guarded by a `SemaphoreSlim`; one script per action, also for batches
  (pass arrays instead of one call per item).
- Every value inserted into a script is escaped (`PowerShellHelper.EscapeSingleQuotes`, `ToPsArray`),
  including IDs and names read from the system — the app may run elevated.
- Errors from `ps.Streams.Error` are turned into an exception with the joined messages and shown to the user.
- Read result properties with `result.Properties["X"]?.Value?.ToString()`, never `as string`: values can be
  wrapped in a `PSObject`, then `as string` returns `null` and the value is silently lost.
- Cmdlet parameters like `-Name` / `-DisplayName` of the `*-NetFirewallRule` cmdlets accept wildcards. IDs and names
  not created by the application (e.g. Windows rules with `[x64]` in the name) must be matched exactly
  (e.g. `Get-NetFirewallRule | Where-Object Name -eq ...`), otherwise a different or no item is changed.
- Custom commands (`CustomCommandInfo`, `PlaceholderHelper`, e.g. IP Scanner `{{IPAddress}}` / `{{Hostname}}`) insert
  values into a process command line. Values received from the network (DNS PTR, NetBIOS name, SNMP, HTTP) are
  untrusted: with `cmd.exe /c ...` characters like `&` or `|` run other commands. Only insert values that match the
  expected format (IP address, hostname regex).

## Shared helpers (reuse before writing new code)

Duplicated code often re-implements one of these. A refactoring proposal should use them (or extend them) before it
adds a new helper. Check the class for the exact methods.

- Host and port input: `HostRangeHelper` (Models: `CreateListFromInput`, `GetHostCount`, `ResolveAsync` with `!`
  exclusions - IP Scanner, Port Scanner, Ping Monitor), `PortRangeHelper` (Utilities), `PingMonitorPortProfile` (Models:
  one port as `443/tcp`, parse, resolve a port profile, `Encode` / `Decode` of the reference), validators in
  `NETworkManager.Validators` (one per input format, used by tool, profile dialog and run command).
- Input drop-downs: `InputSuggestions` (history + profiles of the settings in one grouped list, `Tab` completion, e.g.
  `ForPortScannerPorts`, `ForPingMonitorPort`, `ForDNSLookupDNSServers`).
- History: `ListHelper.Modify` (the list), `HostHistoryOptions` (Utilities: `Set` / `Find` / `Prune` the values a host
  of the history was last used with; pruned in `SettingsManager.Save`), `ComboBoxPickHelper` (Utilities.WPF: an entry
  picked from the list, not typed text).
- Notifications: `NotificationManager` (`FormatChanges`: one notification for several changes, `(+N more)`) with
  `NotificationLine` (`JoinText`, `FormatHost`). Reference: Ping Monitor, IP Scanner, Port Scanner.
- Addresses and names: `IPAddressHelper` (compare / sort, private range, scope id), `MACAddressHelper` (format,
  compare), `DNSClientHelper` / `DNSClient` (resolve A / AAAA / PTR with the app's DNS settings), `RegexHelper`.
- Lists and texts: `PlaceholderHelper` (`{{Name}}` placeholders), `DateTimeHelper`,
  `ClipboardHelper`, `DialogHelper` (confirmations, `FormatItemList`).
- WPF: `BindingProxy`, `DataGridHelper`, `SearchTextBoxHelper`, `PermissionToolTipHelper` (Utilities.WPF),
  `ObservableRangeCollection` (Utilities), converters in `NETworkManager.Converters` (e.g. `PendingToStringConverter`),
  shared styles in `Source/NETworkManager/Resources/Styles/`.
- PowerShell: `PowerShellHelper.EscapeSingleQuotes`; arrays (`ToPsArray`) and the shared runspace are still private to
  `Firewall.cs` - a second user of them is a reason to move them to `PowerShellHelper`.

## Strings, docs and changelog

- User-visible text comes from `Strings.resx` (English only; other languages via Transifex), added in
  alphabetical order to `Strings.Designer.cs`. Reuse existing strings (`Enable`, `Delete`, `CopyAsDots`,
  `PlusXMore`, ...) before adding new ones.
- `Website/docs/application/<tool>.md` documents toolbar, context menu, keyboard shortcuts and every dialog
  field (Type / Default / Example). Changes get an entry in `Website/docs/changelog/next-release.md` with a
  PR or commit link: one short line per change, for users (what changed, not how), related changes merged.
