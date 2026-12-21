import Foundation
import SwiftUI

@MainActor
final class AppModel: ObservableObject {
    @Published var games: [GameRecord] = []
    @Published var status: String = ""
    @Published var isSyncing = false
    @Published var isConfigured = false
    @Published var accountEmail = ""
    @Published var lastSyncText = "Not synced yet"

    private let store = LibraryStore()
    private let defaults = UserDefaults.standard
    private var debounceTask: Task<Void, Never>?
    private var autoTask: Task<Void, Never>?

    var projectId: String { defaults.string(forKey: "cloudProjectId") ?? "" }
    var apiKey: String { defaults.string(forKey: "cloudApiKey") ?? "" }
    var uid: String { defaults.string(forKey: "cloudUid") ?? "" }
    var refreshToken: String { defaults.string(forKey: "cloudRefreshToken") ?? "" }
    var email: String { defaults.string(forKey: "cloudEmail") ?? "" }

    init() {
        reload()
        refreshConfigured()
    }

    /// Starts the background sync loop (every 5 minutes).
    func start() {
        guard autoTask == nil else { return }
        autoTask = Task { [weak self] in
            while !Task.isCancelled {
                try? await Task.sleep(nanoseconds: 300_000_000_000)
                if Task.isCancelled { break }
                await self?.sync()
            }
        }
    }

    func reload() {
        games = sortGames(store.loadGames())
        if let text = store.loadState().lastSyncUtc, let date = CloudDate.parse(text) {
            lastSyncText = "Last sync: \(Self.displayDate(date))"
        } else {
            lastSyncText = "Not synced yet"
        }
    }

    func refreshConfigured() {
        isConfigured = !projectId.isEmpty && !apiKey.isEmpty && !uid.isEmpty && !refreshToken.isEmpty
        accountEmail = email
    }

    func game(id: String) -> GameRecord? {
        games.first { $0.id == id }
    }

    // ---------------------------------------------------------------- account

    func saveSettings(projectId: String, apiKey: String) {
        defaults.set(projectId.trimmingCharacters(in: .whitespacesAndNewlines), forKey: "cloudProjectId")
        defaults.set(apiKey.trimmingCharacters(in: .whitespacesAndNewlines), forKey: "cloudApiKey")
        refreshConfigured()
    }

    func createAccount(email: String, password: String) async -> Bool {
        await authenticate(action: "accounts:signUp", email: email, password: password)
    }

    func signIn(email: String, password: String) async -> Bool {
        await authenticate(action: "accounts:signInWithPassword", email: email, password: password)
    }

    private func authenticate(action: String, email: String, password: String) async -> Bool {
        if projectId.isEmpty {
            status = "Type the cloud project id first."
            return false
        }
        if apiKey.isEmpty {
            status = "Type the cloud project Web API key first."
            return false
        }

        do {
            status = "Connecting..."
            let account: CloudAccount
            if action == "accounts:signUp" {
                account = try await FirebaseClient.createAccount(apiKey: apiKey, email: email, password: password)
            } else {
                account = try await FirebaseClient.signIn(apiKey: apiKey, email: email, password: password)
            }
            defaults.set(account.uid, forKey: "cloudUid")
            defaults.set(account.refreshToken, forKey: "cloudRefreshToken")
            defaults.set(account.email, forKey: "cloudEmail")
            refreshConfigured()
            status = "Signed in as \(account.email)."
            await sync()
            return true
        } catch {
            status = error.localizedDescription
            return false
        }
    }

    func signOut() {
        debounceTask?.cancel()
        defaults.removeObject(forKey: "cloudUid")
        defaults.removeObject(forKey: "cloudRefreshToken")
        defaults.removeObject(forKey: "cloudEmail")
        refreshConfigured()
        status = "Signed out."
    }

    // ---------------------------------------------------------------- library changes

    @discardableResult
    func addGame(name: String) -> String {
        let trimmed = name.trimmingCharacters(in: .whitespacesAndNewlines)
        let game = GameRecord.newGame(name: trimmed.isEmpty ? "New game" : trimmed, now: Date())
        games.append(game)
        games = sortGames(games)
        store.saveGames(games)
        noteLocalChange()
        return game.id
    }

    func saveGame(_ game: GameRecord) {
        var updated = game
        updated.modified = Date()
        if let index = games.firstIndex(where: { $0.id == updated.id }) {
            games[index] = updated
        } else {
            games.append(updated)
        }
        games = sortGames(games)
        store.saveGames(games)
        noteLocalChange()
    }

    func deleteGame(id: String) {
        games.removeAll { $0.id == id }
        store.saveGames(games)
        noteLocalChange()
    }

    private func sortGames(_ list: [GameRecord]) -> [GameRecord] {
        list.sorted { $0.name.localizedCaseInsensitiveCompare($1.name) == .orderedAscending }
    }

    // ---------------------------------------------------------------- sync

    func sync(manual: Bool = false) async {
        guard isConfigured else {
            if manual { status = "Sign in to cloud sync first." }
            return
        }
        guard !isSyncing else { return }

        isSyncing = true
        defer { isSyncing = false }

        do {
            if manual || status.isEmpty { status = "Syncing..." }

            let client = FirebaseClient(
                projectId: projectId.trimmingCharacters(in: .whitespacesAndNewlines),
                apiKey: apiKey.trimmingCharacters(in: .whitespacesAndNewlines),
                uid: uid,
                refreshToken: refreshToken
            )

            let remote = try await client.downloadGames()
            let state = store.loadState()
            let plan = CloudSyncEngine.plan(local: games, remote: remote, state: state, now: Date())

            for write in plan.pushGames {
                let doc = CloudGameDoc(
                    gameId: write.game.id,
                    data: CloudSyncEngine.serialize(write.game),
                    updatedAtMs: write.updatedAtMs,
                    deleted: false
                )
                try await client.writeDoc(doc)
            }

            for delete in plan.pushDeletes {
                let doc = CloudGameDoc(gameId: delete.id, data: "", updatedAtMs: delete.updatedAtMs, deleted: true)
                try await client.writeDoc(doc)
            }

            store.saveState(plan.nextState)

            if plan.localChanged {
                games = sortGames(plan.mergedGames)
                store.saveGames(games)
            }

            lastSyncText = "Last sync: \(Self.displayDate(Date()))"
            status = Self.summary(plan)
        } catch {
            status = error.localizedDescription
        }
    }

    private func noteLocalChange() {
        debounceTask?.cancel()
        guard isConfigured else { return }
        debounceTask = Task { [weak self] in
            try? await Task.sleep(nanoseconds: 2_000_000_000)
            guard !Task.isCancelled else { return }
            await self?.sync()
        }
    }

    private static func summary(_ plan: CloudSyncPlan) -> String {
        var parts: [String] = []
        let sent = plan.pushGames.count + plan.pushDeletes.count
        let received = plan.pullGames.count + plan.pullDeletes.count
        if sent > 0 { parts.append("\(sent) sent") }
        if received > 0 { parts.append("\(received) received") }
        if !plan.conflicts.isEmpty {
            let names = plan.conflicts.prefix(3).joined(separator: ", ")
            parts.append("\(plan.conflicts.count) conflict(s) kept this phone copy: \(names)")
        }
        return parts.isEmpty ? "Cloud sync done. Everything is up to date." : "Cloud sync done: \(parts.joined(separator: " · "))."
    }

    private static func displayDate(_ date: Date) -> String {
        let formatter = DateFormatter()
        formatter.dateStyle = .medium
        formatter.timeStyle = .short
        return formatter.string(from: date)
    }
}
