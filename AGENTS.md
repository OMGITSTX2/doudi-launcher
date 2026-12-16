# Doudi Launcher - working rules

Local WPF launcher for the games on this PC and for the ports of those games.
Public repo: OMGITSTX2/doudi-launcher. Private repo: OMGITSTX2/doudi-launcher-private.

## Two builds, one code

- The private build may use the face photo and the official artwork. The private files are
  `src\Assets\DoudiIcon.private.png`, `src\Assets\DoudiIcon.private.ico` and
  `PHOTO-2023-12-21-20-57-03.jpg`. They are tracked in the private repo only.
- The public build must have no photo and nothing that belongs to a game company: no game
  picture, no logo, no game file. Its icon is the simple smiley face from
  `tools/make-icon.ps1`, drawn by the script itself.
- The build takes `Assets\DoudiIcon.private.ico` when it exists, else `Assets\DoudiIcon.ico`.
  So the public exe is built in the public folder, where the private files are not.
- Game pictures live in `data\artwork\`, which is not in git.
- The public repo starts from a fresh history. Do not push the old history of the private
  repo to it.
- The public repo has one README: `README.md`. It talks about games only. It has no ports,
  no PortWatch VI and no private build text. This public clone has no `README.public.md`;
  keep `README.md` games-only when the text of the app changes.
- Do not write about ports in the public repo: no port cards, no port download, no
  PortWatch VI.

## Version numbers

- A big change adds **0.1** to the middle number and sets the last number to 0:
  1.1.2 -> 2.0.0 -> 2.1.0.
- A small change adds **0.0.1**: 2.0.0 -> 2.0.1 -> 2.0.2 ... 2.0.9.
- The last number never goes above 9. After 2.0.9 comes 2.0.9.1.
- Never add 0.1 to the middle number for a small change.
- A big change is big in scale: a lot is added, changed or removed.
- The private and public builds always have the same first three numbers. A change that
  touches only one build adds a fourth number to that build only. Example: a new public
  icon gives public 2.1.0.1 while private stays 2.1.0. A change to both builds moves
  both together.

Released so far: private 2.1.4, public 2.1.4. Branch `next` holds the 3.0.0 big change,
the 3.1.0 additions, the 3.2.0 check-and-fix build, the 3.2.1 artwork layout fix and the
3.3.0 remaining check-and-fix build for the public build (version numbers set by the user);
it is not released until it is merged and published.

## After a big change, or after 10 small changes, do all of this without asking

1. Build:

   ```
   cd "<launcher folder>"
   dotnet publish src\DoudiLauncher.csproj -c Release -r win-x64 --self-contained true ^
     -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true ^
     -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false ^
     -o "Doudi Launcher"
   ```

2. Look at the window when the change is visual (start the exe, take a picture).
3. Update `README.md`.
4. Commit and push to `master` of the private repo.
5. Copy the tracked files to the public repo with a fresh history, without the private
   files, and push:

   ```
   git -C "<launcher folder>" archive HEAD | tar -x -C <empty folder> --exclude="*.private.*" --exclude="PHOTO-*"
   cd <empty folder> && mv README.public.md README.md   (private repo only; the public repo already has README.md)
   cd <empty folder> && git init && git add -A && git commit -m "Doudi Launcher <version>"
   git remote add origin https://github.com/OMGITSTX2/doudi-launcher.git
   git push -f origin master
   ```

6. Build the public exe in that folder (so it gets the public icon), and make the release:

   ```
   dotnet publish src\DoudiLauncher.csproj -c Release -r win-x64 --self-contained true ^
     -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true ^
     -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false ^
     -o "Doudi Launcher"
   gh release create v2.0.1 "Doudi Launcher\DoudiLauncher.exe" --title "Doudi Launcher 2.0.1" --notes "what changed"
   ```

7. Say the release link in the answer.
8. Update "Released so far" above and set the count below back to 0.

Small changes since the last release: 0 (last release 2.1.4)

## Rules of the app

- The launcher starts games and ports. Since 3.0.0 the user can edit game details, links, actions, scripts and emulator profiles in the app.
- The app version is `<Version>` in `src\DoudiLauncher.csproj`. It shows under the app name
  in the sidebar. Bump it for every change, per the rules above.
- A port reads the game path from its own settings file, never from the launcher.
- Adding a port: GitHub link (repo + PortWatch VI data) or a zip file. The files go into a
  folder in the game folder. An installed port can get its description updated instead.
- Adding a game: a folder and a name. The exe is not guessed and stays empty. The first
  Play opens a file browser in the game folder, and the user picks the exe there. Right-click
  the game and choose Choose exe... to change it later. A folder of games can be added in
  one step (`GameScanner.ScanFolder`); each game still gets its exe on its first Play.
- The app makes no game by itself. The list starts empty, and the app knows no game by
  name. Ports show only after the user adds a game folder. When a game is added, the ports
  already in that folder are found by `PortScanner.SeedFromRoot`; the exe of a port is
  never taken as the game exe.
- Play starts the selected game. While it runs, the Play button is red and says Stop. Stop
  closes the game and its child processes. When the game closes, the button goes back to
  Play. The same rule applies to a port's Launch button: it turns red and says Stop while
  the port runs, Stop closes the port, and the button goes back to Launch when it closes.
  Each port has its own state, so two ports can run at the same time. A game can set
  `hidePlay` to true in its game data. Then its banner has no Play button, and the game
  starts from its ports only.
- Port buttons: `Launch` starts the port exe, `Launch launcher` opens the port's own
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
- Colours, buttons and text styles live in `src/Themes/DoudiTheme.xaml`.
- The window draws in software (`RenderMode.SoftwareOnly`), because a PC with a graphics
  driver problem showed a white window with hardware drawing.
- `data\` holds `games.json`, the logs and the artwork. It is not in git.

## 3.0.0, 3.1.0, 3.2.0, 3.2.1 and 3.3.0 branch notes (`next`)

- Branch `next` starts from the public release and keeps every 2.1.4 feature. The big
  library feature set is version `3.0.0`; the `3.1.0` additions build on it; `3.2.0` is a
  check-and-fix build; `3.2.1` is the artwork layout fix; `3.3.0` is the check-and-fix
  build for the remaining UI checks (current `<Version>`). The user set these version
  numbers. Do not merge or release it without the user asking.
- `games.json` stays a JSON list. New game fields live in `Models\GameEntry.cs` and
  `Models\LibraryModels.cs`; old files without them still load.
- New state files are `settings.json`, `emulators.json`, `themes\`, `scripts\` and
  `backups\`. They stay local. The app ships no artwork, metadata, game lists or paths.
- The public README stays games-only: no ports, no PortWatch, no private build text, and
  no names or copied text from other launcher products.
- Colour brushes in XAML use `DynamicResource`, never `StaticResource`, because the theme
  service replaces frozen application brushes at run time. Code-built controls read the
  current brushes with `FindResource` and are rebuilt by `RefreshUi` after a theme change.
- Metadata lookup runs only when the user presses Search or Apply. Steam Store needs no
  key; IGDB keys stay in `settings.json`. Store import only reads local files and the
  registry.
- Tests run on a copy in a sandbox folder and never touch the user's real library. Delete
  the sandbox and screenshots when the work is finished.
- Search operators live in `Services\SearchQuery.cs`: quoted phrases, `-` exclusion and
  `field:value` (`genre:`, `tag:`, `collection:`, `source:`, `status:`, `year:`, `is:`).
  `Collections` is a list on each game, a filter and a preset field.
- `Needs attention` and `Running` are filter keys in `GameFiltering.FilterKeys`.
  `Window_Drop` accepts folders and exe, bat, cmd or lnk files.
- Startup flags: `--fullscreen`, `--minimized`, `--game`, `--play`, `--view` and
  `--search`. `--view` changes only the current run; the saved default view stays.
  `settings.json` also stores `HideOnLaunch`. A picked exe in a new folder repairs a
  missing game folder (`GameEntry.ApplyPickedExe`).
- Built-in themes: Dark, Midnight, Light and Forest.
- 3.2.0 fixes the fullscreen top bar: `TopVersionText` now gets the version from
  `MainWindow.FormatVersion()`. Fullscreen controller input lives in
  `Services\ControllerInput.cs` (`ControllerFrame`, `Read`, `Reset`; D-pad and left stick,
  20000 dead zone, 350 ms repeat, A/B/Y); `FullscreenWindow` resets it when XInput
  reports no controller.
- `MetadataService.ParseSteamSearch`, `ParseSteamDetails` and `ParseIgdb` are public pure
  parsers for tests. `ApplyAsync` writes metadata and optional pictures.
- 3.2.0 checks (sandbox): 97-case console harness passed. UI checks passed for fullscreen
  (version label, controller polling with no device), tray double-click and all tray menu
  actions, live Steam Store metadata (search for Portal and Apply with cover and banner),
  IGDB missing-key message, web link click (local HTTP server; test browser tab closed),
  program and inline script actions from the game menu, Add port dialog (empty/bad link
  hint, GitHub 404 message for a missing repo, zip import as TestPort with runtime
  TestPort.exe), Start with Windows registry add/remove/reopen, and auto sync into a
  OneDrive folder (first copy and update after hiding a game).
- Still not verified in 3.2.0: a physical controller in fullscreen (no device), live IGDB
  (no keys), UAC-gated Run as administrator, Install and Uninstall from the menu (the
  non-admin installer and uninstaller paths and UAC-cancel check passed in the harness),
  and real cloud upload (the OneDrive app was not running; folder copy only). Keep Add port
  and other port checks out of the public README.
- 3.2.1 moves everything off the game artwork. In Details view `Hero` is the banner image
  alone, with a `SectionCard` under it holding the title, status, description, favorite
  button and Edit/Metadata/Play buttons. Grid cards keep only the picture in the rounded
  clip; the RUNNING badge and favorite star sit in a row under the cover. Stars use
  `Segoe UI Symbol` so the glyphs show fully. Do not put overlays or badges back on
  artwork. Checked with screenshots in a temp sandbox for Details and Grid views.
- 3.3.0 is a check-and-fix build with no app behavior changes. Checks in a temp sandbox
  passed for: Ctrl+N (Add game dialog), Ctrl+, (Settings dialog) and Ctrl+1/2/3 by key
  press (saved view Grid, List, Details); real mouse drag-drop from File Explorer of a
  folder (new game with that folder and no exe) and an exe (filled the empty game's exe);
  tray tooltip `Doudi Launcher - 1 game running` then back to `Doudi Launcher` after Stop;
  exit prompt with a running game (warning text, Yes/No; No kept launcher and game open,
  Yes closed the launcher and left the game running); Grid view RUNNING badge and
  favorite star under the cover while running (screenshot). Still not verified in 3.3.0:
  physical Xbox controller in fullscreen, live IGDB with real keys, UAC-gated admin
  launches and Install/Uninstall from the menu, and real OneDrive cloud upload (same
  environment limits as 3.2.0).
