# Doudi Tracker for iOS

SwiftUI app for the iPhone. It uses the same account and the same cloud data as
Doudi Launcher on the PC. Add a game on the phone and it shows up on the PC.
Play time is tracked on the PC only; the phone shows the play time it gets from the PC.

The app is built on Windows with [xcross](https://github.com/arxdeus/xcross). No Mac is needed.
The cloud sync uses the Firebase REST API, the same way the PC does. There is no
Firebase SDK and no CocoaPods.

## What is in this folder

| File | What it does |
|------|--------------|
| `Package.swift` | SwiftPM package, iOS 17 or newer. |
| `xcross_project.yaml` | xcross settings: bundle id base (`com.doudi`), product name, Info.plist path. |
| `Sources/DoudiTracker/Info.plist` | App name, version and screen orientation. |
| `Sources/DoudiTracker/DoudiTrackerApp.swift` | App entry point. Syncs when the app comes back to the front. |
| `Sources/DoudiTracker/JSONValue.swift` | Keeps the whole game JSON, also fields the phone does not show. |
| `Sources/DoudiTracker/GameRecord.swift` | One game: fields, journal notes, dates in the PC format. |
| `Sources/DoudiTracker/CloudSyncEngine.swift` | Same merge rules as `Services/CloudSyncService.cs` on the PC. |
| `Sources/DoudiTracker/FirebaseRest.swift` | Sign in, sign up, read and write games in Firestore. |
| `Sources/DoudiTracker/LibraryStore.swift` | Local library and last-sync state. |
| `Sources/DoudiTracker/AppModel.swift` | Library actions and the sync loop. |
| `Sources/DoudiTracker/Views/` | Library list, game editor and settings screens. |

## Setup on Windows (once)

Run these in PowerShell. Use a secondary Apple ID, not your main one.

1. Install xcross:

   ```powershell
   irm https://raw.githubusercontent.com/arxdeus/xcross/main/install.ps1 | iex
   ```

2. Open a new terminal. Install the tools (LLVM, Python, pymobiledevice3, and Swift if it asks):

   ```powershell
   xcross setup
   ```

3. Download a complete `Xcode.xip` (see <https://xcodereleases.com/>), then extract the iOS SDK:

   ```powershell
   xcross sdk install C:\Users\you\Downloads\Xcode.xip
   ```

4. Sign in to Apple:

   ```powershell
   xcross auth --apple-id you@example.com
   ```

5. On the iPhone: turn on **Developer Mode**, plug in the USB cable, then tap
   **Trust This Computer**.

6. Open **PowerShell as Administrator** and start the USB tunnel. Do this again after
   each reconnect of the cable:

   ```powershell
   xcross tunnel
   ```

## Run on the iPhone

```powershell
cd mobile\ios
xcross swift doctor
xcross swift run
```

- On the first run xcross asks which bundle id to register. For a free Apple ID pick
  the `XCR-` prefixed one. xcross saves the answer in `xcross_project.yaml`.
- The first build is slower. Then the app opens on the iPhone.
- `xcross swift run --watch` rebuilds, reinstalls and relaunches with `r`.
- `xcross swift install` puts a release build on the phone that stays there.

## Use the app

1. Enter the **project id** and **Web API key** of the Firebase project (same as in
   the PC launcher, Settings, Cloud sync).
2. Enter the same **email** and **password**. If the PC already made the account, press
   **Sign in**. If not, press **Create account** on the phone.
3. The game list loads from the cloud. Press **+** to add a game, tap a game to edit
   status, favorite, score, backlog column, notes and journal, or swipe left to delete.
4. Sync runs by itself: a few seconds after every save, every 5 minutes, when the app
   comes back to the front, and with **Sync now** or pull-to-refresh.

## Notes

- The refresh token and settings stay on the phone (`UserDefaults`). The password is
  never saved.
- The library is in `Application Support/DoudiTracker/library.json`; the last-sync
  hashes are in `sync-state.json` in the same folder.
- Not compiled or tested yet: the Swift toolchain was not installed on the PC when
  these files were written. Run `xcross swift doctor` first and send the errors here.
