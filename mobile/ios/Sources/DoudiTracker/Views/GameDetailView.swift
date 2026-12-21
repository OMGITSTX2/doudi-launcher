import SwiftUI

struct GameDetailView: View {
    let gameId: String
    @EnvironmentObject private var model: AppModel

    var body: some View {
        if let game = model.game(id: gameId) {
            GameEditorView(game: game)
        } else {
            ContentUnavailableView(
                "Game removed",
                systemImage: "trash",
                description: Text("The game was deleted on another device or on this phone.")
            )
        }
    }
}

struct GameEditorView: View {
    @EnvironmentObject private var model: AppModel
    @Environment(\.dismiss) private var dismiss

    let game: GameRecord

    @State private var name: String
    @State private var status: String
    @State private var favorite: Bool
    @State private var scoreText: String
    @State private var backlog: String
    @State private var gameDescription: String
    @State private var notes: String
    @State private var genres: String
    @State private var tags: String
    @State private var collections: String
    @State private var journal: [JournalNote]
    @State private var newNote: String
    @State private var newNoteSpoiler: Bool
    @State private var saved = false

    private let statuses = ["Not Played", "Playing", "Played", "Completed", "Abandoned", "On Hold", "Plan to Play"]
    private let backlogColumns = ["", "Now", "Next", "Later", "Done"]

    init(game: GameRecord) {
        self.game = game
        _name = State(initialValue: game.name)
        _status = State(initialValue: game.completionStatus)
        _favorite = State(initialValue: game.favorite)
        _scoreText = State(initialValue: game.userScore.map { String($0) } ?? "")
        _backlog = State(initialValue: game.backlogColumn)
        _gameDescription = State(initialValue: game.gameDescription)
        _notes = State(initialValue: game.notes)
        _genres = State(initialValue: game.genres.joined(separator: ", "))
        _tags = State(initialValue: game.tags.joined(separator: ", "))
        _collections = State(initialValue: game.collections.joined(separator: ", "))
        _journal = State(initialValue: game.journal)
        _newNote = State(initialValue: "")
        _newNoteSpoiler = State(initialValue: false)
    }

    var body: some View {
        Form {
            Section("Status") {
                Picker("Status", selection: $status) {
                    ForEach(statuses, id: \.self) { Text($0).tag($0) }
                }
                Toggle("Favorite", isOn: $favorite)
                TextField("Score (0-100, empty for none)", text: $scoreText)
                    .keyboardType(.numberPad)
                Picker("Backlog column", selection: $backlog) {
                    ForEach(backlogColumns, id: \.self) { column in
                        Text(column.isEmpty ? "None" : column).tag(column)
                    }
                }
            }

            Section("Info") {
                TextField("Name", text: $name)
                TextField("Description", text: $gameDescription, axis: .vertical)
                TextField("Genres (comma separated)", text: $genres)
                TextField("Tags (comma separated)", text: $tags)
                TextField("Collections (comma separated)", text: $collections)
            }

            Section("Notes") {
                TextEditor(text: $notes)
                    .frame(minHeight: 100)
            }

            Section("Journal") {
                ForEach(journal.indices, id: \.self) { index in
                    let note = journal[index]
                    VStack(alignment: .leading, spacing: 2) {
                        Text(Self.noteDate(note.date))
                            .font(.caption)
                            .foregroundStyle(.secondary)
                        Text(note.spoiler ? "Spoiler: \(note.text)" : note.text)
                    }
                }
                .onDelete(perform: deleteNote)

                HStack {
                    TextField("New journal note", text: $newNote)
                    Button("Add") { addNote() }
                        .disabled(newNote.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty)
                }
                Toggle("New note is a spoiler", isOn: $newNoteSpoiler)
            }

            Section("Play time (tracked on the PC)") {
                LabeledContent("Play time", value: Self.playtimeText(game.playtimeSeconds))
                LabeledContent("Play count", value: "\(game.playCount)")
                LabeledContent("Last played", value: game.lastPlayed.map { Self.noteDate($0) } ?? "Never")
            }

            Section {
                Button("Save changes") { save() }
                    .disabled(name.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty)
                if saved {
                    Text("Saved. Sync starts in a moment.")
                        .font(.footnote)
                        .foregroundStyle(.secondary)
                }
                Button("Delete game", role: .destructive) {
                    model.deleteGame(id: game.id)
                    dismiss()
                }
            }
        }
        .navigationTitle(game.name.isEmpty ? "Game" : game.name)
        .navigationBarTitleDisplayMode(.inline)
    }

    private func addNote() {
        let text = newNote.trimmingCharacters(in: .whitespacesAndNewlines)
        if text.isEmpty { return }
        journal.insert(JournalNote(date: Date(), text: text, spoiler: newNoteSpoiler), at: 0)
        newNote = ""
        newNoteSpoiler = false
        saved = false
    }

    private func deleteNote(at offsets: IndexSet) {
        journal.remove(atOffsets: offsets)
        saved = false
    }

    private func save() {
        var updated = game
        updated.name = name.trimmingCharacters(in: .whitespacesAndNewlines)
        updated.completionStatus = statuses.contains(status) ? status : "Not Played"
        updated.favorite = favorite

        let trimmedScore = scoreText.trimmingCharacters(in: .whitespacesAndNewlines)
        if trimmedScore.isEmpty {
            updated.userScore = nil
        } else if let value = Int(trimmedScore) {
            updated.userScore = min(100, max(0, value))
        }

        updated.backlogColumn = backlog
        updated.gameDescription = gameDescription
        updated.notes = notes
        updated.genres = Self.list(genres)
        updated.tags = Self.list(tags)
        updated.collections = Self.list(collections)
        updated.journal = journal.sorted { $0.date > $1.date }

        model.saveGame(updated)
        saved = true
    }

    private static func list(_ text: String) -> [String] {
        text.split(separator: ",")
            .map { $0.trimmingCharacters(in: .whitespacesAndNewlines) }
            .filter { !$0.isEmpty }
    }

    private static func noteDate(_ date: Date) -> String {
        let formatter = DateFormatter()
        formatter.dateStyle = .medium
        formatter.timeStyle = .short
        return formatter.string(from: date)
    }

    private static func playtimeText(_ seconds: Int) -> String {
        if seconds <= 0 { return "Not played yet" }
        let hours = seconds / 3600
        let minutes = (seconds % 3600) / 60
        if hours > 0 { return "\(hours) h \(minutes) min" }
        if minutes > 0 { return "\(minutes) min" }
        return "\(seconds) s"
    }
}
