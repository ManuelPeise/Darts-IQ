package de.dartsiq.dartvision.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.OutlinedButton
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
import de.dartsiq.dartvision.connection.ConnectionState
import de.dartsiq.dartvision.detection.ThrowUiState

/**
 * Anzeige mit gekoppeltem Board: nur Zustand und erkannte Darts. Gezählt und korrigiert wird am Board,
 * denn jede Berührung verschiebt die Kamera.
 */
@Composable
fun SensorScreen(
    throws: ThrowUiState,
    connection: ConnectionInfo,
    statusText: String,
    statusOk: Boolean,
    /** Auffälliger Hinweis, solange nicht erkannt wird, sonst null. */
    notice: String?,
    paused: Boolean,
    onPause: () -> Unit,
    onResume: () -> Unit,
    onNewRound: () -> Unit,
    setupLabel: String,
    onSetup: () -> Unit,
    onShareDiagnostics: () -> Unit,
) {
    val online = connection.state == ConnectionState.CONNECTED
    Column(
        Modifier.fillMaxSize().background(Color.Black).safeDrawingPadding().padding(20.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        StatusLine(online, "${connection.boardName} · ${connection.state.text}")
        Spacer(Modifier.height(6.dp))
        StatusLine(statusOk && !paused, if (paused) "Pausiert – es wird nichts gezählt" else statusText)

        Column(
            Modifier.weight(1f).fillMaxWidth(),
            horizontalAlignment = Alignment.CenterHorizontally,
            verticalArrangement = Arrangement.Center,
        ) {
            val darts = ScoreboardState.fromRound(throws).roundDarts
            val hint = when {
                notice != null && !paused -> notice
                connection.state == ConnectionState.REJECTED -> "Das Board kennt diese Kamera nicht mehr. Bitte neu koppeln."
                online && !connection.isGameOpen -> "Am Board ist kein Spiel geöffnet."
                else -> null
            }
            Text(
                if (darts.isEmpty()) "–" else darts.joinToString("   ") { it.label },
                color = if (darts.isEmpty()) Color.DarkGray else Color.White,
                fontSize = 44.sp,
                lineHeight = 52.sp,
                fontWeight = FontWeight.SemiBold,
                textAlign = TextAlign.Center,
            )
            Spacer(Modifier.height(16.dp))
            Text(
                hint ?: "Korrigiert wird am Board. Die Ansagen kommen von hier.",
                color = if (hint != null) Warning else Color.Gray,
                fontSize = if (hint != null) 20.sp else 15.sp,
                textAlign = TextAlign.Center,
            )
        }

        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            OutlinedButton(onClick = onNewRound, enabled = !paused && notice == null, modifier = Modifier.weight(1f)) {
                Text("Scheibe leer", fontSize = 13.sp, maxLines = 1)
            }
            OutlinedButton(onClick = if (paused) onResume else onPause, modifier = Modifier.weight(1f)) {
                Text(if (paused) "Fortsetzen" else "Pause", fontSize = 13.sp, maxLines = 1)
            }
        }
        if (paused) {
            Row {
                TextButton(onClick = onSetup) { Text(setupLabel) }
                TextButton(onClick = onShareDiagnostics) { Text("Diagnose teilen") }
            }
        }
    }
}

@Composable
private fun StatusLine(ok: Boolean, text: String) {
    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
        Box(Modifier.size(10.dp).clip(CircleShape).background(if (ok) Accent else Warning))
        Spacer(Modifier.width(8.dp))
        Text(text, color = Color.White, fontSize = 15.sp)
    }
}
