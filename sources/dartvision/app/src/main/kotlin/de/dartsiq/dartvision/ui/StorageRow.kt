package de.dartsiq.dartvision.ui

import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import de.dartsiq.dartvision.camera.CameraController
import de.dartsiq.dartvision.camera.StoredPhotos
import kotlinx.coroutines.launch
import java.util.Locale

/** Platzbedarf früherer Sitzungen; Löschen nur nach Rückfrage, weil die Fotos Trainingsdaten sind. */
@Composable
fun StorageRow(controller: CameraController) {
    val scope = rememberCoroutineScope()
    var photos by remember { mutableStateOf<StoredPhotos?>(null) }
    var asking by remember { mutableStateOf(false) }
    var deleting by remember { mutableStateOf(false) }
    LaunchedEffect(Unit) { photos = controller.olderPhotos() }

    val stored = photos ?: return
    if (stored.count == 0) return
    val size = "%d Fotos, %.1f GB".format(Locale.GERMANY, stored.count, stored.bytes / 1e9)
    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
        Text(
            "Frühere Sitzungen: $size",
            color = Color.LightGray, style = MaterialTheme.typography.bodySmall, modifier = Modifier.weight(1f),
        )
        TextButton(onClick = { asking = true }, enabled = !deleting) { Text(if (deleting) "Löscht …" else "Löschen") }
    }
    if (asking) {
        AlertDialog(
            onDismissRequest = { asking = false },
            title = { Text("Fotos früherer Sitzungen löschen?") },
            text = { Text("$size werden endgültig vom Handy gelöscht. Kopiere sie vorher auf den PC, wenn du sie noch brauchst. Protokolle und die laufende Sitzung bleiben.") },
            confirmButton = {
                TextButton(onClick = {
                    asking = false
                    deleting = true
                    scope.launch {
                        controller.deleteOlderPhotos()
                        photos = controller.olderPhotos()
                        deleting = false
                    }
                }) { Text("Löschen", color = Danger) }
            },
            dismissButton = { TextButton(onClick = { asking = false }) { Text("Abbrechen") } },
        )
    }
}
