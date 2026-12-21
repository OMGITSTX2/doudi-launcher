import Foundation

/// Local library file. The game JSON texts are stored exactly as received, so the
/// sync hash stays the same between runs.
struct StoredLibrary: Codable, Sendable {
    var games: [String] = []
}

final class LibraryStore {
    private let folder: URL
    private let libraryFile: URL
    private let stateFile: URL

    init() {
        let base = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first
            ?? URL(fileURLWithPath: NSTemporaryDirectory(), isDirectory: true)
        folder = base.appendingPathComponent("DoudiTracker", isDirectory: true)
        libraryFile = folder.appendingPathComponent("library.json")
        stateFile = folder.appendingPathComponent("sync-state.json")
        try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    }

    func loadGames() -> [GameRecord] {
        guard let data = try? Data(contentsOf: libraryFile),
              let stored = try? JSONDecoder().decode(StoredLibrary.self, from: data) else { return [] }
        return stored.games.compactMap { GameRecord(dataText: $0) }
    }

    func saveGames(_ games: [GameRecord]) {
        let stored = StoredLibrary(games: games.map { $0.dataText() })
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.prettyPrinted, .sortedKeys]
        if let data = try? encoder.encode(stored) {
            try? data.write(to: libraryFile, options: .atomic)
        }
    }

    func loadState() -> CloudSyncState {
        guard let data = try? Data(contentsOf: stateFile),
              let state = try? JSONDecoder().decode(CloudSyncState.self, from: data) else { return CloudSyncState() }
        return state
    }

    func saveState(_ state: CloudSyncState) {
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.prettyPrinted, .sortedKeys]
        if let data = try? encoder.encode(state) {
            try? data.write(to: stateFile, options: .atomic)
        }
    }
}
