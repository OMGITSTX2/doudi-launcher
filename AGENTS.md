# Doudi Launcher - development guide

Doudi Launcher is a local WPF launcher for Windows games and their ports.

- Public repo: https://github.com/OMGITSTX2/doudi-launcher
- Private repo: https://github.com/OMGITSTX2/doudi-launcher-private

## Two builds, one code

- The private build uses the face photo icon and the official artwork. The private files
  are `src\Assets\DoudiIcon.private.png`, `src\Assets\DoudiIcon.private.ico` and
  `PHOTO-2023-12-21-20-57-03.jpg`. They are tracked in the private repo only.
- The public build must have no photo and nothing that belongs to a game company: no game
  picture, no logo, no game file. Its icon is the simple flat yellow smiley face from
  `tools\make-icon.ps1`, drawn by the script itself.
- The build takes `Assets\DoudiIcon.private.ico` when it exists, else
  `Assets\DoudiIcon.ico`. Build the public exe in the public folder, where the private
  files are not.
- Game pictures live in `data\artwork\`, which is not in git.
- The public repo starts from a fresh history. Do not push the old history of the private
  repo to it.
- The public repo has one `README.md`. It talks about games only: no ports, no PortWatch
  VI and no private build text. Keep it games-only when the app changes. In the private
  repo, `README.md` is the private README and `README.public.md` is copied to the public
  repo as `README.md`.

## Version numbers

- A big change adds **0.1** to the middle number and sets the last number to 0:
  1.1.2 -> 2.0.0 -> 2.1.0.
- A small change adds **0.0.1**: 2.0.0 -> 2.0.1 -> 2.0.2 ... 2.0.9.
- The last number never goes above 9. After 2.0.9 comes 2.0.9.1.
- Never add 0.1 to the middle number for a small change.
- A big change is big in scale: a lot is added, changed or removed.
- The private and public builds always have the same first three numbers. A change that
  touches only one build adds a fourth number to that build only. For example, a new
  public icon gives public 2.1.0.1 while private stays 2.1.0. A change to both builds
  moves both together.
- The version is `<Version>` in `src\DoudiLauncher.csproj` and shows under the app name in
  the sidebar. Bump it for every change.

Versions on branch `next`: `3.0.0` is the big library feature set, `3.1.0` adds
collections, search operators, drag-drop, tray game counts and more, `3.2.0` is a
check-and-fix build, `3.2.1` is the artwork layout fix, `3.3.0` finishes the remaining
UI checks, `3.3.1` simplifies the public smiley icon, `3.4.0` adds small motion details and
`4.0.0` adds the command palette, Library health, folder-size tools, random filters,
automatic daily backups, Ocean/Rose/Auto themes and many check-and-fix repairs. `4.0.1`
adds low-impact game mode. `4.0.2` adds UX polish from 10 design tips: labels above
inputs, teaching empty states with action buttons, disabled-button reasons, selected
states, progress bars, kept scroll position, separate destructive actions,
fix-focused error text and readable line length. `4.0.3` adds a second polish pass:
labels above filter controls, empty-state action buttons in Import, Library health and
Statistics, disabled Remove and random Pick another states, live Apply button
tooltips, running-game menu guards, and an Open app.log button in Settings. `4.0.4` adds
a clear search button, Esc clears the focused search, Add game fills the name from the
folder path, and Add game shows a disabled Clear picture state. `4.0.5` adds sort
control screen reader names, disabled Clear banner/Cover and action Edit/Remove states
in Game edit, line-length widths, and a wait cursor while Add game scans a folder.
`4.0.6` adds a sort direction state description and tooltip, clears Metadata results
when the source changes, sets the Edit game window title, and shortens Edit game
helper lines. `4.0.7` clears old Add port link errors when the link changes, and updates
health and import scan button tooltips while a scan runs. 4.0.0, 4.0.1, 4.0.2, 4.0.3,
4.0.4, 4.0.5, 4.0.6, 4.0.7, 4.0.8, 4.0.9 and 4.0.10 are merged into `master` and
released. Do not merge or release future branch work without maintainer approval.
Latest public release: 4.0.10. `4.0.8` adds save and preset disabled states. `4.0.9`
adds disabled states and tooltips for Metadata Search, Add port, and Emulators Save.
`4.0.10` fixes the main window startup position and size on high-DPI displays and
clamps saved positions inside the work area. `4.1.0` adds save game backups with
automatic save folder detection, two-way library sync, update checks, Continue playing,
bulk metadata fill, exit code crash reports, launch profiles, moved folder repair,
fullscreen search, and Play next with goals. The same release adds screenshot gallery
(F12), tray quick play, saved smart lists in the sidebar, backlog board view, notes
journal, disk cleanup advisor, sync conflict window, Steam local data import, bulk edit
for selected games, and the first-run setup guide.

## Maintainer release checklist

Run this after a big change, or after 10 small changes:

1. Build the private exe:

   ```
   cd "<launcher folder>"
   dotnet publish src\DoudiLauncher.csproj -c Release -r win-x64 --self-contained true ^
     -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true ^
     -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false ^
     -o "Doudi Launcher"
   ```

2. Check the window when the change is visual: start the exe and take a picture.
3. Update `README.md` and `README.public.md` in the private repo (and `README.md` in the
   public repo).
4. Commit and push to `master` of the private repo.
5. Update the public repo without the private files. The public repo has its own history
   and a `next` branch. In `Launcher-next`, fast-forward `master` to `next` and push both
   branches:

   ```
   git checkout master && git merge --ff-only next
   git push origin master next
   git checkout next
   ```

   Never add `*.private.*`, `PHOTO-*` or `README.public.md` to the public repo; its
   `README.md` is the games-only copy. Only when the public history must be rebuilt, copy
   the tracked files to an empty folder with
   `git archive HEAD | tar -x -C <empty folder> --exclude="*.private.*" --exclude="PHOTO-*"`,
   move `README.public.md` to `README.md`, run `git init`, commit, and `git push -f origin master`.

6. Build the public exe in that folder, so it gets the public icon, and make the release:

   ```
   dotnet publish src\DoudiLauncher.csproj -c Release -r win-x64 --self-contained true ^
     -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true ^
     -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false ^
     -o "Doudi Launcher"
   gh release create v2.0.1 "Doudi Launcher\DoudiLauncher.exe" --title "Doudi Launcher 2.0.1" --notes "what changed"
   ```

7. Share the release link and update the version note above.

## Rules of the app

- The launcher starts games and ports. Since 3.0.0 the player can edit game details,
  links, actions, scripts and emulator profiles in the app.
- A port reads the game path from its own settings file, never from the launcher.
- Adding a port: GitHub link (repo + PortWatch VI data) or a zip file. The files go into
  a folder in the game folder. An installed port can get its description updated instead.
- Adding a game: a folder and a name. The exe is not guessed and stays empty. The first
  Play opens a file browser in the game folder, and the player picks the exe there.
  Right-click the game and choose **Choose exe...** to change it later. A folder of games
  can be added in one step (`GameScanner.ScanFolder`); each game still gets its exe on its
  first Play.
- The app makes no game by itself. The list starts empty, and the app knows no game by
  name. Ports show only after a game folder is added. When a game is added, the ports
  already in that folder are found by `PortScanner.SeedFromRoot`; the exe of a port is
  never taken as the game exe.
- Play starts the selected game. While it runs, the Play button is red and says Stop.
  Stop closes the game and its child processes. When the game closes, the button goes
  back to Play. The same rule applies to a port's Launch button: it turns red and says
  Stop while the port runs, Stop closes the port, and the button goes back to Launch when
  it closes. Each port has its own state, so two ports can run at the same time. A game
  can set `hidePlay` to true in its game data. Then its banner has no Play button, and the
  game starts from its ports only.
- Port buttons: `Launch` starts the port exe, and `Launch launcher` opens the port's own
  launcher window. A port with both exes shows both buttons. A port with only the exe
  shows `Launch`. A port with only the launcher shows one button that says
  `Launch launcher`. `PortEntry.MainLabel` and `ShowLauncherButton` hold this.
- Port names: the card shows the port name only, not the platform tag. The folder
  `tequila-win64` is the port Tequila (`PortScanner.CleanName`). The folder on disk keeps
  its name. Port ids use the clean name too.
- Port detection: `PortScanner.Detect` finds the launcher (`launcher` in the name or a
  known name) and the port exe. A new port with no known exe name gets the exe with the
  port name, like `tequila.exe`. A helper like `tequila-mods.exe` is never the port exe.
- No online lookup of game exes: no free service gives that data. The exe is always picked
  by hand.
- Colours, buttons and text styles live in `src\Themes\DoudiTheme.xaml`.
- The window draws in software (`RenderMode.SoftwareOnly`), because a PC with a graphics
  driver problem showed a white window with hardware drawing.
- `data\` holds `games.json`, the settings, logs and artwork. It is not in git.
- Startup flags: `--fullscreen`, `--minimized`, `--game`, `--play`, `--view` and
  `--search`. `--view` changes only the current run; the saved default view stays.
  `settings.json` also stores `HideOnLaunch`. A picked exe in a new folder repairs a
  missing game folder (`GameEntry.ApplyPickedExe`).
- Search operators live in `Services\SearchQuery.cs`: quoted phrases, `-` exclusion and
  `field:value` (`genre:`, `tag:`, `collection:`, `source:`, `status:`, `year:`, `is:`).
  `Collections` is a list on each game, a filter and a preset field.
- `Needs attention` and `Running` are filter keys in `GameFiltering.FilterKeys`.
  `Window_Drop` accepts folders and exe, bat, cmd or lnk files.
- Built-in themes: Dark, Midnight, Light, Forest, Ocean, Rose and Auto. Auto follows
the Windows `AppsUseLightTheme` setting and resolves at apply time.

## Branch notes (`next`)

- Branch `next` builds on public release 2.1.4 and keeps every 2.1.4 feature. The 3.0.0
  feature set adds rich game details, Details/Grid/List views, search, filters, sorting,
  grouping and presets, play time and sessions, the game editor, links and actions,
  scripts, emulators, store import, metadata lookup, themes, the fullscreen controller
  view, tray icon, backup/restore/sync, statistics, the random picker, hotkeys, keyboard
  selection, saved window bounds and startup flags.
- `games.json` stays a JSON list. New game fields live in `Models\GameEntry.cs` and
  `Models\LibraryModels.cs`; old files without them still load.
- New state files are `settings.json`, `emulators.json`, `themes\`, `scripts\` and
  `backups\`. They stay local. The app ships no artwork, metadata, game lists or paths.
- Colour brushes in XAML use `DynamicResource`, never `StaticResource`, because the theme
  service replaces frozen application brushes at run time. Code-built controls read the
  current brushes with `FindResource` and are rebuilt by `RefreshUi` after a theme change.
- Metadata lookup runs only when the player presses Search or Apply. Steam Store needs no
  key; IGDB keys stay in `settings.json`. Store import only reads local files and the
  registry.
- Tests and UI checks run on a copy in a sandbox folder and never touch a real game
  library. Delete the sandbox and screenshots when the work is finished.
- 3.2.0 fixes the fullscreen top bar: `TopVersionText` now gets the version from
  `MainWindow.FormatVersion()`. Fullscreen controller input lives in
  `Services\ControllerInput.cs` (`ControllerFrame`, `Read`, `Reset`; D-pad and left stick,
  20000 dead zone, 350 ms repeat, A/B/Y); `FullscreenWindow` resets it when XInput reports
  no controller.
- `MetadataService.ParseSteamSearch`, `ParseSteamDetails` and `ParseIgdb` are public pure
  parsers for tests. `ApplyAsync` writes metadata and optional pictures.
- 3.2.1 moves everything off the game artwork. In Details view `Hero` is the banner image
  alone, with a `SectionCard` under it holding the title, status, description, favorite
  button and Edit/Metadata/Play buttons. Grid cards keep only the picture in the rounded
  clip; the RUNNING badge and favorite star sit in a row under the cover. Stars use
  `Segoe UI Symbol` so the glyphs show fully. Do not put overlays or badges back on
  artwork.
- 3.3.0 is a check-and-fix build with no behavior changes. It finishes checks for the
  remaining UI items: Ctrl+N, Ctrl+, and Ctrl+1/2/3 hotkeys; real folder and exe drops
  from File Explorer; tray tooltip running counts and reset; the exit prompt with a
  running game; and the Grid RUNNING badge beside the favorite star.
- 3.3.1 simplifies the public icon to a flat yellow circle with a thin outline, two round
  dot eyes and one simple smile, on a transparent background. `tools\make-icon.ps1`
  draws the same design at 512 px (window), 256 px (ICO) and 32 px (taskbar preview).
- 3.4.0 adds small motion details from UI interaction ideas: check boxes squash when
  toggled; `HoldConfirmWindow` makes Remove game, Remove port, Reset play time and Remove
  emulator a press-and-hold action that drains back when released early; the Play button
  leans toward the cursor; the Details/Grid/List switch uses a sliding blue pill; the
  favorite star fills like a liquid; `MetadataWindow` shows a shimmer skeleton while a
  search runs and fades it away to reveal the results; the Add port button becomes a
  progress bar; and game/port context menus grow from the pointer (`Services\Motion.cs`).
  The public README motion note stays games-only and does not mention ports.
- 4.0.0 adds `Services\CommandSearch.cs` and `CommandPaletteWindow` (Ctrl+K or the
  Commands sidebar button; games and commands; quick filters and hidden toggle; filters,
  views, health, random, shortcut, folder); `Services\LibraryHealthService.cs` and
  `LibraryHealthWindow` (missing folders/exes/images/emulators/ports, duplicate
  name/folder/exe/id, missing artwork/description, folder-size scan, copy report, row
  actions); `Services\FolderSizeService.cs` (safe iterative scan, skips reparse points
  and a top-level Launcher folder); `Services\ShortcutService.cs` (WScript.Shell `.lnk`);
  game menu Set status submenu, Calculate folder size, Create desktop shortcut and Copy
  folder/exe path (the custom `MenuItem` template in `DoudiTheme.xaml` now supports
  submenus with `PART_Popup`); random picker filters (avoid recent 7 days, favorites only,
  unplayed only, empty pool message); `BackupService.AutoBackupIfDue` (one zip a day in
  `data\backups\auto`, newest five kept) with the Settings checkbox and Open backups
  folder button; themes Ocean, Rose and Auto; details card recent sessions; GameFiltering
  Size on disk sort and file-aware Installed filter; exact `year:` matching; corrupt image
  fallback in GameArt; settings `.bak` recovery and `.broken` copy; atomic backup temp
  write; double-launch guard; hidden summary counts; port-exit refresh; Ctrl+R/E/N guards
  while typing; hold-dialog key repeat guard; tray icon dispose; scanner and port
  enumeration guards; unique Add game artwork names; and port `ResolvePath` traversal
  check plus file-aware `HasRuntime`/`HasGui`.
  - New files in public and private: `CommandPaletteWindow.xaml(.cs)`,
    `LibraryHealthWindow.xaml(.cs)`, `Services\CommandSearch.cs`,
    `Services\LibraryHealthService.cs`, `Services\FolderSizeService.cs`,
    `Services\ShortcutService.cs`. The public README stays games-only.
- 4.0.1 adds `Services\PerformanceService.cs` and the Settings option **Lower launcher
  activity while a game runs** (`AppSettings.GamePerformanceMode`, default true). While
  any game or port runs, the launcher sets its own process priority to BelowNormal
  (never the game's), trims its unused working set, and restores Normal priority when no
  game or port runs. The 1-second tick timer starts only while something runs, ticks
  every 5 seconds when the window is hidden/minimized/inactive, and skips hero and port
  status drawing when the window is not visible and active. Playtime still credits from
  `RunState.LastTickUtc`, so hidden ticks do not lose time. Startup artwork warm-up and
  the daily automatic backup wait 3 and 10 seconds; if a game or port starts first, they
  stay pending until all games close. `HideToTray` also trims memory when performance
  mode is on. Port logs are buffered (flush every 25 lines and on exit) with a lock.
  Never raise a game process priority above Normal.
- 4.0.2 UX polish adds labels above inputs in Settings, Metadata, Add game and the main
  window presets; teaching empty states with action buttons in the main window and
  command palette; disabled-reason tooltips with `ToolTipService.ShowOnDisabled` on
  Play, Add game, Apply, Add selected, Restore, port Launch, random and fullscreen
  buttons; selected states for game rows, Filters, view tabs and presets; progress bars
  for backup, restore, store import and folder-size scan; scroll keep in `RefreshUi`;
  danger-coloured separated uninstall/remove/restore/reset controls; and error text that
  states the fix.
- 4.0.3 adds filter-panel labels above controls and `AutomationProperties.Name` on filter,
  Settings, GameEdit and Emulators fields; empty states with action buttons in
  ImportGamesWindow, LibraryHealthWindow and StatisticsWindow; live `UpdateApplyState`
  tooltips in MetadataWindow; disabled `AnotherButton` in RandomGameWindow; disabled
  `RemoveButton` state in EmulatorsWindow; disabled Remove/Uninstall menu items while a
  game runs; tooltips for missing exe or image in FullscreenWindow; and Settings
  **Open app.log**.
- 4.0.4 adds a search clear button (`SearchClearButton`, `ClearSearch_Click`) and Esc in
  the focused search box; `AutoFillName` in `AddGameWindow` fills the name from the
  folder path until the user edits it; `ArtClearButton` is disabled until a picture is
  chosen with an explanatory tooltip.
- 4.0.5 adds sort ComboBox and direction button screen reader names; GameEditWindow
  disables Clear banner/Cover until a picture exists and disables action Edit/Remove
  until an action is selected, with tooltips; GameEdit header wraps at 680px and the
  Statistics activity hint at 620px; Add game uses a wait cursor while scanning a folder.
- 4.0.6 adds `UpdateSortDirState` so the sort arrow, tooltip and screen reader name show
  the current order; `ProviderBox_SelectionChanged` clears old Metadata results when the
  source changes; Edit game sets the window title to the game name and wraps helper
  lines at 620px.
- 4.0.7 adds `LinkBox_TextChanged` in AddPortWindow to clear old link errors, and updates
  Library health and Import scan button tooltips while scanning.
- 4.0.8 adds `UpdateSaveState` in GameEditWindow, `UpdatePresetButtons` in MainWindow, and
  Statistics subtitle line wrapping.
- 4.0.9 adds `UpdateSearchState` in MetadataWindow, `UpdateAddButtonState` in AddPortWindow,
  and `UpdateSaveState` in EmulatorsWindow with visible hints and tooltips.
- 4.0.10 scales screen bounds by DPI in MainWindow `ApplyWindowBounds`, centers the
  default size in the work area, and clamps old saved positions inside it.
- 4.0.10 screenshot check on 2560x1440 at 150% scaling: main window rect 230,51,2100,1290
  fits work area 2560x1392. Settings, Library health, Statistics, Command palette, Import
  installed games, Add game, Filters, Edit game, Metadata, Random empty toast and
  Fullscreen empty toast shown. Live Steam metadata search returned 10 results for Portal 2.
  No physical controller or UAC test.
- console harness run against 4.0.10: 140 passed, 0 failed.
- console harness run against 4.1.0: 264 passed, 0 failed (new checks cover screenshots,
  board columns, journal, bulk edit, store import, disk cleanup move, Steam local data,
  sync conflict choices, tray quick play, smart list counts, new windows and palette
  commands; the first 203 checks also cover save folder
  detection, save backup and restore, two-way merge, goal progress and Play next
  ranking, moved folder repair, update version compare, bulk metadata match, new model
  fields, palette commands, profile start, and loading every window with the real theme).

## Verification

Checked on a Windows test machine with sandbox copies:

- console harness run against 4.0.0: 121 passed, 0 failed (24 new checks cover palette
  commands/search, year and Installed filters, folder size, Library health, desktop
  shortcut, port path safety and themes).
- console harness run against 4.0.1: 134 passed, 0 failed (13 new checks cover game mode
  on/off, BelowNormal/Normal priority switching, tick intervals 0/1/5 seconds, default
  on, memory trim, and restoring priority).
- console harness run against 4.0.2: 140 passed, 0 failed (6 new checks cover port button
  tooltips for missing files, launcher, runtime and running state, and tooltip updates
  when the running state changes).
- console harness run against 4.0.3: 140 passed, 0 failed (4.0.3 changes are UI-only).
- console harness run against 4.0.4: 140 passed, 0 failed (4.0.4 changes are UI-only).
- console harness run against 4.0.5: 140 passed, 0 failed (4.0.5 changes are UI-only).
- console harness run against 4.0.6: 140 passed, 0 failed (4.0.6 changes are UI-only).
- console harness run against 4.0.7: 140 passed, 0 failed (4.0.7 changes are UI-only).
- console harness run against 4.0.8: 140 passed, 0 failed (4.0.8 changes are UI-only).
- console harness run against 4.0.9: 140 passed, 0 failed (4.0.9 changes are UI-only).
- 4.0.1 sandbox process check: a published public exe started a dummy game; while it
  ran the launcher priority was BelowNormal, working set was 79.9 MB, and CPU time did
  not grow over 5 seconds hidden (`0.812` to `0.812` seconds). After the game closed the
  priority returned to Normal with no performance log errors.
- 4.0.0 sandbox UI run: 54 checks passed (Ctrl+K and Commands palette, palette to
  Library health, health size scan saved, copy report, quick filter commands, details
  sessions, game menu status/copy/size, random filters, auto backup created, Ocean and
  Auto themes saved, version 4.0.0).
- single-file publish, start, main window, version number and software drawing.
- launch and stop of games and emulator games, automatic exit detection, play time and
  session saving.
- Details, Grid and List views; search; genre filter; filter presets; grouping.
- collections, quoted phrases, `-` exclusion, `field:value` and `is:` searches; missing
  exe status; Needs attention and Running filters; a console test covers controller input
  mapping, metadata parsing and apply, actions, installer files and the tray service.
- statistics cards and the 14-day activity chart.
- Hide the launcher when a game starts; partial `--game` names; `--play`, `--view` and
  `--search` flags; the Forest theme.
- saving settings while another program reads `settings.json` (the write retries).
- Add game dialog, game editor save, action dialog, emulator profiles and store import.
- live Steam Store metadata in the metadata window, IGDB without keys (Settings hint),
  web link click, custom program and inline script actions, pre-launch and post-exit
  scripts.
- fullscreen layout, fullscreen version label, closing with Esc and controller polling
  with no controller connected.
- Details banner and Grid cards: text, badges and buttons stay outside the artwork; the
  favorite star is fully visible in Details view and under the cover in Grid view, with
  the RUNNING badge under the cover while a game runs.
- motion details: the Details/Grid/List pill slides between tabs; Play leans toward the
  cursor; a checkbox squashes when toggled; the favorite star fills and drains; metadata
  search shows the shimmer skeleton and fades to the results; context menus open from the
  pointer; the Add port button fills as a progress bar and returns after a failed request;
  and the Remove game hold-to-confirm dialog stays open and drains after an early release,
  then removes the game after a full hold. Remove port, Reset play time and Remove emulator
  use the same `HoldConfirmWindow`.
- Dark, Midnight, Light, Forest, Ocean, Rose, Auto and custom JSON themes; live theme
  switching. 4.0.0 checks Ocean and Auto (Windows dark setting on the test PC).
- window size, position and maximized state saved between runs.
- backup zip, restore with safety copy, folder sync into a OneDrive folder (no real cloud
  upload was checked).
- tray creation, double-click to show the hidden window, all tray menu actions, the tray
  tooltip with running game counts, and the exit prompt with a running game.
- hotkeys Ctrl+F, Ctrl+R, Ctrl+E, Ctrl+N, Ctrl+1/2/3, Ctrl+, F5, F11 and Esc; keyboard
  selection in the current view.
- real mouse drops from File Explorer: a folder adds a game without an exe, and an exe
  fills the empty game exe.
- Start with Windows registry entry added, shown on reopen and removed when turned off.
- installer and uninstaller files start without admin; Install and Uninstall menu entries
  show when those files exist.

Not verified without extra hardware or accounts:

- a physical Xbox controller in fullscreen (controller mapping is covered by the console
  test, and fullscreen polling without a controller is checked).
- live IGDB results with real keys (the missing-key message is checked; live Steam Store
  results are checked).
- the UAC prompt for Run as administrator, admin launches, or Install and Uninstall from
  the menu (the non-admin installer and uninstaller files and the UAC-cancel check are
  covered by the console test).
- real cloud upload by the OneDrive app (copying the library into a OneDrive folder is
  checked).

Rechecked on 2026-12-16: no Xbox controller is connected (XInput slots 0-3 return 1167);
IGDB key fields and environment are empty; no UAC prompt was clicked.
