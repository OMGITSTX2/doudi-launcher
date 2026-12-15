# Doudi Launcher

A small local launcher for the games on your PC. It starts a game, and it can show your own
picture of that game.

Public repo: https://github.com/OMGITSTX2/doudi-launcher
Latest release: https://github.com/OMGITSTX2/doudi-launcher/releases/latest

## What it does

- A list of games in the sidebar, with the version number under the app name. Click a game
  to show it in the banner.
- **+ Add game** takes a game folder and a name. The exe is not guessed: the first time
  you press **Play**, the launcher opens a file browser in the game folder. Pick the exe
  there.
- **Add every game in a folder** reads a folder of games and adds each game folder it
  finds. You pick each exe on its first **Play**.
- **Play** starts the exe of the selected game. While the game runs, the button turns red
  and says **Stop**. **Stop** closes the game, and the button goes back to **Play** when
  the game closes.
- **Choose artwork...** (right-click a game) gives the game your own picture. The app ships
  no pictures, so a game without one gets a plain colour in the colours of the app.
- Right-click a game to remove it from the list. The files stay on disk.

## First run

1. Put `DoudiLauncher.exe` in its own folder, for example `<Games>\Doudi Launcher`.
2. Start it. Click **+ Add game**, pick the game folder, check the name, then **Add game**.
3. Press **Play** to start the game. The first time, pick the exe in the game folder.
4. For a folder full of games, click **Add every game in a folder** instead.

The launcher makes no game by itself. The list starts empty and it knows no game by name.
You add each game folder yourself. Nothing about your PC ships with the app: no game list,
no paths, no pictures.

## How the exe is found

The launcher does not guess the exe. The first time you press **Play** for a game, it opens
the file browser in the game folder. Pick the exe there and the launcher starts it. To
change the exe later, right-click the game and choose **Choose exe...**.

**Add every game in a folder** still finds game folders by exe names, but it does not choose
an exe for you. There is no online lookup of game exes.

## Pictures and the law

- The app ships **no** game pictures, no game files and no logos. The icon is drawn by
  `tools/make-icon.ps1`: a simple smiley face, drawn by the app's own script.
- A picture you pick stays on your PC, in `data\artwork\`. It is not uploaded anywhere.
- Game names and game pictures belong to their owners. This app is not made by, or
  connected to, any game company. It only starts files that are already on your PC.
- The code is under the MIT license (see `LICENSE`).

## Folders

```
Launcher
  build.cmd              build the exe into "Doudi Launcher"
  data\                  games.json, logs, artwork (not in git)
  Doudi Launcher\        the finished exe (not in git)
  src\                   the project
    Assets\              the public icon
    Models\              GameEntry
    Services\            paths, store, scan, launch, art
    Themes\              DoudiTheme.xaml
    MainWindow.xaml(.cs) the window
    AddGameWindow        add a game, or a folder of games
  tools\make-icon.ps1    draws the icon
```

State files:

- `data\games.json` – the games. You can edit it by hand.
- `data\artwork\<game id>\*.jpg` – pictures of a game.
- `data\artwork\<game id>-chosen.<ext>` – the picture you picked for a game.
- `data\app.log` – start-up lines, and any error.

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

Released so far: 2.1.4. The rules are in `AGENTS.md`.

## Status

Checked on this PC:

- build, start, the game list, the game banner, the dark window.
- the version number under the app name in the sidebar.
- the window paints with software drawing.
- a fresh start shows no game until one is added.
- the first Play opens the exe picker; the picked exe starts the game.
- Play turns into a red Stop; Stop closes the game, and the button goes back to Play.

Not checked yet:

- the starting folder of the exe picker
- the Add game dialog with a real second game
- the Add every game in a folder button
