package com.doudi.tracker

import android.app.Application
import android.content.Context
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

class AppModel(app: Application) : AndroidViewModel(app) {
    private val context: Context = app.applicationContext
    private val store = LibraryStore(context)
    private val prefs = context.getSharedPreferences("doudi", Context.MODE_PRIVATE)

    var games by mutableStateOf(listOf<GameRecord>())
        private set
    var status by mutableStateOf("")
    var isSyncing by mutableStateOf(false)
    var isConfigured by mutableStateOf(false)
    var accountEmail by mutableStateOf("")
    var lastSyncText by mutableStateOf("Not synced yet")

    private var debounceJob: Job? = null
    private var autoJob: Job? = null

    val projectId: String get() = prefs.getString("cloudProjectId", "") ?: ""
    val apiKey: String get() = prefs.getString("cloudApiKey", "") ?: ""
    val uid: String get() = prefs.getString("cloudUid", "") ?: ""
    val refreshToken: String get() = prefs.getString("cloudRefreshToken", "") ?: ""
    val email: String get() = prefs.getString("cloudEmail", "") ?: ""

    init {
        reload()
        refreshConfigured()
        start()
    }

    fun start() {
        if (autoJob != null) return
        autoJob = viewModelScope.launch {
            while (true) {
                delay(300_000)
                sync()
            }
        }
    }

    fun reload() {
        games = sortGames(store.loadGames())
        val text = store.loadState().lastSyncUtc
        val date = text?.let { CloudDate.parse(it) }
        lastSyncText = if (date != null) "Last sync: ${displayDate(date)}" else "Not synced yet"
    }

    fun refreshConfigured() {
        isConfigured = projectId.isNotEmpty() && apiKey.isNotEmpty() && uid.isNotEmpty() && refreshToken.isNotEmpty()
        accountEmail = email
    }

    fun game(id: String): GameRecord? = games.firstOrNull { it.id == id }

    fun saveSettings(projectId: String, apiKey: String) {
        prefs.edit().putString("cloudProjectId", projectId.trim()).putString("cloudApiKey", apiKey.trim()).apply()
        refreshConfigured()
    }

    suspend fun createAccount(email: String, password: String): Boolean = authenticate(true, email, password)
    suspend fun signIn(email: String, password: String): Boolean = authenticate(false, email, password)

    private suspend fun authenticate(signUp: Boolean, email: String, password: String): Boolean {
        if (projectId.isEmpty()) { status = "Type the cloud project id first."; return false }
        if (apiKey.isEmpty()) { status = "Type the cloud project Web API key first."; return false }
        return try {
            status = "Connecting..."
            val account = if (signUp) FirebaseClient.createAccount(apiKey, email, password) else FirebaseClient.signIn(apiKey, email, password)
            prefs.edit().putString("cloudUid", account.uid).putString("cloudRefreshToken", account.refreshToken).putString("cloudEmail", account.email).apply()
            refreshConfigured()
            status = "Signed in as ${account.email}."
            sync()
            true
        } catch (e: Exception) {
            status = e.message ?: "Error"
            false
        }
    }

    fun signOut() {
        debounceJob?.cancel()
        prefs.edit().remove("cloudUid").remove("cloudRefreshToken").remove("cloudEmail").apply()
        refreshConfigured()
        status = "Signed out."
    }

    fun addGame(name: String): String {
        val trimmed = name.trim()
        val game = GameRecord.newGame(if (trimmed.isEmpty()) "New game" else trimmed, Date())
        val list = games.toMutableList()
        list.add(game)
        games = sortGames(list)
        store.saveGames(games)
        noteLocalChange()
        return game.id
    }

    fun saveGame(game: GameRecord) {
        game.modified = Date()
        val list = games.toMutableList()
        val idx = list.indexOfFirst { it.id == game.id }
        if (idx >= 0) list[idx] = game else list.add(game)
        games = sortGames(list)
        store.saveGames(games)
        noteLocalChange()
    }

    fun deleteGame(id: String) {
        games = games.filter { it.id != id }
        store.saveGames(games)
        noteLocalChange()
    }

    private fun sortGames(list: List<GameRecord>): List<GameRecord> =
        list.sortedBy { it.name.lowercase() }

    suspend fun sync(manual: Boolean = false) {
        if (!isConfigured) {
            if (manual) status = "Sign in to cloud sync first."
            return
        }
        if (isSyncing) return
        isSyncing = true
        try {
            if (manual || status.isEmpty()) status = "Syncing..."
            val client = FirebaseClient(projectId.trim(), apiKey.trim(), uid, refreshToken)
            val remote = client.downloadGames()
            val state = store.loadState()
            val plan = CloudSyncEngine.plan(games, remote, state, Date())
            for (w in plan.pushGames) {
                val doc = CloudGameDoc(w.first.id, CloudSyncEngine.serialize(w.first), w.second, false)
                client.writeDoc(doc)
            }
            for (d in plan.pushDeletes) {
                val doc = CloudGameDoc(d.first, "", d.second, true)
                client.writeDoc(doc)
            }
            store.saveState(plan.nextState)
            if (plan.localChanged) {
                games = sortGames(plan.mergedGames)
                store.saveGames(games)
            }
            lastSyncText = "Last sync: ${displayDate(Date())}"
            status = summary(plan)
        } catch (e: Exception) {
            status = e.message ?: "Error"
        } finally {
            isSyncing = false
        }
    }

    private fun noteLocalChange() {
        debounceJob?.cancel()
        if (!isConfigured) return
        debounceJob = viewModelScope.launch {
            delay(2000)
            sync()
        }
    }

    private fun summary(plan: CloudSyncPlan): String {
        val parts = mutableListOf<String>()
        val sent = plan.pushGames.size + plan.pushDeletes.size
        val received = plan.pullGames.size + plan.pullDeletes.size
        if (sent > 0) parts.add("$sent sent")
        if (received > 0) parts.add("$received received")
        if (plan.conflicts.isNotEmpty()) {
            val names = plan.conflicts.take(3).joinToString(", ")
            parts.add("${plan.conflicts.size} conflict(s) kept this phone copy: $names")
        }
        return if (parts.isEmpty()) "Cloud sync done. Everything is up to date." else "Cloud sync done: ${parts.joinToString(" · ")}."
    }

    private fun displayDate(date: Date): String {
        val f = SimpleDateFormat("MMM d, yyyy h:mm a", Locale.getDefault())
        return f.format(date)
    }
}
