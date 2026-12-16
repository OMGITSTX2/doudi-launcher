# Doudi Launcher

A small local game launcher for the games on your PC. It keeps your library, starts your
games, and shows the pictures you choose for them.

Public repo: https://github.com/OMGITSTX2/doudi-launcher
Latest release: https://github.com/OMGITSTX2/doudi-launcher/releases/latest

Branch `next` holds the 3.0.0, 3.1.0, 3.2.0, 3.2.1 and 3.3.0 feature work. `master` stays at
2.1.4 until the branch is merged and released.

## What it does

- A library in the sidebar, with the version number under the app name. Search, filter,
  sort and group the list, and save filter presets. Filters also include **Running** and
  **Needs attention** (a missing exe, game image or folder).
- The search box reads words in the name, folder, exe, notes, description, lists,
  links and actions. Use quotes for a phrase (`"dark souls"`), a field (`genre:rpg`, `tag:co-op`, `collection:backlog`,
  `source:steam`, `status:completed`, `year:2013`), a state (`is:favorite`, `is:missing`,
  `is:running`, `is:unplayed`) and `-` before a term to exclude it.
- Three views: **Details** (large banner and game details), **Grid** (cover cards) and
  **List** (compact rows). All views use the same search and filters.
- **+ Add game** takes a game folder and a name. The exe is not guessed: the first time
  you press **Play**, the launcher opens a file browser in the game folder. Pick the exe
  there. You can also drop game folders or program files (`.exe`, `.bat`, `.cmd`,
  `.lnk`) on the main window. A dropped program file fills the exe of a game with
  that folder, or adds a new game at once.
- **Add every game in a folder** reads a folder of games and adds each game folder it
  finds. You pick each exe on its first **Play**.
- **Import installed games** finds games already installed by Steam, Epic Games, GOG,
  EA, Ubisoft Connect, Battle.net and Xbox on this PC. Only local files and registry
  entries are read. You choose which games to add.
- **Play** starts the selected game. While the game runs, the button turns red and says
  **Stop**. **Stop** closes the game and its children, and the button goes back to **Play**
  when the game closes by itself.
- **Edit** changes the name, folder, exe, arguments, working folder, launch URL, banner
  and cover, description, notes, genres, developers, publishers, platforms, series, tags,
  categories, collections, features, regions, age ratings, release date, version, source,
  completion status, scores (0-100), links and play history. **Collections** are your own
  lists, for example Backlog or Co-op. Filter by them in the Filters panel or search
  `collection:backlog`. **Run as administrator**, **Hide the banner Play button**,
  **Favorite** and **Hidden** are check boxes there too.
- **Metadata** looks up a game on the Steam Store (no key needed) or IGDB (add your own
  client id and secret in Settings). Press **Apply** to copy the description, genres,
  people, dates, scores and links into the game, and optionally download its cover and
  banner into your own `data\artwork` folder. The app ships no metadata and no pictures.
- **Actions** per game: extra programs, links or scripts, shown in the right-click menu.
  A game can also run a PowerShell script before launch and after exit. Placeholders:
  `{GamePath}`, `{GameFolder}`, `{ImagePath}`, `{Name}`.
- **Emulators**: 14 built-in profiles (RetroArch, Dolphin, PCSX2, RPCS3, DuckStation,
  PPSSPP, Cemu, Ryujinx, yuzu, xemu, Xenia, MAME, DOSBox, ScummVM). Set the exe path,
  arguments and platforms, add your own profiles, and pick one for a game in **Edit**.
- **Installer** and **Uninstaller** paths are optional per game and appear in the
  right-click menu when the file exists.
- **Favorites**, **Hidden** games, completion status, personal scores, critic and
  community scores, personal notes, web links and play sessions are saved in
  `games.json`.
- **Play time** is counted while a game runs and saved every 25 seconds and on exit.
  **Statistics** shows totals, most played games, recent activity, a 14-day activity
  chart, longest and average session, completion statuses, sources and genres.
- **Pick a random game** chooses from the games in the current view. **Fullscreen** gives
  a TV-style view with the keyboard or an Xbox controller (arrows / D-pad, A / Enter to
  play, Y / F for favorite, B / Esc to close).
- **Settings** has themes (**Dark**, **Midnight**, **Light**, **Forest**, plus your own
  JSON themes in `data\themes`), default view, grouping, hidden games, tray behavior,
  hide the launcher when a game starts, start with Windows, start fullscreen or minimized,
  exit confirmation, metadata keys, and backup, restore and folder sync.
- **Back up library...** writes a zip with games, settings, emulators, themes, scripts
  and artwork. **Restore backup...** puts a backup back and keeps a safety zip of the
  current library first. **Sync** copies the library files to a folder you pick, for
  example a cloud drive folder.
- The notification area icon can open the window, pick a random game, open fullscreen,
  open Settings or exit. **Close to the notification area** and **Minimize to the
  notification area** are options in Settings.
- Hotkeys: **Ctrl+F** search, **Ctrl+R** random game, **Ctrl+E** edit game, **Ctrl+N** add
  game, **Ctrl+1/2/3** switch view, **Ctrl+,** settings, **F11** fullscreen, **F5** reload
  the library from disk, **Esc** closes the filter panel. **Up/Down**, **Page Up/Down**,
  **Home** and **End** select a game in the current view; **Enter** starts the selected
  game when no button, text box or menu has focus.
- Startup flags: `--fullscreen`, `--minimized`, `--game "<name or id>"`, `--play`,
  `--view <details|grid|list>`, `--search "<text>"`. For example:
  `DoudiLauncher.exe --game "Hades" --play --minimized`. `--game` matches an id, an exact
  name, or part of a name.

## First run

1. Put `DoudiLauncher.exe` in its own folder, for example `<Games>\Doudi Launcher`.
2. Start it. Click **+ Add game**, pick the game folder, check the name, then **Add game**.
   You can also drop a game folder or an exe file on the window.
3. Press **Play** to start the game. The first time, pick the exe in the game folder.
4. For a folder full of games, click **Add every game in a folder** instead. To find
   store games, click **Import installed games**.

The launcher makes no game by itself. The list starts empty and it knows no game by name.
You add each game folder yourself. Nothing about your PC ships with the app: no game list,
no paths, no pictures.

## How the exe is found

The launcher does not guess the exe. The first time you press **Play** for a game, it opens
the file browser in the game folder. Pick the exe there and the launcher starts it. To
change the exe later, right-click the game and choose **Choose exe...**, or use **Edit**.
You can also drop an exe file on the main window to set it at once.

**Add every game in a folder** still finds game folders by exe names, but it does not choose
an exe for you. **Import installed games** uses the exe or store launch link that the store
already records on this PC. There is no online lookup of game exes, and store imports only
appear when you press **Import installed games**.

## Pictures, metadata and the law

- The app ships **no** game pictures, no game files, no metadata and no logos. The icon is
  drawn by `tools/make-icon.ps1`: a simple smiley face, drawn by the app's own script.
- A picture you pick or download stays on your PC, in `data\artwork\`. It is not uploaded
  anywhere.
- **Metadata** only contacts the service you pick (Steam Store or IGDB) when you press
  **Search** or **Apply**. The results and pictures are saved to your own data folder.
- Game names, pictures and metadata belong to their owners. This app is not made by, or
  connected to, any game company or store. It only starts files that are already on your
  PC.
- The code is under the MIT license (see `LICENSE`).

## Folders

```
Launcher
  build.cmd              build the exe into "Doudi Launcher"
  data\                  local state (not in git)
  Doudi Launcher\        the finished exe (not in git)
  src\                   the project
    Assets\              the public icon
    Models\              game, library and settings models
    Services\            paths, store, scanners, launch, art, themes, metadata, backup, search
    Themes\              DoudiTheme.xaml
    MainWindow.xaml(.cs) the main window
    GameEditWindow       edit game details, links, actions, scripts
    MetadataWindow       look up game information and pictures
    EmulatorsWindow      emulator profiles
    ImportGamesWindow    import installed store games
    SettingsWindow       options, backup, restore, sync
    StatisticsWindow     library statistics
    RandomGameWindow     random game picker
    FullscreenWindow     fullscreen library for keyboard and controller
    ActionEditWindow     edit one custom action
    AddGameWindow        add a game, or a folder of games
  tools\make-icon.ps1    draws the icon
```

State files in `Launcher\data\`:

- `games.json` – the games, always a JSON list. You can edit it by hand.
- `settings.json` – theme, view, sort, filters presets, window size and position, tray and
  startup options, sync folder and optional IGDB keys.
- `emulators.json` – emulator profiles. Built-in profiles are written when you save the
  Emulators window.
- `artwork\<game id>\*` – pictures of a game.
- `themes\<name>.json` – your own colour themes.
- `scripts\` – a place for your scripts.
- `backups\` – manual backups and the safety copy made before a restore.
- `logs\` – log files written by things the launcher starts.
- `app.log` – start-up lines, and any error.

A custom theme is a JSON file in `data\themes`:

```json
{
  "Base": "Dark",
  "Colors": {
    "Accent.Hero": "#FF7A45",
    "Surface.Window": "#140F0D",
    "Surface.Sidebar": "#1B1310"
  }
}
```

`Base` can be `Dark`, `Midnight`, `Light` or `Forest`. Any colour key from `DoudiTheme.xaml`
can be overridden. Optional `HeroScrim` takes five colour stops.

## What is new in 3.0.0

The 3.0.0 feature work keeps every 2.1.4 feature and adds the library features above:
rich game details, Details/Grid/List views, search, filters, sorting, grouping and
presets, play time and sessions, game editor, links and actions, scripts, emulators,
store import, metadata lookup, themes, fullscreen controller view, tray icon,
backup/restore/sync, statistics, random picker, hotkeys, keyboard selection, saved
window bounds and startup flags.

## What is new in 3.1.0

3.1.0 builds on 3.0.0 and adds: collections, search operators, phrases and exclusions,
**Needs attention** and **Running** filters, missing file status, drop exe and program
files on the window, **Hide the launcher when a game starts**, the startup flags
`--play`, `--view` and `--search`, the hotkeys Ctrl+N, Ctrl+1/2/3 and Ctrl+, (comma),
an activity chart and session statistics, the **Forest** theme and running game counts
in the tray tooltip.

## What is new in 3.2.0

3.2.0 is a check-and-fix build on top of 3.1.0. It fixes the fullscreen top bar so the
version number shows next to the app name. Controller input now lives in
`Services\ControllerInput.cs` (D-pad and left stick, repeat delay, dead zone, A/B/Y and a
reset when the controller goes away), and the Steam Store and IGDB parsers are named
methods in `MetadataService`. The console test checks these parts without a controller or
a network. No library or settings format changes.

## What is new in 3.2.1

3.2.1 keeps the game artwork clean. In Details view, the banner picture now stands
alone, and the game title, status, description, favorite star and action buttons sit in
a card under it. In Grid view, the RUNNING badge and the favorite star sit under the
cover, so the rounded corner no longer clips the star.

## What is new in 3.3.0

3.3.0 is a check-and-fix build on top of 3.2.1. It finishes the UI checks that were still
open: the Ctrl+N, Ctrl+, and Ctrl+1/2/3 hotkeys by key press; real mouse drops of a folder
and an exe from File Explorer on the window; the tray tooltip with running game counts;
the exit prompt with a running game; and the Grid RUNNING badge under the cover. No new
features or file format changes.

## Build

Needs the .NET 8 SDK. Run `build.cmd`, or:

```
dotnet publish src/DoudiLauncher.csproj -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true ^
  -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false ^
  -o "Doudi Launcher"
```

The result is one file, `Doudi Launcher\DoudiLauncher.exe`, about 66 MB. It runs on a PC
without .NET because the runtime is inside the exe.

The window draws in software, so it paints on PCs whose graphics driver shows a white
window.

## Releases

The version number is `<Version>` in `src\DoudiLauncher.csproj`. It shows under the app name
in the sidebar.

The exe is published as a GitHub release after a big change, and after 10 small changes at
the latest.

- Big change: add 0.1 to the middle number, and set the last number to 0. 1.1.2 -> 2.0.0.
- Small change: add 0.0.1. 2.0.0 -> 2.0.1, up to 2.0.9.
- The last number stops at 9. After 2.0.9 comes 2.0.9.1.
- The first three numbers are the app. A change that touches one build only adds a fourth
  number to that build: 2.1.3.1.

For this `next` branch the user set `3.0.0` for the first big library feature set,
`3.1.0` for the additions after it, `3.2.0` for the check-and-fix build, `3.2.1` for
the artwork layout fix and `3.3.0` for the remaining check-and-fix work.

Released so far: 2.1.4. Branch `next` carries the 3.0.0, 3.1.0, 3.2.0, 3.2.1 and 3.3.0 work. The
rules are in `AGENTS.md`.

## Status

Checked on this PC with the build of this branch:

- single-file publish, start, the main window, version number and software drawing.
- launch and stop of games and emulator games, automatic exit detection, play time and
  session saving.
- Details, Grid and List views; search; genre filter; filter presets; grouping controls.
- collections in the game editor, collection filter and `collection:` search; quoted
  phrases, `-` exclusion, `field:value` and `is:` searches; missing exe file status;
  Needs attention and Running filters (window checks and a 97-case console test that also
  covers controller input mapping, metadata parsing and apply, actions, installer files
  and the tray service).
- the statistics cards for launches, longest session and average session, and the 14-day
  activity chart.
- Hide the launcher when a game starts, partial `--game` names, the `--play`, `--view`
  and `--search` startup flags (`--view` changes only that run; the saved default view
  does not change), and the Forest theme.
- saving settings while another program reads `settings.json` (the write retries).
- Add game dialog (folder and name saved, exe left empty, date added set), game editor
  save and action dialog.
- live Steam Store metadata in the metadata window: a search for Portal returned results,
  and Apply saved the name (Portal 2), description, genres, release date, website link,
  cover and banner; a name with no results shows the empty result message. The IGDB
  check without keys shows the Settings hint.
- import of installed store games (the scanner found installed entries on this PC and the picker added them to a sandbox copy).
- statistics, random picker, fullscreen layout, the fullscreen version label, controller
  polling with no controller connected, and closing with Esc.
- Details banner and Grid cards: all text, badges and buttons stay outside the artwork;
  the favorite star is fully visible in Details view and under the cover in Grid view.
- Dark, Midnight and Light themes, live theme switching, and a custom JSON theme.
- window size, position and maximized state saved between runs.
- backup zip, restore with safety copy, and folder sync (auto sync copied games.json,
  settings.json and last-sync.txt to a OneDrive folder, then updated games.json after a
  library change).
- tray creation in the notification area, tray double-click to show the hidden window, and
  the tray menu actions Open, Pick a random game, Fullscreen, Settings and Exit by hand.
- the `--game`, `--minimized` and `--fullscreen` startup flags, and the hotkeys Ctrl+F,
  Ctrl+R, Ctrl+E, F5, F11 and Esc (filter panel and dialogs open and close).
- Up/Down, Page Up/Down, Home and End selection in the current view (checked with the
  editor dialog to read the selected game).
- pre-launch and post-exit scripts, checked with `DOUDI_GAME_NAME` and `DOUDI_GAME_ID`.
- web link clicked in the game details (opened the test URL in the default browser; the
  test tab was closed again), and program and inline script custom actions from the game
  menu (both wrote their markers and got their arguments and `DOUDI_GAME_*` variables).
- installer and uninstaller files start without admin in the console test; the Install
  and Uninstall menu entries show for a game with those files.
- "Start with Windows" in Settings: the check box added the HKCU Run entry for the exe,
  showed it when reopened, and removed it when turned off.
- the hotkeys Ctrl+N (Add game dialog) and Ctrl+, (Settings dialog), and Ctrl+1/2/3 by key
  press (the saved view changed to Grid, List and Details).
- real mouse drops from File Explorer on the main window: a dropped folder added a new game
  with that folder and no exe; a dropped exe in the folder of a game without an exe set its
  exe path.
- the tray tooltip while a game runs: it showed `Doudi Launcher - 1 game running` and went
  back to `Doudi Launcher` after the game stopped.
- the exit prompt with a running game: it showed the warning text with Yes and No; No kept
  the launcher and game open; Yes closed the launcher and the game kept running.
- Grid view while a game runs: the RUNNING badge and favorite star showed under the cover
  without covering the artwork.

Not checked yet:

- an Xbox controller in fullscreen on real hardware (no controller is on this PC; the
  mapping was checked in the console test and fullscreen polling with no controller was
  checked in the window).
- live IGDB results and IGDB with real keys (this PC has no IGDB keys; the missing-key
  message was checked). Live Steam Store results were checked.
- the UAC prompt for Run as administrator, admin launches and Install or Uninstall chosen
  from the menu (this PC has UAC and the session is not elevated; the non-admin installer
  and uninstaller files and the UAC-cancel check were checked in the console test).
- cloud upload by the OneDrive app itself (the OneDrive app was not running; copying the
  library into a OneDrive folder was checked).
