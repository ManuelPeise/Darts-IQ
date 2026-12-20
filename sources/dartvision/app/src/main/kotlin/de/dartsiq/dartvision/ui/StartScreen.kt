package de.dartsiq.dartvision.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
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
import de.dartsiq.dartvision.calibration.CalibrationStatus
import de.dartsiq.dartvision.connection.ConnectionInfo
import de.dartsiq.dartvision.flow.AppState
import de.dartsiq.dartvision.flow.ErrorKind

/**
 * Startbildschirm für den Spielbetrieb über dem Kamerabild: ausrichten, Scheibe leeren, auf die Kalibrierung warten.
 * Danach geht es von selbst ins Spiel.
 */
@Composable
fun StartScreen(
    state: AppState,
    calibration: CalibrationStatus,
    versionText: String,
    connection: ConnectionInfo,
    onPair: () -> Unit,
    onUnpair: () -> Unit,
    onRetry: () -> Unit,
    onShareDiagnostics: () -> Unit,
) {
    Box(Modifier.fillMaxSize().safeDrawingPadding().padding(16.dp)) {
        Column(
            Modifier
                .align(Alignment.BottomCenter)
                .fillMaxWidth()
                .clip(RoundedCornerShape(16.dp))
                .background(Panel)
                .padding(20.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            val error = state as? AppState.Error
            val title = when {
                error != null -> error.message
                state is AppState.Initializing -> "Kamera startet …"
                else -> "Bitte Scheibe leeren"
            }
            Text(
                title,
                color = if (error != null) Warning else Color.White,
                fontSize = if (error != null) 18.sp else 24.sp,
                fontWeight = FontWeight.SemiBold,
                textAlign = TextAlign.Center,
            )
            if (state !is AppState.Initializing && error?.kind != ErrorKind.CAMERA) {
                Spacer(Modifier.height(8.dp))
                Text(progressText(calibration, retrying = error != null), color = Color.LightGray, fontSize = 16.sp, textAlign = TextAlign.Center)
            }
            if (error?.kind == ErrorKind.CALIBRATION) {
                Spacer(Modifier.height(16.dp))
                Button(onClick = onRetry) { Text("Erneut versuchen", fontSize = 18.sp) }
            }
            Spacer(Modifier.height(12.dp))
            BoardRow(connection, onPair, onUnpair)
            Text(versionText, color = Color.Gray, fontSize = 11.sp, textAlign = TextAlign.Center)
            TextButton(onClick = onShareDiagnostics) { Text("Diagnose teilen", fontSize = 13.sp) }
        }
    }
}

private fun progressText(status: CalibrationStatus, retrying: Boolean): String = when (status) {
    is CalibrationStatus.Calibrating -> "Scheibe wird vermessen …"
    is CalibrationStatus.Failed -> "Ein neuer Versuch startet gleich von selbst."
    else -> if (retrying) "Neuer Versuch, sobald das Bild ruhig ist …" else "Die Kalibrierung startet, sobald das Bild ruhig ist. Danach geht es von selbst los."
}
