import CryptoKit
import Foundation

/// One game as it is stored in the cloud (users/{uid}/games/{gameId}).
struct CloudGameDoc: Equatable, Sendable {
    var gameId: String
    var data: String = ""
    var updatedAtMs: Int64 = 0
    var deleted: Bool = false
}

/// What this phone last sent or received for one game.
struct CloudSyncMark: Codable, Equatable, Sendable {
    var hash: String = ""
    var updatedAtMs: Int64 = 0
}

/// The last cloud sync of this phone, saved in sync-state.json.
struct CloudSyncState: Codable, Sendable {
    var lastSyncUtc: String?
    var games: [String: CloudSyncMark] = [:]
}

/// One change in a change list: add or edit a game, or delete it.
struct CloudChange: Sendable {
    enum Kind: Sendable {
        case upsert
        case delete
    }

    let gameId: String
    let kind: Kind
    let game: GameRecord?
    let updatedAtMs: Int64
}

/// What a merge decided to send and receive.
struct CloudSyncPlan: Sendable {
    var pushGames: [(game: GameRecord, updatedAtMs: Int64)] = []
    var pushDeletes: [(id: String, updatedAtMs: Int64)] = []
    var pullGames: [GameRecord] = []
    var pullDeletes: [String] = []
    var conflicts: [String] = []
    var mergedGames: [GameRecord] = []
    var nextState: CloudSyncState = CloudSyncState()
    var localChanged: Bool = false

    /// The change list this phone sends to the other devices after the merge.
    var changes: [CloudChange] = []

    /// The change list this phone applies on itself from the other devices.
    var incoming: [CloudChange] = []
}

/// The same merge rules as Services/CloudSyncService.cs on the PC. See docs/CLOUD-SYNC.md.
enum CloudSyncEngine {
    static func hashText(_ text: String) -> String {
        let digest = SHA256.hash(data: Data(text.utf8))
        return digest.map { String(format: "%02x", $0) }.joined()
    }

    static func serialize(_ game: GameRecord) -> String {
        game.dataText()
    }

    static func deserialize(_ data: String) -> GameRecord? {
        GameRecord(dataText: data)
    }

    static func hash(_ game: GameRecord) -> String {
        hashText(serialize(game))
    }

    /// The same game changed on two devices. The winner keeps its fields; journal
    /// notes and play sessions from the loser are added, so none are lost.
    static func mergeActivity(winner: GameRecord, loser: GameRecord) -> GameRecord {
        var result = winner

        var journal = result.journal
        var journalKeys = Set(journal.map { $0.key })
        for note in loser.journal where journalKeys.insert(note.key).inserted {
            journal.append(note)
        }
        journal.sort { $0.date > $1.date }
        result.journal = journal

        var sessions = result.sessions
        var sessionKeys = Set(sessions.map(sessionKey))
        var extraSeconds = 0
        for session in loser.sessions where sessionKeys.insert(sessionKey(session)).inserted {
            sessions.append(session)
            extraSeconds += max(0, session.objectValue?["seconds"]?.intValue ?? 0)
        }
        if extraSeconds > 0 {
            sessions.sort { sessionStart($0) < sessionStart($1) }
            result.sessions = sessions
            result.playtimeSeconds += extraSeconds
        }

        if loser.playCount > result.playCount {
            result.playCount = loser.playCount
        }
        if let loserPlayed = loser.lastPlayed {
            if let current = result.lastPlayed {
                if loserPlayed > current { result.lastPlayed = loserPlayed }
            } else {
                result.lastPlayed = loserPlayed
            }
        }

        return result
    }

    /// Merges the phone library with the cloud copies. Newer change wins per game.
    /// A game deleted on this phone gets a delete marker. Journal notes and play
    /// sessions of both copies are kept when the same game changed in two places.
    static func plan(
        local: [GameRecord],
        remote: [String: CloudGameDoc],
        state: CloudSyncState,
        now: Date
    ) -> CloudSyncPlan {
        let nowMs = CloudDate.ms(now)
        var plan = CloudSyncPlan()
        let savedMarks = state.games
        var marks: [String: CloudSyncMark] = [:]
        var next = CloudSyncState()
        next.lastSyncUtc = CloudDate.format(now)

        func savedMark(_ id: String) -> CloudSyncMark? {
            if let direct = savedMarks[id] { return direct }
            let lower = id.lowercased()
            return savedMarks.first { $0.key.lowercased() == lower }?.value
        }

        func remoteDoc(_ id: String) -> CloudGameDoc? {
            if let direct = remote[id] { return direct }
            let lower = id.lowercased()
            return remote.first { $0.key.lowercased() == lower }?.value
        }

        var localById: [String: GameRecord] = [:]
        for game in local where !game.id.isEmpty {
            let key = game.id.lowercased()
            if localById[key] == nil { localById[key] = game }
        }

        var merged = local

        func replace(_ game: GameRecord) {
            let key = game.id.lowercased()
            if let index = merged.firstIndex(where: { $0.id.lowercased() == key }) {
                merged[index] = game
            } else {
                merged.append(game)
            }
        }

        func remove(_ id: String) {
            let key = id.lowercased()
            merged.removeAll { $0.id.lowercased() == key }
        }

        func applyRemote(_ doc: CloudGameDoc) {
            if doc.deleted {
                remove(doc.gameId)
                plan.pullDeletes.append(doc.gameId)
                plan.localChanged = true
                marks[doc.gameId] = CloudSyncMark(hash: "", updatedAtMs: doc.updatedAtMs)
                return
            }

            guard var game = deserialize(doc.data) else {
                // Unreadable cloud copy: keep the local state and try again on the next sync.
                return
            }

            game.setId(doc.gameId)
            replace(game)
            plan.pullGames.append(game)
            plan.localChanged = true
            marks[doc.gameId] = CloudSyncMark(hash: hashText(doc.data), updatedAtMs: doc.updatedAtMs)
        }

        // 1. Games that are on this phone.
        for game in localById.values {
            let id = game.id
            let mark = savedMark(id)
            let doc = remoteDoc(id)
            let gameHash = hash(game)
            let localChanged = mark == nil || mark?.hash != gameHash
            let remoteChanged = doc != nil && isRemoteChanged(doc!, mark: mark)

            if !localChanged && !remoteChanged {
                if let mark { marks[id] = mark }
                continue
            }

            if localChanged && !remoteChanged {
                let pushTime = max(localEditMs(game, mark: mark, nowMs: nowMs), (doc?.updatedAtMs ?? 0) + 1)
                plan.pushGames.append((game, pushTime))
                marks[id] = CloudSyncMark(hash: gameHash, updatedAtMs: pushTime)
                continue
            }

            if !localChanged && remoteChanged {
                let docValue = doc!
                if !docValue.deleted && deserialize(docValue.data) == nil {
                    // The cloud copy is broken: send this phone copy again to repair it.
                    let pushTime = docValue.updatedAtMs + 1
                    plan.pushGames.append((game, pushTime))
                    marks[id] = CloudSyncMark(hash: gameHash, updatedAtMs: pushTime)
                    continue
                }
                applyRemote(docValue)
                continue
            }

            // Changed on this phone and in the cloud since the last sync.
            let localTime = localEditMs(game, mark: mark, nowMs: nowMs)
            let docValue = doc!

            if docValue.deleted {
                if localTime > docValue.updatedAtMs {
                    // The game was edited after the delete on another device: the edit stays.
                    let pushTime = max(localTime, docValue.updatedAtMs + 1)
                    plan.pushGames.append((game, pushTime))
                    marks[id] = CloudSyncMark(hash: gameHash, updatedAtMs: pushTime)
                } else {
                    plan.pullDeletes.append(id)
                    plan.localChanged = true
                    remove(id)
                    marks[id] = CloudSyncMark(hash: "", updatedAtMs: docValue.updatedAtMs)
                }
                continue
            }

            guard var remoteGame = deserialize(docValue.data) else {
                // The cloud copy is broken: the phone copy wins.
                let pushTime = max(localTime, docValue.updatedAtMs + 1)
                plan.pushGames.append((game, pushTime))
                marks[id] = CloudSyncMark(hash: gameHash, updatedAtMs: pushTime)
                continue
            }
            remoteGame.setId(id)

            if docValue.updatedAtMs > localTime {
                let combined = mergeActivity(winner: remoteGame, loser: game)
                plan.pullGames.append(combined)
                plan.localChanged = true
                replace(combined)
                marks[id] = CloudSyncMark(hash: hash(combined), updatedAtMs: docValue.updatedAtMs)
            } else if localTime > docValue.updatedAtMs {
                let combined = mergeActivity(winner: game, loser: remoteGame)
                let pushTime = max(localTime, docValue.updatedAtMs + 1)
                plan.pushGames.append((combined, pushTime))
                plan.localChanged = true
                replace(combined)
                marks[id] = CloudSyncMark(hash: hash(combined), updatedAtMs: pushTime)
            } else {
                // Same change time with different data: keep this phone copy and report it.
                let combined = mergeActivity(winner: game, loser: remoteGame)
                plan.conflicts.append(combined.name)
                let pushTime = docValue.updatedAtMs + 1
                plan.pushGames.append((combined, pushTime))
                plan.localChanged = true
                replace(combined)
                marks[id] = CloudSyncMark(hash: hash(combined), updatedAtMs: pushTime)
            }
        }

        // 2. Games here at the last sync and gone now: send a delete marker.
        for (id, mark) in savedMarks {
            if id.isEmpty || mark.hash.isEmpty { continue }
            if localById[id.lowercased()] != nil { continue }

            let doc = remoteDoc(id)

            if let doc, !doc.deleted, doc.updatedAtMs > nowMs {
                // Another device edited the game after this delete: keep the remote game.
                applyRemote(doc)
                continue
            }

            let deleteTime = max(nowMs, (doc?.updatedAtMs ?? 0) + 1)
            plan.pushDeletes.append((id, deleteTime))
            marks[id] = CloudSyncMark(hash: "", updatedAtMs: deleteTime)
            remove(id)
        }

        // 3. New games from the cloud.
        for (id, doc) in remote {
            if localById[id.lowercased()] != nil { continue }
            if savedMark(id) != nil { continue }
            if doc.deleted {
                // A deleted game this phone never had: remember that it is deleted.
                marks[id] = CloudSyncMark(hash: "", updatedAtMs: doc.updatedAtMs)
                continue
            }
            applyRemote(doc)
        }

        next.games = marks
        plan.mergedGames = merged
        plan.nextState = next

        for write in plan.pushGames {
            plan.changes.append(CloudChange(gameId: write.game.id, kind: .upsert, game: write.game, updatedAtMs: write.updatedAtMs))
        }
        for delete in plan.pushDeletes {
            plan.changes.append(CloudChange(gameId: delete.id, kind: .delete, game: nil, updatedAtMs: delete.updatedAtMs))
        }
        for game in plan.pullGames {
            plan.incoming.append(CloudChange(gameId: game.id, kind: .upsert, game: game, updatedAtMs: marks[game.id]?.updatedAtMs ?? 0))
        }
        for id in plan.pullDeletes {
            plan.incoming.append(CloudChange(gameId: id, kind: .delete, game: nil, updatedAtMs: marks[id]?.updatedAtMs ?? 0))
        }

        return plan
    }

    // ---------------------------------------------------------------- helpers

    private static func sessionKey(_ value: JSONValue) -> String {
        let object = value.objectValue ?? [:]
        return "\(object["start"]?.stringValue ?? "")|\(object["end"]?.stringValue ?? "")|\(object["seconds"]?.intValue ?? 0)"
    }

    private static func sessionStart(_ value: JSONValue) -> String {
        value.objectValue?["start"]?.stringValue ?? ""
    }

    private static func isRemoteChanged(_ doc: CloudGameDoc, mark: CloudSyncMark?) -> Bool {
        guard let mark else { return true }
        if doc.updatedAtMs != mark.updatedAtMs { return true }
        let remoteHash = doc.deleted ? "" : hashText(doc.data)
        return remoteHash != mark.hash
    }

    private static func localEditMs(_ game: GameRecord, mark: CloudSyncMark?, nowMs: Int64) -> Int64 {
        if let modified = game.modified {
            return max(CloudDate.ms(modified), 0)
        }
        if let mark {
            return mark.updatedAtMs
        }
        return nowMs
    }
}
