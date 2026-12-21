import Foundation

/// Reads and writes the date text used by the PC (ISO 8601 in UTC).
enum CloudDate {
    static func parse(_ text: String) -> Date? {
        var cleaned = text
        // .NET writes up to 7 fraction digits. Keep 3 of them.
        if let dot = cleaned.firstIndex(of: ".") {
            var end = cleaned.index(after: dot)
            while end < cleaned.endIndex, cleaned[end].isNumber {
                end = cleaned.index(after: end)
            }
            let digits = cleaned[cleaned.index(after: dot)..<end]
            let kept = String(digits.prefix(3)).padding(toLength: 3, withPad: "0", startingAt: 0)
            cleaned = String(cleaned[..<dot]) + "." + kept + String(cleaned[end...])
        }

        let formatter = ISO8601DateFormatter()
        formatter.formatOptions = [.withInternetDateTime, .withFractionalSeconds]
        if let date = formatter.date(from: cleaned) { return date }
        formatter.formatOptions = [.withInternetDateTime]
        return formatter.date(from: text)
    }

    static func format(_ date: Date) -> String {
        let formatter = ISO8601DateFormatter()
        formatter.formatOptions = [.withInternetDateTime, .withFractionalSeconds]
        return formatter.string(from: date)
    }

    static func ms(_ date: Date) -> Int64 {
        Int64((date.timeIntervalSince1970 * 1000).rounded())
    }

    static func fromMs(_ value: Int64) -> Date {
        Date(timeIntervalSince1970: Double(value) / 1000)
    }
}

/// One dated journal note.
struct JournalNote: Equatable, Sendable {
    var date: Date
    var text: String
    var spoiler: Bool

    init(date: Date, text: String, spoiler: Bool) {
        self.date = date
        self.text = text
        self.spoiler = spoiler
    }

    init?(value: JSONValue) {
        guard let object = value.objectValue,
              let dateText = object["date"]?.stringValue,
              let date = CloudDate.parse(dateText) else { return nil }
        self.date = date
        self.text = object["text"]?.stringValue ?? ""
        self.spoiler = object["spoiler"]?.boolValue ?? false
    }

    var json: JSONValue {
        .object([
            "date": .string(CloudDate.format(date)),
            "text": .string(text),
            "spoiler": .bool(spoiler),
        ])
    }

    /// Same note, same key. Used to keep one copy of a note from two devices.
    var key: String {
        "\(CloudDate.ms(date))|\(text)"
    }
}

/// One game from the cloud. `fields` keeps the whole JSON object, so fields that
/// only the Windows launcher uses are kept when the phone edits the game.
struct GameRecord: Equatable, Identifiable, Sendable {
    private var rawText: String?
    var fields: [String: JSONValue]

    var id: String {
        get { fields["id"]?.stringValue ?? "" }
        set { setField("id", .string(newValue)) }
    }

    init(id: String, fields: [String: JSONValue]) {
        var copy = fields
        copy["id"] = .string(id)
        self.fields = copy
        self.rawText = nil
    }

    /// Reads a game from the JSON text stored in the cloud or on this phone.
    init?(dataText: String) {
        guard let data = dataText.data(using: .utf8),
              let value = try? JSONDecoder().decode(JSONValue.self, from: data),
              var object = value.objectValue,
              let id = object["id"]?.stringValue, !id.isEmpty else { return nil }
        if object["completionStatus"]?.stringValue == nil {
            object["completionStatus"] = .string("Not Played")
        }
        self.fields = object
        self.rawText = dataText
    }

    static func newGame(name: String, now: Date) -> GameRecord {
        let stamp = CloudDate.format(now)
        let id = UUID().uuidString.replacingOccurrences(of: "-", with: "").lowercased()
        return GameRecord(id: id, fields: [
            "name": .string(name),
            "description": .string(""),
            "notes": .string(""),
            "completionStatus": .string("Not Played"),
            "favorite": .bool(false),
            "hidden": .bool(false),
            "playtimeSeconds": .number(0),
            "playCount": .number(0),
            "genres": .strings([]),
            "tags": .strings([]),
            "collections": .strings([]),
            "platforms": .strings([]),
            "journal": .array([]),
            "sessions": .array([]),
            "backlogColumn": .string(""),
            "added": .string(stamp),
            "modified": .string(stamp),
        ])
    }

    /// JSON text of the game. The text read from the cloud is kept exactly, so the
    /// sync hash stays the same until the phone edits the game.
    func dataText() -> String {
        if let rawText { return rawText }
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.sortedKeys, .withoutEscapingSlashes]
        guard let data = try? encoder.encode(JSONValue.object(fields)) else { return "{}" }
        return String(data: data, encoding: .utf8) ?? "{}"
    }

    private mutating func setField(_ key: String, _ value: JSONValue) {
        fields[key] = value
        rawText = nil
    }

    mutating func setId(_ value: String) {
        if (fields["id"]?.stringValue ?? "") == value { return }
        setField("id", .string(value))
    }

    // ---------------------------------------------------------------- library fields

    var name: String {
        get { fields["name"]?.stringValue ?? "" }
        set { setField("name", .string(newValue)) }
    }

    var gameDescription: String {
        get { fields["description"]?.stringValue ?? "" }
        set { setField("description", .string(newValue)) }
    }

    var notes: String {
        get { fields["notes"]?.stringValue ?? "" }
        set { setField("notes", .string(newValue)) }
    }

    var completionStatus: String {
        get { fields["completionStatus"]?.stringValue ?? "Not Played" }
        set { setField("completionStatus", .string(newValue)) }
    }

    var favorite: Bool {
        get { fields["favorite"]?.boolValue ?? false }
        set { setField("favorite", .bool(newValue)) }
    }

    var backlogColumn: String {
        get { fields["backlogColumn"]?.stringValue ?? "" }
        set { setField("backlogColumn", .string(newValue)) }
    }

    var userScore: Int? {
        get { fields["userScore"]?.intValue }
        set {
            if let value = newValue {
                setField("userScore", .number(Double(value)))
            } else {
                setField("userScore", .null)
            }
        }
    }

    var playtimeSeconds: Int {
        get { fields["playtimeSeconds"]?.intValue ?? 0 }
        set { setField("playtimeSeconds", .number(Double(newValue))) }
    }

    var playCount: Int {
        get { fields["playCount"]?.intValue ?? 0 }
        set { setField("playCount", .number(Double(newValue))) }
    }

    var added: Date? {
        get { (fields["added"]?.stringValue).flatMap { CloudDate.parse($0) } }
        set { setField("added", dateValue(newValue)) }
    }

    var modified: Date? {
        get { (fields["modified"]?.stringValue).flatMap { CloudDate.parse($0) } }
        set { setField("modified", dateValue(newValue)) }
    }

    var lastPlayed: Date? {
        get { (fields["lastPlayed"]?.stringValue).flatMap { CloudDate.parse($0) } }
        set { setField("lastPlayed", dateValue(newValue)) }
    }

    private func dateValue(_ date: Date?) -> JSONValue {
        if let date { return .string(CloudDate.format(date)) }
        return .null
    }

    var genres: [String] {
        get { fields["genres"]?.stringsValue ?? [] }
        set { setField("genres", .strings(newValue)) }
    }

    var tags: [String] {
        get { fields["tags"]?.stringsValue ?? [] }
        set { setField("tags", .strings(newValue)) }
    }

    var collections: [String] {
        get { fields["collections"]?.stringsValue ?? [] }
        set { setField("collections", .strings(newValue)) }
    }

    var journal: [JournalNote] {
        get { (fields["journal"]?.arrayValue ?? []).compactMap { JournalNote(value: $0) } }
        set { setField("journal", .array(newValue.map { $0.json })) }
    }

    /// Play sessions stay as raw JSON. The phone shows them through play time only.
    var sessions: [JSONValue] {
        get { fields["sessions"]?.arrayValue ?? [] }
        set { setField("sessions", .array(newValue)) }
    }
}
