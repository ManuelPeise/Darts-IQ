package de.dartsiq.dartvision.ui

import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.unit.dp
import de.dartsiq.dartvision.calibration.CalibrationUiState
import java.util.Locale

@Composable
fun CalibrationResultDialog(state: CalibrationUiState, onDismiss: () -> Unit) {
    when (state) {
        CalibrationUiState.Idle -> Unit
        is CalibrationUiState.Running -> AlertDialog(
            onDismissRequest = {},
            confirmButton = {},
            title = { Text("Kalibrierung") },
            text = {
                Column {
                    CircularProgressIndicator()
                    Spacer(Modifier.height(12.dp))
                    Text(state.step)
                }
            },
        )
        is CalibrationUiState.Failed -> AlertDialog(
            onDismissRequest = onDismiss,
            confirmButton = { TextButton(onClick = onDismiss) { Text("OK") } },
            title = { Text("Kalibrierung fehlgeschlagen") },
            text = { Text(state.message) },
        )
        is CalibrationUiState.Done -> {
            val c = state.calibration
            AlertDialog(
                onDismissRequest = onDismiss,
                confirmButton = { TextButton(onClick = onDismiss) { Text("Schließen") } },
                title = { Text(if (c.isAcceptable) "Kalibrierung gültig" else "Kalibrierung ungenau – nicht gespeichert") },
                text = {
                    Column(Modifier.verticalScroll(rememberScrollState())) {
                        Image(
                            bitmap = state.preview.asImageBitmap(),
                            contentDescription = "Kalibrierte Scheibe",
                            contentScale = ContentScale.FillWidth,
                            modifier = Modifier.fillMaxWidth(),
                        )
                        Spacer(Modifier.height(8.dp))
                        c.rejectionReason?.let {
                            Text("Grund: $it", color = Warning, style = MaterialTheme.typography.bodyMedium)
                        }
                        state.visibility.warnings.forEach {
                            Text("⚠ $it", color = Warning, style = MaterialTheme.typography.bodyMedium)
                        }
                        Text(
                            String.format(
                                Locale.ROOT,
                                "Auflösung %.1f–%.1f px/mm · Ansicht %.0f %% · Ringe %.0f %% / Drähte %.0f %% gefunden",
                                state.visibility.minPxPerMm, state.visibility.maxPxPerMm, state.visibility.aspect * 100,
                                state.visibility.ringCoverage * 100, state.visibility.wireCoverage * 100,
                            ),
                            style = MaterialTheme.typography.bodySmall,
                        )
                        Text(
                            String.format(
                                Locale.ROOT,
                                "Ringe: %.2f mm (max %.2f, n=%d)\nDrähte: %.2f mm (max %.2f, n=%d)\n" +
                                    "Farben: %d/20 · Ausrichtung %.2f\nTriple-Mitte %.2f mm · Breite T %.1f / D %.1f mm\n" +
                                    "Dauer %d ms · %s%s",
                                c.rings.rmsMm, c.rings.maxMm, c.rings.count,
                                c.wires.rmsMm, c.wires.maxMm, c.wires.count,
                                c.colorAgreement, c.upAlignment,
                                c.profile.tripleCenterMm, c.profile.tripleWidthMm, c.profile.doubleWidthMm,
                                state.durationMs, state.shotName, if (state.saved) " · gespeichert" else "",
                            ),
                            style = MaterialTheme.typography.bodySmall,
                        )
                    }
                },
            )
        }
    }
}
