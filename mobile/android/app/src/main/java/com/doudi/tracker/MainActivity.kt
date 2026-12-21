package com.doudi.tracker

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.viewModels
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier

class MainActivity : ComponentActivity() {
    private val model: AppModel by viewModels()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContent {
            MaterialTheme {
                Surface(modifier = Modifier.fillMaxSize()) {
                    RootScreen(model)
                }
            }
        }
    }
}

@androidx.compose.runtime.Composable
fun RootScreen(model: AppModel) {
    var screen by remember { mutableStateOf(if (model.isConfigured) "library" else "setup") }
    when (screen) {
        "setup" -> SetupScreen(model) { screen = "library" }
        "settings" -> SettingsScreen(model) { screen = "library" }
        "library" -> LibraryScreen(model, onSettings = { screen = "settings" }, onGame = { screen = "game:$it" })
        else -> {
            val id = screen.removePrefix("game:")
            GameScreen(model, id, onBack = { screen = "library" })
        }
    }
}
