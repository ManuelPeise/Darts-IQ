package de.dartsiq.dartvision.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Button
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import de.dartsiq.dartvision.connection.ConnectionInfo

/** Ablauf „Mit Board koppeln“. */
sealed interface PairingState {
    data object Off : PairingState

    /** Kamera sucht einen QR-Code; [hint] erklärt, warum der letzte nicht ging. */
    data class Scanning(val hint: String? = null) : PairingState
    data object Connecting : PairingState
}

/** Über dem Kamerabild, solange der QR-Code gesucht wird. */
@Composable
fun PairingOverlay(state: PairingState, onCancel: () -> Unit) {
    Box(Modifier.fillMaxSize().safeDrawingPadding().padding(16.dp)) {
        Column(
            Modifier.align(Alignment.BottomCenter).fillMaxWidth().clip(RoundedCornerShape(16.dp)).background(Panel).padding(20.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            Text(
                if (state is PairingState.Connecting) "Verbindung wird aufgebaut …" else "QR-Code am Board scannen",
                color = Color.White, fontSize = 22.sp, fontWeight = FontWeight.SemiBold, textAlign = TextAlign.Center,
            )
            Spacer(Modifier.height(8.dp))
            val hint = (state as? PairingState.Scanning)?.hint
            Text(
                hint ?: "Am Board unter „Kamera“ auf „Kamera koppeln“ tippen. Erst danach das Handy ins Stativ setzen.",
                color = if (hint != null) Warning else Color.LightGray, fontSize = 15.sp, textAlign = TextAlign.Center,
            )
            TextButton(onClick = onCancel) { Text("Abbrechen") }
        }
    }
}

/** Zeile für Start- und Einrichten-Bildschirm. */
@Composable
fun BoardRow(connection: ConnectionInfo, onPair: () -> Unit, onUnpair: () -> Unit, modifier: Modifier = Modifier) {
    Row(modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
        Text(
            if (connection.isPaired) "${connection.boardName} · ${connection.state.text}" else "Kein Board gekoppelt",
            color = Color.White, fontSize = 14.sp, modifier = Modifier.weight(1f),
        )
        if (connection.isPaired) TextButton(onClick = onUnpair) { Text("Trennen") }
        if (connection.isPaired) TextButton(onClick = onPair) { Text("Neu koppeln") } else Button(onClick = onPair) { Text("Koppeln") }
    }
}
