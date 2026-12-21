package com.doudi.tracker

import java.security.MessageDigest
import java.util.Date

data class CloudGameDoc(
    var gameId: String,
    var data: String = "",
    var updatedAtMs: Long = 0,
    var deleted: Boolean = false
)

data class CloudSyncMark(
    var hash: String = "",
    var updatedAtMs: Long = 0
)

data class CloudSyncState(
    var lastSyncUtc: String? = null,
    var games: MutableMap<String, CloudSyncMark> = mutableMapOf()
)

sealed class CloudChange {
    data class Upsert(val gameId: String, val game: GameRecord?, val updatedAtMs: Long) : CloudChange()
    data class Delete(val gameId: String, val updatedAtMs: Long) : CloudChange()
}

data class CloudSyncPlan(
    val pushGames: MutableList<Pair<GameRecord, Long>> = mutableListOf(),
    val pushDeletes: MutableList<Pair<String, Long>> = mutableListOf(),
    val pullGames: MutableList<GameRecord> = mutableListOf(),
    val pullDeletes: MutableList<String> = mutableListOf(),
    val conflicts: MutableList<String> = mutableListOf(),
    val mergedGames: MutableList<GameRecord> = mutableListOf(),
    var nextState: CloudSyncState = CloudSyncState(),
    var localChanged: Boolean = false,
    val changes: MutableList<CloudChange> = mutableListOf(),
    val incoming: MutableList<CloudChange> = mutableListOf()
)

fun <K, V> linkedMapOf(vararg pairs: Pair<K, V>): MutableMap<K, V> = mutableMapOf(*pairs)

object CloudSyncEngine {
    fun hashText(text: String): String {
        val md = MessageDigest.getInstance("SHA-256")
        val bytes = md.digest(text.toByteArray(Charsets.UTF_8))
        return bytes.joinToString("") { "%02x".format(it) }
    }

    fun serialize(game: GameRecord): String = game.dataText()
    fun deserialize(data: String): GameRecord? {
        val g = GameRecord(data)
        return if (g.id.isNotEmpty()) g else null
    }
    fun hash(game: GameRecord): String = hashText(serialize(game))

    fun mergeActivity(winner: GameRecord, loser: GameRecord): GameRecord {
        val r = GameRecord(winner.id, winner.fields.toMap())
        // journal
        val journal = r.journal.toMutableList()
        val journalKeys = journal.map { it.key }.toMutableSet()
        for (note in loser.journal) {
            if (journalKeys.add(note.key)) journal.add(note)
        }
        journal.sortByDescending { it.date.time }
        r.journal = journal

        val sessions = r.sessions.toMutableList()
        val sessionKeys = sessions.map { sessionKey(it) }.toMutableSet()
        var extraSeconds = 0
        for (session in loser.sessions) {
            val k = sessionKey(session)
            if (sessionKeys.add(k)) {
                sessions.add(session)
                extraSeconds += (session.objectValue?.get("seconds")?.intValue ?: 0).coerceAtLeast(0)
            }
        }
        if (extraSeconds > 0) {
            sessions.sortBy { sessionStart(it) }
            r.sessions = sessions
            r.playtimeSeconds = r.playtimeSeconds + extraSeconds
        }
        if (loser.playCount > r.playCount) r.playCount = loser.playCount
        loser.lastPlayed?.let { lp ->
            val cur = r.lastPlayed
            if (cur == null || lp.after(cur)) r.lastPlayed = lp
        }
        return r
    }

    fun plan(local: List<GameRecord>, remote: Map<String, CloudGameDoc>, state: CloudSyncState, now: Date): CloudSyncPlan {
        val nowMs = CloudDate.ms(now)
        val plan = CloudSyncPlan()
        val savedMarks = state.games
        val marks = linkedMapOf<String, CloudSyncMark>()
        val next = CloudSyncState()
        next.lastSyncUtc = CloudDate.format(now)

        fun savedMark(id: String): CloudSyncMark? {
            savedMarks[id]?.let { return it }
            val lower = id.lowercase()
            return savedMarks.entries.firstOrNull { it.key.lowercase() == lower }?.value
        }
        fun remoteDoc(id: String): CloudGameDoc? {
            remote[id]?.let { return it }
            val lower = id.lowercase()
            return remote.entries.firstOrNull { it.key.lowercase() == lower }?.value
        }
        fun isRemoteChanged(doc: CloudGameDoc, mark: CloudSyncMark?): Boolean {
            if (mark == null) return true
            if (doc.updatedAtMs != mark.updatedAtMs) return true
            val remoteHash = if (doc.deleted) "" else hashText(doc.data)
            return remoteHash != mark.hash
        }
        fun localEditMs(game: GameRecord, mark: CloudSyncMark?, nowMs: Long): Long {
            game.modified?.let { return maxOf(CloudDate.ms(it), 0L) }
            if (mark != null) return mark.updatedAtMs
            return nowMs
        }

        val localById = linkedMapOf<String, GameRecord>()
        for (game in local) {
            if (game.id.isEmpty()) continue
            val key = game.id.lowercase()
            if (!localById.containsKey(key)) localById[key] = game
        }

        val merged = local.toMutableList()

        fun replace(game: GameRecord) {
            val key = game.id.lowercase()
            val idx = merged.indexOfFirst { it.id.lowercase() == key }
            if (idx >= 0) merged[idx] = game else merged.add(game)
        }
        fun remove(id: String) {
            val key = id.lowercase()
            merged.removeAll { it.id.lowercase() == key }
        }
        fun applyRemote(doc: CloudGameDoc) {
            if (doc.deleted) {
                remove(doc.gameId)
                plan.pullDeletes.add(doc.gameId)
                plan.localChanged = true
                marks[doc.gameId] = CloudSyncMark(hash = "", updatedAtMs = doc.updatedAtMs)
                return
            }
            val game = deserialize(doc.data) ?: return
            game.setId(doc.gameId)
            replace(game)
            plan.pullGames.add(game)
            plan.localChanged = true
            marks[doc.gameId] = CloudSyncMark(hash = hashText(doc.data), updatedAtMs = doc.updatedAtMs)
        }

        // 1. Games on this phone
        for (game in localById.values) {
            val id = game.id
            val mark = savedMark(id)
            val doc = remoteDoc(id)
            val gameHash = hash(game)
            val localChanged = mark == null || mark.hash != gameHash
            val remoteChanged = doc != null && isRemoteChanged(doc, mark)

            if (!localChanged && !remoteChanged) {
                if (mark != null) marks[id] = mark
                continue
            }
            if (localChanged && !remoteChanged) {
                val pushTime = maxOf(localEditMs(game, mark, nowMs), (doc?.updatedAtMs ?: 0L) + 1)
                plan.pushGames.add(game to pushTime)
                marks[id] = CloudSyncMark(hash = gameHash, updatedAtMs = pushTime)
                continue
            }
            if (!localChanged && remoteChanged) {
                val dv = doc!!
                if (!dv.deleted) {
                    val rg = deserialize(dv.data)
                    if (rg == null) {
                        val pushTime = dv.updatedAtMs + 1
                        plan.pushGames.add(game to pushTime)
                        marks[id] = CloudSyncMark(hash = gameHash, updatedAtMs = pushTime)
                        continue
                    }
                }
                applyRemote(dv)
                continue
            }

            // changed both
            val localTime = localEditMs(game, mark, nowMs)
            val dv = doc!!
            if (dv.deleted) {
                if (localTime > dv.updatedAtMs) {
                    val pushTime = maxOf(localTime, dv.updatedAtMs + 1)
                    plan.pushGames.add(game to pushTime)
                    marks[id] = CloudSyncMark(hash = gameHash, updatedAtMs = pushTime)
                } else {
                    plan.pullDeletes.add(id)
                    plan.localChanged = true
                    remove(id)
                    marks[id] = CloudSyncMark(hash = "", updatedAtMs = dv.updatedAtMs)
                }
                continue
            }
            var remoteGame = deserialize(dv.data)
            if (remoteGame == null) {
                val pushTime = maxOf(localTime, dv.updatedAtMs + 1)
                plan.pushGames.add(game to pushTime)
                marks[id] = CloudSyncMark(hash = gameHash, updatedAtMs = pushTime)
                continue
            }
            remoteGame.setId(doc!!.gameId) // actually id already; use dv.gameId
            remoteGame.setId(dv.gameId)

            if (dv.updatedAtMs > localTime) {
                val combined = mergeActivity(remoteGame, game)
                plan.pullGames.add(combined)
                plan.localChanged = true
                replace(combined)
                marks[id] = CloudSyncMark(hash = hash(combined), updatedAtMs = dv.updatedAtMs)
            } else if (localTime > dv.updatedAtMs) {
                val combined = mergeActivity(game, remoteGame)
                val pushTime = maxOf(localTime, dv.updatedAtMs + 1)
                plan.pushGames.add(combined to pushTime)
                plan.localChanged = true
                replace(combined)
                marks[id] = CloudSyncMark(hash = hash(combined), updatedAtMs = pushTime)
            } else {
                val combined = mergeActivity(game, remoteGame)
                plan.conflicts.add(combined.name)
                val pushTime = dv.updatedAtMs + 1
                plan.pushGames.add(combined to pushTime)
                plan.localChanged = true
                replace(combined)
                marks[id] = CloudSyncMark(hash = hash(combined), updatedAtMs = pushTime)
            }
        }

        // 2. saved but gone now -> delete marker
        for ((id, mark) in savedMarks) {
            if (id.isEmpty() || mark.hash.isEmpty) continue
            if (localById.containsKey(id.lowercase())) continue
            val doc = remoteDoc(id)
            if (doc != null && !doc.deleted && doc.updatedAtMs > nowMs) {
                applyRemote(doc)
                continue
            }
            val deleteTime = maxOf(nowMs, (doc?.updatedAtMs ?: 0L) + 1)
            plan.pushDeletes.add(id to deleteTime)
            marks[id] = CloudSyncMark(hash = "", updatedAtMs = deleteTime)
            remove(id)
        }

        // 3. new from cloud
        for ((id, doc) in remote) {
            if (localById.containsKey(id.lowercase())) continue
            if (savedMark(id) != null) continue
            if (doc.deleted) {
                marks[id] = CloudSyncMark(hash = "", updatedAtMs = doc.updatedAtMs)
                continue
            }
            applyRemote(doc)
        }

        next.games = marks
        plan.mergedGames = merged.toMutableList()
        plan.nextState = next

        for (w in plan.pushGames) {
            plan.changes.add(CloudChange.Upsert(w.first.id, w.first, w.second))
        }
        for (d in plan.pushDeletes) {
            plan.changes.add(CloudChange.Delete(d.first, d.second))
        }
        for (g in plan.pullGames) {
            plan.incoming.add(CloudChange.Upsert(g.id, g, marks[g.id]?.updatedAtMs ?: 0L))
        }
        for (id in plan.pullDeletes) {
            plan.incoming.add(CloudChange.Delete(id, marks[id]?.updatedAtMs ?: 0L))
        }

        return plan
    }

    private fun sessionKey(value: JSONValue): String {
        val o = value.objectValue ?: return ""
        return "${o["start"]?.stringValue ?: ""}|${o["end"]?.stringValue ?: ""}|${o["seconds"]?.intValue ?: 0}"
    }
    private fun sessionStart(value: JSONValue): String = value.objectValue?.get("start")?.stringValue ?: ""
}

fun Date.after(other: Date): Boolean = this.time > other.time
fun Date.before(other: Date): Boolean = this.time < other.time
fun Date.ms2(): Long = this.time
fun String.parseDate2(): Date? = CloudDate.parse(this)
fun Long.toDate3(): Date = Date(this)
fun GameRecord.isValid2(): Boolean = id.isNotEmpty()
fun GameRecord.idLower(): String = id.lowercase()

// mergeActivity uses GameRecord(winner.id, winner.fields.toMap()). GameRecord constructor (id, Map) exists.
// GameRecord.fields is MutableMap; toMap() ok.

// CloudSyncEngine uses game.modified (Date?) property. OK.
// game.setId -> public. OK.
// game.id lowercasing -> use id.lowercase() in engine (done).
// maxOf for Long -> stdlib. OK.
// coerceAtLeast -> stdlib. OK.
