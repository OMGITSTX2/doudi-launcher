package com.doudi.tracker

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.launch

@Composable
fun SetupScreen(model: AppModel, onDone: () -> Unit) {
    var projectId by remember { mutableStateOf(model.projectId) }
    var apiKey by remember { mutableStateOf(model.apiKey) }
    var email by remember { mutableStateOf("") }
    var password by remember { mutableStateOf("") }
    val scope = rememberCoroutineScope()
    Column(Modifier.fillMaxSize().padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Text("Cloud sync setup", style = MaterialTheme.typography.titleLarge)
        OutlinedTextField(projectId, { projectId = it }, label = { Text("Project id") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(apiKey, { apiKey = it }, label = { Text("Web API key") }, modifier = Modifier.fillMaxWidth())
        Button(onClick = { model.saveSettings(projectId, apiKey) }) { Text("Save settings") }
        OutlinedTextField(email, { email = it }, label = { Text("Email") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(password, { password = it }, label = { Text("Password") }, visualTransformation = PasswordVisualTransformation(), modifier = Modifier.fillMaxWidth())
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Button(onClick = { scope.launch { if (model.createAccount(email, password)) onDone() } }) { Text("Create account") }
            Button(onClick = { scope.launch { if (model.signIn(email, password)) onDone() } }) { Text("Sign in") }
        }
        if (model.status.isNotEmpty()) Text(model.status)
    }
}

@Composable
fun SettingsScreen(model: AppModel, onBack: () -> Unit) {
    var projectId by remember { mutableStateOf(model.projectId) }
    var apiKey by remember { mutableStateOf(model.apiKey) }
    var email by remember { mutableStateOf("") }
    var password by remember { mutableStateOf("") }
    val scope = rememberCoroutineScope()
    Column(Modifier.fillMaxSize().padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        TextButton(onClick = onBack) { Text("Back") }
        Text("Settings", style = MaterialTheme.typography.titleLarge)
        OutlinedTextField(projectId, { projectId = it }, label = { Text("Project id") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(apiKey, { apiKey = it }, label = { Text("Web API key") }, modifier = Modifier.fillMaxWidth())
        Button(onClick = { model.saveSettings(projectId, apiKey) }) { Text("Save settings") }
        if (model.isConfigured) {
            Text("Signed in as ${model.accountEmail}")
            Text(model.lastSyncText)
            Button(onClick = { scope.launch { model.sync(true) } }) { Text("Sync now") }
            Button(onClick = { model.signOut() }) { Text("Sign out") }
        } else {
            OutlinedTextField(email, { email = it }, label = { Text("Email") }, modifier = Modifier.fillMaxWidth())
            OutlinedTextField(password, { password = it }, label = { Text("Password") }, visualTransformation = PasswordVisualTransformation(), modifier = Modifier.fillMaxWidth())
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Button(onClick = { scope.launch { model.createAccount(email, password) } }) { Text("Create account") }
                Button(onClick = { scope.launch { model.signIn(email, password) } }) { Text("Sign in") }
            }
        }
        if (model.status.isNotEmpty()) Text(model.status)
    }
}

@Composable
fun LibraryScreen(model: AppModel, onSettings: () -> Unit, onGame: (String) -> Unit) {
    var search by remember { mutableStateOf("") }
    var newName by remember { mutableStateOf("") }
    val scope = rememberCoroutineScope()
    val games = model.games.filter { it.name.contains(search, ignoreCase = true) }
    Column(Modifier.fillMaxSize().padding(16.dp)) {
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
            Text("Library", style = MaterialTheme.typography.titleLarge)
            TextButton(onClick = onSettings) { Text("Settings") }
        }
        OutlinedTextField(search, { search = it }, label = { Text("Search") }, modifier = Modifier.fillMaxWidth())
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            OutlinedTextField(newName, { newName = it }, label = { Text("New game") }, modifier = Modifier.weight(1f))
            Button(onClick = { model.addGame(newName); newName = "" }) { Text("Add") }
        }
        Text(model.lastSyncText)
        if (model.isSyncing) Text("Syncing...")
        Button(onClick = { scope.launch { model.sync(true) } }) { Text("Sync now") }
        LazyColumn(Modifier.fillMaxSize()) {
            items(games, key = { it.id }) { g ->
                Card(Modifier.fillMaxWidth().padding(vertical = 4.dp).clickable { onGame(g.id) }) {
                    Column(Modifier.padding(12.dp)) {
                        Text(g.name, style = MaterialTheme.typography.titleMedium)
                        Text("${g.completionStatus} · ${g.playtimeSeconds / 60} min")
                    }
                }
            }
        }
        if (model.status.isNotEmpty()) Text(model.status)
    }
}

@Composable
fun GameScreen(model: AppModel, id: String, onBack: () -> Unit) {
    val game = model.game(id)
    if (game == null) { onBack(); return }
    var name by remember { mutableStateOf(game.name) }
    var notes by remember { mutableStateOf(game.notes) }
    var status by remember { mutableStateOf(game.completionStatus) }
    Column(Modifier.fillMaxSize().padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        TextButton(onClick = onBack) { Text("Back") }
        Text("Edit game", style = MaterialTheme.typography.titleLarge)
        OutlinedTextField(name, { name = it }, label = { Text("Name") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(notes, { notes = it }, label = { Text("Notes") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(status, { status = it }, label = { Text("Status") }, modifier = Modifier.fillMaxWidth())
        Text("Play time: ${game.playtimeSeconds} s (from PC)")
        Button(onClick = {
            val updated = game
            updated.name = name
            updated.notes = notes
            updated.completionStatus = status
            model.saveGame(updated)
        }) { Text("Save") }
        Button(onClick = { model.deleteGame(id); onBack() }) { Text("Delete") }
    }
}
