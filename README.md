# Doudi Launcher

Doudi Launcher is a small, local game launcher for Windows. It keeps your games in one
library, starts them with one click, and shows the banner, cover and details you choose
for each game.

- Public repo: https://github.com/OMGITSTX2/doudi-launcher
- Website: https://omgitstx2.github.io/doudi-launcher/
- Latest release: https://github.com/OMGITSTX2/doudi-launcher/releases/latest

## Features

### Library and search

- **Four views:** **Details** (large banner and game details), **Grid** (cover cards),
  **List** (compact rows) and **Board** (Now, Next, Later and Done columns; drag cards
  between columns or use the game menu). All views use the same search and filters.
- **Library sidebar:** search, filters, sorting, grouping and saved filter presets.
  Saved presets also show as **smart lists** in the sidebar with a live game count;
  click one to apply its filters, or right-click to remove it.
  Filters include **Running**, **Installed** (the game folder exists on this PC) and
  **Needs attention** (a missing exe, game image or folder). You can also sort by
  **Size on disk**.
- **Search:** reads words in the name, folder, exe, notes, description, lists, links and
  actions. Use quotes for a phrase (`"dark souls"`), `-` before a term to exclude it,
  and fields such as `genre:rpg`, `tag:co-op`, `collection:backlog`, `source:steam`,
  `status:completed` or `year:2013` (the release year must match exactly). States are
  `is:favorite`, `is:missing`, `is:running` and `is:unplayed`. The search box has a
  clear button, and **Esc** clears the text.
- **Command palette:** press **Ctrl+K** or click **Commands** in the sidebar. Type a
  game name to play or select it, or type a command to add or import games, open
  Library health, statistics, random game or fullscreen, change the view or quick
  filter, toggle hidden games, make a desktop shortcut, open the game folder, reload
  the library or open Settings. **Enter** plays or runs, **Shift+Enter** selects a game
  only, and **Esc** closes.
- **Library health:** click **Library health** in the sidebar to find missing game
  folders, exes, images and emulator profiles, duplicate names, folders, exes and ids,
  and games without artwork or a description. Buttons on each row can open the folder
  or pick the exe; **Edit** opens the game editor and **Show** selects the game. **Scan
  folder sizes** measures every game folder and saves the sizes. **Copy report** copies
  a text list of all issues.

### Add and play games

- **+ Add game:** pick a game folder and enter a name. The name fills from the folder
  path. The exe is not guessed: the first time you press **Play**, the launcher opens a
  file browser in the game folder. Pick the exe there.
- **Add from catalog:** search the Steam Store or IGDB and add a game straight from
  the online catalog. The game joins your list as **Plan to Play**, with its cover,
  banner and details, and has no folder or exe, so you can track games on any system.
  Open it from **+ Add from catalog** in the sidebar.
- **Add every game in a folder:** scan a folder of games and add each game folder it
  finds. You pick each exe on its first **Play**.
- **Import installed games:** finds games installed by Steam, Epic Games, GOG, EA,
  Ubisoft Connect, Battle.net and Xbox from local files and registry entries. You
  choose which games to add.
- **Drag and drop:** drop game folders or program files (`.exe`, `.bat`, `.cmd`, `.lnk`)
  on the main window. A dropped program file fills the exe of a game in that folder that
  has no exe, or adds a new game at once.
- **Continue playing:** when you have played more than one game, a small row at the top
  of Details view shows the games you played recently that are not completed or
  abandoned, each with a **Play** button.
- **Launch profiles:** give a game named start settings, for example **Windowed 1080p**
  or **Modded** (arguments, working folder and admin flag). Pick the active profile next
  to **Play**, in the game menu under **Play with profile**, or edit them in **Edit**.
- **Play and Stop:** **Play** starts the selected game. While it runs, the button turns
  red and says **Stop**. **Stop** closes the game and its child processes. The button
  goes back to **Play** when the game closes by itself. A game that is already starting
  cannot start a second time at the same moment. Play time counts from launch until the
  game closes, in any way: closed by the user, crashed, stopped here, or closed from Task
  Manager. If the launcher closes, restarts or stops while a game runs, the timing
  continues from the running game on the next start. A store link that starts a game
  through another program is watched in the game folder for a short time; if no process
  is found, the session runs until you press **Stop**.
- **Exit report:** each session saves its exit code. If a game closes with an error, a
  small notice offers **Play again** and **Open app.log**, and the game shows a crash
  count in its details.
- **While a game runs:** the launcher runs at below normal priority, frees unused
  memory, and slows or stops its own drawing and background work. Its status timer runs
  only while a game runs, at 5 seconds when the window is hidden, minimized or behind
  the game. Artwork warm-up and the daily backup wait until no game runs. You can turn
  this off with **Lower launcher activity while a game runs** in Settings (on by
  default).

### Details, metadata and extras

- **Edit:** change the name, folder, exe, arguments, working folder, launch URL, banner,
  cover, description, notes, genres, developers, publishers, platforms, series, tags,
  categories, collections, features, regions, age ratings, release date, version,
  source, completion status, scores (0-100), links and play history. **Collections**
  are your own lists, for example Backlog or Co-op. There are also check boxes for
  **Run as administrator**, **Hide the banner Play button**, **Favorite** and **Hidden**.
- **Metadata:** looks up a game on the Steam Store (no key needed) or IGDB (add your own
  client id and secret in Settings). Press **Apply** to copy the description, genres,
  people, dates, scores and links into the game, and optionally download its cover and
  banner into your own `data\artwork` folder. The app ships no metadata and no pictures.
  Search waits for a game name, and old results clear when you change the source.
- **Fill missing metadata:** look up many games in one queue with progress and **Stop**.
  It can keep existing fields and fill only what is empty. Open it from Library health
  or the command palette.
- **Save backups:** the launcher finds each game's save folder automatically (Saved
  Games, My Games, Documents, AppData, Steam Cloud userdata and a Saves folder inside
  the game folder). If it finds none, pick the folder by hand in **Edit** or in the game
  menu. Saves are zipped to `data\saves\<game id>` when the game closes (newest five are
  kept), and the game menu has **Back up saves now**, **Restore saves**, **Choose save
  folder...** and **Open save folder**.
- **Screenshot gallery:** press **F12** (also works while a game runs) or use **Capture
  screenshot** in the game menu. Pictures are saved to `data\screenshots\<game id>` and
  show as thumbnails in Details; click one to open it or right-click to delete it.
- **Journal:** keep dated notes for each game from **Journal...** in the game menu. Notes
  can be marked as spoilers and searched.
- **Play next and goals:** set a finish date or a weekly play goal in **Edit**. **Play
  next** (in the command palette) ranks open games from favorites, play history and
  goals, and Statistics shows a **Goals** card with progress. A game opened from
  fullscreen brings fullscreen back when it closes.
- **Actions and scripts:** add extra programs, links or scripts to a game's right-click
  menu. A game can also run a PowerShell script before launch and after exit.
  Placeholders: `{GamePath}`, `{GameFolder}`, `{ImagePath}`, `{Name}`.
- **Installer and Uninstaller:** optional paths per game. They appear in the right-click
  menu when the file exists.
- **Emulators:** 14 built-in profiles (RetroArch, Dolphin, PCSX2, RPCS3, DuckStation,
  PPSSPP, Cemu, Ryujinx, yuzu, xemu, Xenia, MAME, DOSBox, ScummVM). Set the exe path,
  arguments and platforms, add your own profiles, and pick one for a game in **Edit**.
- **Play time and statistics:** play time is counted while a game runs and saved every
  25 seconds and on exit. **Statistics** shows totals, most played games, recent
  activity, a 14-day activity chart, longest and average session, completion statuses,
  sources and genres. Details view also lists recent saved sessions for the selected
  game.
- **Random game and fullscreen:** **Random game** picks from the games in the current
  view. Filters in the window can avoid games played in the last 7 days, show
  **Favorites only** or **Unplayed only**; the window says when no game matches and
  disables Play. **Fullscreen** gives a TV-style view controlled by the keyboard or an
  Xbox controller (arrows / D-pad move, A / Enter plays, Y / F sets favorite, B / Esc
  closes). Type in the search box (or press **/**) to filter by name, genre, tag or
  source.
- **Game menu extras:** right-click a game to set its **completion status** from a
  submenu, **Calculate folder size**, **Create desktop shortcut** (a Windows `.lnk` on
  your desktop), or **Copy** the folder path or exe path.

### Settings, backups and shortcuts

- **Settings:** themes (**Dark**, **Midnight**, **Light**, **Forest**, **Ocean**,
  **Rose**, and **Auto**, which follows the Windows light or dark setting), plus custom
  JSON themes in `data\themes`. Settings also holds the default view, grouping, hidden
  games, tray behavior, hide the launcher when a game starts, lower launcher activity
  while a game runs, start with Windows, start fullscreen or minimized, exit
  confirmation, metadata keys, and backup, restore and folder sync.
- **Backup and restore:** **Back up library...** writes a zip with games, settings,
  emulators, themes, scripts and artwork. **Restore backup...** puts a backup back and
  keeps a safety zip of the current library first. With **Make one automatic backup a
  day** on (the default), the launcher writes a backup to `data\backups\auto` once a
  day and keeps the newest five. **Open backups folder** opens that folder in File
  Explorer. Backups are written to a temporary file first, so a stopped backup does
  not leave a broken zip.
- **Two-way sync:** sync a folder you pick, for example a cloud drive folder. Games are
  merged one by one: the newer edit wins, new games from both sides are kept, and equal
  times with different data are shown side by side in a conflict window: pick the local
  copy or the folder copy for each game, or cancel the sync. Artwork,
  themes, scripts, settings and emulators are merged too. Use **Two-way sync now** in
  Settings or **Sync library now** in the command palette.
- **Cloud sync:** sign in with one account in Settings, then the library syncs with the
  cloud by itself (Firebase Authentication and Cloud Firestore). A game added or changed
  on a phone shows up here, and changes here show up on the phones. No files to export or
  import. Sync runs a few seconds after every save, every 5 minutes, at start, and from
  **Cloud sync now** in Settings or the command palette. The newer edit wins per game;
  journal notes and play sessions of both copies are kept; a delete removes the game on
  all devices. Setup steps for the free cloud project are in `docs\CLOUD-SYNC.md`.
- **Disk cleanup:** **Disk cleanup** (in the command palette) lists games not played
  for months, with folder size, and can move a game folder to another drive and update
  its paths.
- **Steam local data import:** **Import Steam local data** (in the command palette) reads
  play time, last played, achievements and library artwork from the local Steam files on
  this PC. No Steam account or network is used.
- **Bulk edit:** hold **Ctrl** and click games in Grid, List or Board (or use **Select for
  bulk edit** in the game menu), then click **Bulk edit...** to change status, favorite,
  genres, tags and collections for all selected games at once, with optional save
  backups.
- **First-run setup:** a new install opens a short guide that sets the theme and can
  import installed store games. Open it again with **first-run** in the command palette.
- **Updates:** the sidebar shows a small button when a newer public release exists.
  Settings and the command palette have **Check for updates**: it shows the release
  notes and can download the new exe into your Downloads folder.
- **Moved game folders:** **Find moved game folders** (in Library health or the command
  palette) scans another drive or a USB disk for games that need attention, matches them
  by folder or game name, and repairs their folder and exe after you confirm.
- **Notification area icon:** a **Quick play** section lists your recent games to start
  without opening the window. The menu can also open the window, pick a random game, open fullscreen, open
  Settings or exit. **Close to the notification area** and **Minimize to the
  notification area** are options in Settings.
- **Hotkeys:** **Ctrl+K** command palette, **Ctrl+F** search, **Ctrl+R** random game,
  **Ctrl+E** edit game, **Ctrl+N** add game, **Ctrl+1/2/3/4** switch view, **F12** capture
  screenshot, **Ctrl+,**
  settings, **F11** fullscreen, **F5** reload the library from disk, and **Esc** closes
  the filter panel. **Up/Down**, **Page Up/Down**, **Home** and **End** select a game in
  the current view. **Enter** starts the selected game when no button, text box or menu
  has focus. Ctrl+R, Ctrl+E and Ctrl+N do nothing while you type in a text box.
- **Startup flags:** `--fullscreen`, `--minimized`, `--game "<name or id>"`, `--play`,
  `--view <details|grid|list>`, `--search "<text>"`. For example:
  `DoudiLauncher.exe --game "Hades" --play --minimized`. `--game` matches an id, an
  exact name, or part of a name. `--view` changes only that run; the saved default view
  stays.

### Motion and clear states

- **Motion details:** the **Details / Grid / List** switch slides a blue pill between
  the tabs; **Play** leans toward the cursor; check boxes squash when toggled; the
  favorite star fills with a small liquid slosh; metadata search shows a shimmer
  placeholder while results load; context menus grow from the pointer; and removing a
  game, resetting play time or removing an emulator asks you to hold the button. Let go
  early and it drains back.
- **Clear states:** form fields and filter controls have labels above them. Empty lists
  explain what to do and offer an action button (**Add game**, **Import installed
  games**, **Clear search and filters**, **Scan again**, **Add a game**). Disabled
  buttons say why in a visible hint or tooltip, and scans, backups, restores and store
  imports show progress. The selected game, open Filters panel, active view tab and
  selected preset are marked, and the sort direction button says the current order.
  The list keeps its scroll position when it redraws. Destructive actions (**Remove**,
  **Uninstall**, **Restore**, **Reset play time**) are red and set apart, and error
  messages tell you the next step. Settings has **Open app.log** for error details.
- **Buttons that wait:** **Edit game** Save waits for a name and folder; **Metadata**
  Search waits for a game name; **Emulators** Save waits for a name on every emulator;
  preset Load and Delete wait for a saved preset; Clear picture, banner and cover wait
  for a picture; action Edit and Remove wait for a picture or action. Health and import
  scan buttons say why they are disabled while a scan runs. Each hint or tooltip says
  why.
- **High-DPI screens:** the main window fits inside the screen work area and restores
  saved positions inside the screen.

## Requirements

- Windows 10 or 11 (64-bit).
- The published `DoudiLauncher.exe` is self-contained: it includes the .NET runtime and
  does not need a separate install.
- Building from source needs the .NET 8 SDK.

## Getting started

1. Download `DoudiLauncher.exe` from the releases page or the website, or build it from
   source.
2. Put it in any folder you like and start it. There is no installer and no set folder.
   The launcher keeps its state in a `data` folder next to the exe:

   ```text
   Doudi Launcher\
     DoudiLauncher.exe
     data\
   ```

   Move the exe and its `data` folder together to keep your library.
3. Click **+ Add game**, pick the game folder, check the name, and click **Add game**.
   You can also drop a game folder or an exe file on the window.
4. Press **Play** to start the game. The first time, pick the exe in the game folder.
5. For a folder full of games, click **Add every game in a folder** instead. To find
   store games, click **Import installed games**.

The launcher makes no game by itself. The list starts empty and it knows no game by
name. You add each game folder yourself. Nothing about your PC ships with the app: no
game list, no paths, no pictures.

## How the exe is found

The launcher does not guess the exe. The first time you press **Play** for a game, it
opens the file browser in the game folder. Pick the exe there and the launcher starts
it. To change the exe later, right-click the game and choose **Choose exe...**, or use
**Edit**. You can also drop an exe file on the main window to set it at once.

**Add every game in a folder** finds game folders by exe names, but it does not choose
an exe for you. **Import installed games** uses the exe or store launch link that the
store already records on your PC. There is no online lookup of game exes, and store
imports appear only when you press **Import installed games**.

## Pictures, metadata and privacy

- The app ships **no** game pictures, no game files, no metadata and no logos. The icon
  is drawn by `tools/make-icon.ps1`: a simple flat yellow smiley face, drawn by the
  app's own script.
- A picture you pick or download stays on your PC, in `data\artwork\`. It is not uploaded
  anywhere.
- **Metadata** contacts only the service you pick (Steam Store or IGDB), and only when
  you press **Search** or **Apply**. Results and pictures are saved to your own data
  folder.
- The game list, settings, play sessions, pictures and logs stay in the `data` folder
  next to the exe. **Sync** copies files only to the folder you pick.
- Game names, pictures and metadata belong to their owners. This app is not made by, or
  connected to, any game company or store. It only starts files that are already on
  your PC.

## Files and folders

```text
doudi-launcher
  build.cmd              build the exe into "Doudi Launcher"
  data\                  local state (not in git)
  Doudi Launcher\        the finished exe (not in git)
  docs\                  public website (GitHub Pages)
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
    RandomGameWindow     random game picker with filters
    FullscreenWindow     fullscreen library for keyboard and controller
    CommandPaletteWindow Ctrl+K game and command search
    LibraryHealthWindow  check missing files, duplicates and details
    ActionEditWindow     edit one custom action
    AddGameWindow        add a game, or a folder of games
    CatalogWindow        add a game from the online catalog
    ProfileEditWindow    edit one launch profile
    BulkMetadataWindow   fill metadata for many games
    PlayNextWindow       ranked suggestions from favorites, history and goals
    MovedLibraryWindow   find moved game folders and repair paths
    UpdateWindow         check for and download updates
  tools\make-icon.ps1    draws the icon
```

State files in `data\`:

- `games.json` – the games, always a JSON list. You can edit it by hand. The previous
  good copy is kept as `games.json.bak`; if the file is broken at start, the launcher
  loads the `.bak`.
- `settings.json` – theme, view, sort, filter presets, window size and position, tray and
  startup options, automatic backup, sync folder, optional IGDB keys and the cloud sync
  sign-in (the refresh token stays on this PC).
- `cloud-sync.json` – the hash and change time of every game at the last cloud sync, so
  the launcher knows what changed here and what changed on the phones.
- `running-sessions.json` – the games that are running, so play time continues after a
  launcher close or restart. The file is removed when no game runs. The previous
  good copy is kept as `settings.json.bak`; if `settings.json` is broken at start, the
  launcher loads the `.bak` and saves the broken file as `settings.json.broken`.
- `emulators.json` – emulator profiles. Built-in profiles are written when you save the
  Emulators window.
- `artwork\<game id>\*` – pictures of a game.
- `themes\<name>.json` – your own colour themes.
- `scripts\` – a place for your scripts.
- `backups\` – manual backups and the safety copy made before a restore.
- `backups\auto\auto-*.zip` – daily automatic backups (newest five kept).
- `saves\<game id>\save-*.zip` – save game backups (newest five for each game).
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

`Base` can be `Dark`, `Midnight`, `Light`, `Forest`, `Ocean` or `Rose`. Any colour key
from `DoudiTheme.xaml` can be overridden. Optional `HeroScrim` takes five colour stops.

## Build from source

Open a terminal in the repo folder and run `build.cmd`, or:

```cmd
dotnet publish src\DoudiLauncher.csproj -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true ^
  -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false ^
  -o "Doudi Launcher"
```

The result is one file, `Doudi Launcher\DoudiLauncher.exe`. It runs on a PC without .NET
because the runtime is inside the exe.

The window draws in software, so it paints on PCs whose graphics driver shows a white
window.

The version number comes from `<Version>` in `src\DoudiLauncher.csproj` and shows under
the app name in the sidebar.

## License

MIT. See `LICENSE`.
