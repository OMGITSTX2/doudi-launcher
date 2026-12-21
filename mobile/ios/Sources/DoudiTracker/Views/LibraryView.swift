import SwiftUI

struct LibraryView: View {
    @EnvironmentObject private var model: AppModel
    @State private var search = ""
    @State private var statusFilter = "All"
    @State private var showSettings = false
    @State private var showAdd = false
    @State private var newName = ""

    private let filters = ["All", "Not Played", "Playing", "Played", "Completed", "Abandoned", "On Hold", "Plan to Play"]

    var body: some View {
        List {
            Section {
                ForEach(filtered) { game in
                    NavigationLink(value: game.id) {
                        GameRow(game: game)
                    }
                }
                .onDelete(perform: delete)
            } header: {
                if !model.status.isEmpty {
                    Text(model.status)
                        .font(.footnote)
                        .foregroundStyle(.secondary)
                        .textCase(nil)
                }
            }

            if filtered.isEmpty {
                Text(search.isEmpty && statusFilter == "All" ? "No games yet. Press + to add one." : "No games match.")
                    .foregroundStyle(.secondary)
            }
        }
        .navigationDestination(for: String.self) { id in
            GameDetailView(gameId: id)
        }
        .searchable(text: $search, prompt: "Search games")
        .navigationTitle("Doudi Tracker")
        .toolbar {
            ToolbarItem(placement: .topBarLeading) {
                Menu {
                    Picker("Status", selection: $statusFilter) {
                        ForEach(filters, id: \.self) { Text($0).tag($0) }
                    }
                } label: {
                    Label("Filter", systemImage: "line.3.horizontal.decrease.circle")
                }
            }
            ToolbarItem(placement: .topBarTrailing) {
                Button {
                    showSettings = true
                } label: {
                    Label("Settings", systemImage: "gearshape")
                }
            }
            ToolbarItem(placement: .topBarTrailing) {
                Button {
                    newName = ""
                    showAdd = true
                } label: {
                    Label("Add game", systemImage: "plus")
                }
            }
        }
        .refreshable {
            await model.sync(manual: true)
        }
        .sheet(isPresented: $showSettings) {
            SettingsView()
                .environmentObject(model)
        }
        .alert("Add game", isPresented: $showAdd) {
            TextField("Game name", text: $newName)
            Button("Add") { model.addGame(name: newName) }
            Button("Cancel", role: .cancel) { }
        } message: {
            Text("The game goes to your list and syncs to your PC.")
        }
        .safeAreaInset(edge: .bottom) {
            HStack {
                Button {
                    Task { @MainActor in await model.sync(manual: true) }
                } label: {
                    Label(model.isSyncing ? "Syncing..." : "Sync now", systemImage: "arrow.triangle.2.circlepath")
                }
                .disabled(model.isSyncing)
                Spacer()
                Text(model.lastSyncText)
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }
            .padding(.horizontal)
            .padding(.vertical, 8)
            .background(.bar)
        }
    }

    private var filtered: [GameRecord] {
        model.games.filter { game in
            if statusFilter != "All" && game.completionStatus != statusFilter { return false }
            let text = search.trimmingCharacters(in: .whitespacesAndNewlines)
            if text.isEmpty { return true }
            let lower = text.lowercased()
            return game.name.lowercased().contains(lower) || game.gameDescription.lowercased().contains(lower)
        }
    }

    private func delete(at offsets: IndexSet) {
        let list = filtered
        for index in offsets where index < list.count {
            model.deleteGame(id: list[index].id)
        }
    }
}

struct GameRow: View {
    let game: GameRecord

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack(spacing: 6) {
                Text(game.name)
                    .font(.headline)
                if game.favorite {
                    Image(systemName: "star.fill")
                        .foregroundStyle(.yellow)
                        .font(.caption)
                }
            }
            HStack(spacing: 8) {
                Text(game.completionStatus)
                    .font(.caption)
                    .foregroundStyle(.secondary)
                if game.playtimeSeconds > 0 {
                    Text(Self.playtimeText(game.playtimeSeconds))
                        .font(.caption)
                        .foregroundStyle(.secondary)
                }
                if let score = game.userScore {
                    Text("Score \(score)")
                        .font(.caption)
                        .foregroundStyle(.secondary)
                }
            }
        }
    }

    static func playtimeText(_ seconds: Int) -> String {
        let hours = seconds / 3600
        let minutes = (seconds % 3600) / 60
        if hours > 0 { return "\(hours) h \(minutes) min" }
        if minutes > 0 { return "\(minutes) min" }
        return "\(seconds) s"
    }
}
