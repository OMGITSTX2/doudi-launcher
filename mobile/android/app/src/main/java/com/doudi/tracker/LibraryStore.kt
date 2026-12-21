package com.doudi.tracker

import android.content.Context
import org.json.JSONArray
import org.json.JSONObject
import java.io.File

data class StoredLibrary(var games: MutableList<String> = mutableListOf())

class LibraryStore(context: Context) {
    private val folder: File = File(context.filesDir, "DoudiTracker").apply { mkdirs() }
    private val libraryFile: File = File(folder, "library.json")
    private val stateFile: File = File(folder, "sync-state.json")

    fun loadGames(): List<GameRecord> {
        if (!libraryFile.exists()) return emptyList()
        return try {
            val text = libraryFile.readText()
            val json = JSONObject(text)
            val arr = json.optJSONArray("games") ?: JSONArray()
            val list = mutableListOf<GameRecord>()
            for (i in 0 until arr.length()) {
                val t = arr.optString(i)
                if (t.isNotEmpty()) {
                    val g = GameRecord(t)
                    if (g.id.isNotEmpty()) list.add(g)
                }
            }
            list
        } catch (e: Exception) { emptyList() }
    }

    fun saveGames(games: List<GameRecord>) {
        try {
            val arr = JSONArray()
            for (g in games) arr.put(g.dataText())
            val json = JSONObject().put("games", arr)
            libraryFile.writeText(json.toString(2))
        } catch (e: Exception) { }
    }

    fun loadState(): CloudSyncState {
        if (!stateFile.exists()) return CloudSyncState()
        return try {
            val text = stateFile.readText()
            val json = JSONObject(text)
            val state = CloudSyncState()
            state.lastSyncUtc = if (json.has("lastSyncUtc") && !json.isNull("lastSyncUtc")) json.optString("lastSyncUtc") else null
            val gamesObj = json.optJSONObject("games")
            if (gamesObj != null) {
                val keys = gamesObj.keys()
                while (keys.hasNext()) {
                    val k = keys.next()
                    val v = gamesObj.optJSONObject(k)
                    val mark = CloudSyncMark()
                    if (v != null) {
                        mark.hash = v.optString("hash", "")
                        mark.updatedAtMs = v.optLong("updatedAtMs", 0L)
                    }
                    state.games[k] = mark
                }
            }
            state
        } catch (e: Exception) { CloudSyncState() }
    }

    fun saveState(state: CloudSyncState) {
        try {
            val gamesObj = JSONObject()
            for ((k, v) in state.games) {
                gamesObj.put(k, JSONObject().put("hash", v.hash).put("updatedAtMs", v.updatedAtMs))
            }
            val json = JSONObject()
            if (state.lastSyncUtc != null) json.put("lastSyncUtc", state.lastSyncUtc) else json.put("lastSyncUtc", JSONObject.NULL)
            json.put("games", gamesObj)
            stateFile.writeText(json.toString(2))
        } catch (e: Exception) { }
    }
}
