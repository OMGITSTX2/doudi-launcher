package com.doudi.tracker

import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import java.util.TimeZone
import java.util.UUID

object CloudDate {
    private fun isoFormatter(fractional: Boolean): SimpleDateFormat {
        val f = SimpleDateFormat(if (fractional) "yyyy-MM-dd'T'HH:mm:ss.SSSXXX" else "yyyy-MM-dd'T'HH:mm:ssXXX", Locale.US)
        f.timeZone = TimeZone.getTimeZone("UTC")
        return f
    }

    fun parse(text: String): Date? {
        var cleaned = text
        val dot = cleaned.indexOf('.')
        if (dot >= 0) {
            var end = dot + 1
            while (end < cleaned.length && cleaned[end].isDigit()) end++
            val digits = cleaned.substring(dot + 1, end)
            val kept = digits.take(3).padEnd(3, '0')
            cleaned = cleaned.substring(0, dot) + "." + kept + cleaned.substring(end)
        }
        return try { isoFormatter(true).parse(cleaned) } catch (e: Exception) {
            try { isoFormatter(false).parse(text) } catch (e2: Exception) { null }
        }
    }

    fun format(date: Date): String {
        return isoFormatter(true).format(date)
    }

    fun ms(date: Date): Long = date.time

    fun fromMs(value: Long): Date = Date(value)
}

data class JournalNote(
    var date: Date,
    var text: String,
    var spoiler: Boolean
) {
    fun toJson(): JSONValue = JSONValue.Obj(linkedMapOf(
        "date" to JSONValue.Str(CloudDate.format(date)),
        "text" to JSONValue.Str(text),
        "spoiler" to JSONValue.Bool(spoiler)
    ))

    val key: String get() = "${CloudDate.ms(date)}|$text"

    companion object {
        fun fromJson(value: JSONValue): JournalNote? {
            val obj = value.objectValue ?: return null
            val dateText = obj["date"]?.stringValue ?: return null
            val date = CloudDate.parse(dateText) ?: return null
            return JournalNote(date, obj["text"]?.stringValue ?: "", obj["spoiler"]?.boolValue ?: false)
        }
    }
}

class GameRecord {
    private var rawText: String? = null
    var fields: MutableMap<String, JSONValue> = linkedMapOf()

    val id: String
        get() = fields["id"]?.stringValue ?: ""
    fun setId(value: String) {
        if ((fields["id"]?.stringValue ?: "") == value) return
        fields["id"] = JSONValue.Str(value)
        rawText = null
    }

    constructor(id: String, fields: Map<String, JSONValue>) {
        val copy = linkedMapOf<String, JSONValue>()
        copy.putAll(fields)
        copy["id"] = JSONValue.Str(id)
        this.fields = copy
        this.rawText = null
    }

    constructor(dataText: String) {
        val v = JSONValue.parse(dataText) ?: return
        val obj = v.objectValue ?: return
        val id = obj["id"]?.stringValue
        if (id.isNullOrEmpty()) return
        val copy = linkedMapOf<String, JSONValue>()
        copy.putAll(obj)
        if (copy["completionStatus"]?.stringValue == null) copy["completionStatus"] = JSONValue.Str("Not Played")
        this.fields = copy
        this.rawText = dataText
    }

    // convenience to detect parse failure: fields empty & no id
    val isValid: Boolean get() = (fields["id"]?.stringValue?.isNotEmpty() == true)

    companion object {
        fun newGame(name: String, now: Date): GameRecord {
            val stamp = CloudDate.format(now)
            val id = UUID.randomUUID().toString().replace("-", "").lowercase()
            val g = GameRecord(id, linkedMapOf(
                "name" to JSONValue.Str(if (name.isBlank()) "New game" else name),
                "description" to JSONValue.Str(""),
                "notes" to JSONValue.Str(""),
                "completionStatus" to JSONValue.Str("Not Played"),
                "favorite" to JSONValue.Bool(false),
                "hidden" to JSONValue.Bool(false),
                "playtimeSeconds" to JSONValue.Number(0.0),
                "playCount" to JSONValue.Number(0.0),
                "genres" to JSONValue.strings(emptyList()),
                "tags" to JSONValue.strings(emptyList()),
                "collections" to JSONValue.strings(emptyList()),
                "platforms" to JSONValue.strings(emptyList()),
                "journal" to JSONValue.Arr(emptyList()),
                "sessions" to JSONValue.Arr(emptyList()),
                "backlogColumn" to JSONValue.Str(""),
                "added" to JSONValue.Str(stamp),
                "modified" to JSONValue.Str(stamp)
            ))
            return g
        }
    }

    fun dataText(): String {
        rawText?.let { return it }
        return JSONValue.Obj(fields).dataText() // sorted keys via serialize
    }

    private fun setField(key: String, value: JSONValue) {
        fields[key] = value
        rawText = null
    }

    var name: String
        get() = fields["name"]?.stringValue ?: ""
        set(v) { setField("name", JSONValue.Str(v)) }

    var gameDescription: String
        get() = fields["description"]?.stringValue ?: ""
        set(v) { setField("description", JSONValue.Str(v)) }

    var notes: String
        get() = fields["notes"]?.stringValue ?: ""
        set(v) { setField("notes", JSONValue.Str(v)) }

    var completionStatus: String
        get() = fields["completionStatus"]?.stringValue ?: "Not Played"
        set(v) { setField("completionStatus", JSONValue.Str(v)) }

    var favorite: Boolean
        get() = fields["favorite"]?.boolValue ?: false
        set(v) { setField("favorite", JSONValue.Bool(v)) }

    var backlogColumn: String
        get() = fields["backlogColumn"]?.stringValue ?: ""
        set(v) { setField("backlogColumn", JSONValue.Str(v)) }

    var userScore: Int?
        get() = fields["userScore"]?.intValue
        set(v) {
            if (v != null) setField("userScore", JSONValue.Number(v.toDouble()))
            else setField("userScore", JSONValue.Null)
        }

    var playtimeSeconds: Int
        get() = fields["playtimeSeconds"]?.intValue ?: 0
        set(v) { setField("playtimeSeconds", JSONValue.Number(v.toDouble())) }

    var playCount: Int
        get() = fields["playCount"]?.intValue ?: 0
        set(v) { setField("playCount", JSONValue.Number(v.toDouble())) }

    var added: Date?
        get() = fields["added"]?.stringValue?.let { CloudDate.parse(it) }
        set(v) { setField("added", if (v != null) JSONValue.Str(CloudDate.format(v)) else JSONValue.Null) }

    var modified: Date?
        get() = fields["modified"]?.stringValue?.let { CloudDate.parse(it) }
        set(v) { setField("modified", if (v != null) JSONValue.Str(CloudDate.format(v)) else JSONValue.Null) }

    var lastPlayed: Date?
        get() = fields["lastPlayed"]?.stringValue?.let { CloudDate.parse(it) }
        set(v) { setField("lastPlayed", if (v != null) JSONValue.Str(CloudDate.format(v)) else JSONValue.Null) }

    var genres: List<String>
        get() = fields["genres"]?.stringsValue ?: emptyList()
        set(v) { setField("genres", JSONValue.strings(v)) }

    var tags: List<String>
        get() = fields["tags"]?.stringsValue ?: emptyList()
        set(v) { setField("tags", JSONValue.strings(v)) }

    var collections: List<String>
        get() = fields["collections"]?.stringsValue ?: emptyList()
        set(v) { setField("collections", JSONValue.strings(v)) }

    var journal: List<JournalNote>
        get() = (fields["journal"]?.arrayValue ?: emptyList()).mapNotNull { JournalNote.fromJson(it) }
        set(v) { setField("journal", JSONValue.Arr(v.map { it.toJson() })) }

    var sessions: List<JSONValue>
        get() = fields["sessions"]?.arrayValue ?: emptyList()
        set(v) { setField("sessions", JSONValue.Arr(v)) }
}
