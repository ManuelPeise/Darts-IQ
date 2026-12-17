package de.dartsiq.dartvision.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.AssistChip
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.FilterChip
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import de.dartsiq.dartvision.detection.FieldLabels
import de.dartsiq.dartvision.detection.ThrowEntry
import de.dartsiq.dartvision.detection.ThrowUiState
import de.dartsiq.dartvision.vision.detection.HitStatus

/**
 * Ergebnis der Wurferkennung: Würfe der Runde, Feld groß, bei GESCHÄTZT Auswahl zum Antippen.
 * Jeder Wurf lässt sich antippen und korrigieren; Auswahl und Korrektur werden als Trainingsdaten gespeichert.
 */
@Composable
fun ThrowPanel(
    state: ThrowUiState,
    onConfirm: (image: String, label: String) -> Unit,
    onDartSet: (String) -> Unit,
    onMarkEmpty: () -> Unit,
    modifier: Modifier = Modifier,
) {
    var selected by remember { mutableStateOf<String?>(null) }
    var editing by remember { mutableStateOf<ThrowEntry?>(null) }
    // Standard: letzter Wurf der Runde; offen bleibt ein Wurf, solange er eine Auswahl braucht
    val current = state.round.firstOrNull { it.image == selected } ?: state.round.lastOrNull()

    Column(
        modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(12.dp))
            .background(Panel)
            .padding(12.dp),
    ) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Text(
                "Würfe · ${state.modelName?.let { "Modell $it" } ?: "ohne Modell"}",
                color = Color.LightGray,
                style = MaterialTheme.typography.labelMedium,
                modifier = Modifier.weight(1f),
            )
            if (state.busy) CircularProgressIndicator(Modifier.padding(start = 8.dp).height(16.dp).width(16.dp), strokeWidth = 2.dp)
        }
        Text(state.info, color = Color.LightGray, style = MaterialTheme.typography.bodySmall)
        if (state.round.isNotEmpty()) {
            // Auch nach dem Ziehen, falls die leere Scheibe nicht erkannt wurde (Eingabe über die Spiegelung)
            AssistChip(onClick = onMarkEmpty, label = { Text("Scheibe ist leer (letztes Foto als Leerbild)") })
        }

        if (state.round.isNotEmpty()) {
            Spacer(Modifier.height(6.dp))
            Row(Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                state.round.forEachIndexed { i, e ->
                    FilterChip(
                        selected = e.image == current?.image,
                        onClick = { selected = e.image },
                        label = { Text("${i + 1}: ${e.finalLabel ?: "–"}${if (e.needsChoice) " ?" else ""}") },
                    )
                }
            }
        }

        current?.let { e ->
            Spacer(Modifier.height(6.dp))
            ThrowDetail(e, onPick = { onConfirm(e.image, it) }, onEdit = { editing = e })
        }

        Spacer(Modifier.height(6.dp))
        Row(Modifier.horizontalScroll(rememberScrollState()), verticalAlignment = Alignment.CenterVertically) {
            Text("Darts:", color = Color.LightGray, style = MaterialTheme.typography.bodySmall)
            ThrowUiState.DART_SETS.forEach { set ->
                Spacer(Modifier.width(6.dp))
                FilterChip(selected = state.dartSet == set, onClick = { onDartSet(set) }, label = { Text(set) })
            }
        }
    }

    editing?.let { e ->
        FieldDialog(
            entry = e,
            onDismiss = { editing = null },
            onSave = {
                onConfirm(e.image, it)
                editing = null
            },
        )
    }
}

@Composable
private fun ThrowDetail(e: ThrowEntry, onPick: (String) -> Unit, onEdit: () -> Unit) {
    val r = e.result
    val (color, status) = when {
        e.confirmed != null -> Accent to "vom Spieler festgelegt"
        r == null -> Danger to (e.message ?: "nicht ausgewertet")
        r.status == HitStatus.CONFIRMED -> Accent to "BESTÄTIGT"
        else -> Warning to "GESCHÄTZT – bitte wählen"
    }
    Row(verticalAlignment = Alignment.CenterVertically) {
        Text(
            e.finalLabel ?: "–",
            color = color,
            fontSize = 40.sp,
            fontWeight = FontWeight.Bold,
            modifier = Modifier.clickable(onClick = onEdit),
        )
        Spacer(Modifier.width(12.dp))
        Column(Modifier.weight(1f)) {
            Text(status, color = color, style = MaterialTheme.typography.titleSmall)
            Text(
                listOfNotNull(
                    e.image,
                    e.detection?.modelConfidence?.let { "Modell %.2f".format(java.util.Locale.ROOT, it) },
                    r?.let { "Grenze %.1f mm".format(java.util.Locale.ROOT, it.boundaryMm) },
                    if (e.durationMs > 0) "%.1f s".format(java.util.Locale.ROOT, e.durationMs / 1000.0) else null,
                ).joinToString(" · "),
                color = Color.LightGray,
                style = MaterialTheme.typography.bodySmall,
            )
            r?.notes?.takeIf { it.isNotEmpty() }?.let {
                Text(it.joinToString("; "), color = Color.Gray, style = MaterialTheme.typography.bodySmall, maxLines = 2)
            }
        }
    }
    val choices = r?.choices?.map { it.label }.orEmpty()
    Row(Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
        if (r?.status == HitStatus.ESTIMATED || e.confirmed != null) {
            choices.forEach { label ->
                FilterChip(selected = e.confirmed == label, onClick = { onPick(label) }, label = { Text(label) })
            }
        } else if (r != null) {
            AssistChip(onClick = { onPick(r.field.label) }, label = { Text("${r.field.label} stimmt") })
        }
        AssistChip(onClick = onEdit, label = { Text("Anderes Feld …") })
    }
}

@Composable
private fun FieldDialog(entry: ThrowEntry, onDismiss: () -> Unit, onSave: (String) -> Unit) {
    var text by remember { mutableStateOf(entry.finalLabel ?: "") }
    val normalized = FieldLabels.normalize(text)
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text("Feld für ${entry.image}") },
        text = {
            Column {
                OutlinedTextField(
                    value = text,
                    onValueChange = { text = it },
                    singleLine = true,
                    label = { Text("z. B. T20, D5, S1, SB, DB, Miss") },
                    isError = text.isNotBlank() && normalized == null,
                )
                Spacer(Modifier.height(8.dp))
                TextButton(onClick = { onSave(FieldLabels.NO_DART) }) { Text("Kein neuer Dart / Fehlauslösung") }
            }
        },
        confirmButton = {
            TextButton(enabled = normalized != null, onClick = { normalized?.let(onSave) }) { Text("Speichern") }
        },
        dismissButton = { TextButton(onClick = onDismiss) { Text("Abbrechen") } },
    )
}
