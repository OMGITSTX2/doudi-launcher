# Cloud sync

Doudi Launcher syncs the game tracker between the PC and the phones with one account.
Add a game on your phone and it shows up on the PC. Change a status, a note or a score
on the PC and the phones get it. Delete a game on one device and it goes away on the
others. No files to export or import.

The sync uses two free Firebase services:

- **Firebase Authentication** for the account (email and password).
- **Cloud Firestore** for the library data.

## One-time setup (about 10 minutes)

1. Open <https://console.firebase.google.com/> and sign in with a Google account.
2. **Create a project** (for example `doudi-tracker`). Google Analytics can stay off.
3. **Add a Web app** in the project overview (the `</>` button). Copy the **Web API key**
   and the **project id** (Project settings, then General).
4. **Authentication**: Build, then Authentication, then Get started, then Sign-in method.
   Turn on **Email/Password**. Leave Email link off.
5. **Firestore**: Build, then Firestore Database, then Create database. Choose **Native
   mode**, pick a nearby location, and start in **production mode**.
6. **Rules**: in Firestore, open the Rules tab, paste the content of
   `firebase/firestore.rules` from this repo, and press **Publish**. The rules let each
   signed-in user read and write only their own games.
7. **In Doudi Launcher**: Settings, then **Cloud sync**. Type the project id and the Web
   API key. Type your email and a password (at least 6 characters), then press
   **Create account**. On your other devices press **Sign in** with the same email and
   password.

No credit card is needed. The free plan allows 1 GiB of data, 50,000 reads and 20,000
writes a day, which is far more than a personal game list uses.

## How it works

- The PC keeps a small file `data\cloud-sync.json` with a hash of every game at the last
  sync. A game that changed on this PC has a new hash; a game that is gone was deleted
  here.
- At each sync the PC sends its changed games, receives the games that changed on other
  devices, and records delete markers for games deleted here.
- Sync runs by itself: a few seconds after every save, every 5 minutes, at start, and
  from **Cloud sync now** in Settings or the command palette (Ctrl+K).
- Play time is tracked on the PC only, because games start there. Phones show the play
  time they get from the PC and do not add sessions.
- If two devices change the same game, the newer change wins. Journal notes from both
  copies are kept. If both changes have the same time, the PC copy wins and the conflict
  is reported.
- Deleting a game on a device sends a small delete marker. The marker stays in the cloud
  so other devices remove the game too. A game edited on another device after the delete
  wins over the delete.
- Offline changes stay on the device and go out on the next sync.

## Merge engine and change list (the base for all three apps)

Each app does the same three steps. The PC code is in `Services/CloudSyncService.cs`
and is covered by the console test harness.

1. **Change list of this device.** Compare each game with the hash and change time
   saved at the last sync. A new or edited game gives an **Upsert** change with its id,
   the game and a change time in UTC milliseconds. A game that was removed gives a
   **Delete** change (no game data) with the current time. Unchanged games are left out.
   On the PC this is `CloudSyncService.LocalChanges` and `Plan.Changes`.
2. **Merge with the cloud copy.** Compare the device copy and the cloud copy of each
   game:
   - one side changed: that change is sent or received;
   - both changed: the newer change time wins;
   - same time with different data: the device copy wins and a conflict is reported;
   - a delete is a change with the flag `deleted` set, so every device removes the game;
     a game edited after the delete wins over the delete;
   - journal notes and play sessions of both copies are always kept as a union
     (`MergeActivity`). Play time is tracked on the PC only.
3. **Apply the change list.** An **Upsert** adds the game or replaces it. A **Delete**
   removes the game and remembers the delete marker so the game does not come back.
   On the PC this is `CloudSyncService.ApplyChange`.

After a sync, save the hash and change time of every game as the new last-sync state.

## Data format (for the Android and iOS apps)

Collection: `users/{uid}/games/{gameId}`. Document fields:

| Field         | Type    | Meaning                                                     |
|---------------|---------|-------------------------------------------------------------|
| `data`        | string  | JSON text of the game with camelCase names. Empty if deleted. |
| `updatedAtMs` | integer | UTC milliseconds of the last change on any device.          |
| `deleted`     | boolean | True for a deleted game. The document stays as a marker.    |

The game JSON uses the same field names as `games.json` (for example `name`,
`completionStatus`, `userScore`, `playtimeSeconds`, `notes`, `journal`, `collections`,
`backdropColumn` is `backlogColumn`, `sessions`, `genres`). Fields for the Windows PC
only (`folder`, `exe`, `launchUri`, `arguments`, `ports`, `emulatorId`, `saveFolder`,
`preScript`, `postScript`, `installerPath`, `uninstallerPath`) are sent but the phones
can ignore them.

The apps use the same rules: read `users/{uid}/games` with the signed-in user, write
changed games with a new `updatedAtMs`, write `deleted: true` with empty `data` for a
deleted game, and remember the last synced hash and `updatedAtMs` per game locally.

## Phone apps

The iOS app lives in `mobile/ios` (SwiftUI, built with xcross). It uses the same
account and the same data format: add a game on the phone and it shows up on the PC.
Play time stays on the PC; the phone shows the play time it gets from the PC.

## Security

- The Web API key and project id are not secrets. They are the same in every app.
- The refresh token and password stay on the device. The PC keeps its refresh token in
  `data\settings.json` next to the other settings.
- Firestore rules are the real lock: each user can only touch their own games.
