package de.dartsiq.dartvision.ui

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.detectDragGestures
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.PathEffect
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.drawscope.drawIntoCanvas
import androidx.compose.ui.graphics.nativeCanvas
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.IntSize
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import de.dartsiq.dartvision.detection.FieldLabels
import de.dartsiq.dartvision.detection.ThrowEntry
import de.dartsiq.dartvision.detection.ThrowUiState
import de.dartsiq.dartvision.geometry.BoardDimensions
import de.dartsiq.dartvision.geometry.BoardField
import de.dartsiq.dartvision.geometry.BoardProfile
import de.dartsiq.dartvision.geometry.BoardRing
import de.dartsiq.dartvision.geometry.Point2
import de.dartsiq.dartvision.vision.detection.HitStatus
import kotlin.math.cos
import kotlin.math.min
import kotlin.math.sin

/**
 * Anzeige eines Darts auf dem Spielscreen. Feld, Punkte (BoardField.score), Position und Status stammen aus der
 * Erkennung bzw. aus der Bestätigung/Korrektur des Spielers – der Spielscreen berechnet keine eigenen Punkte.
 */
data class DartView(
    val image: String,
    val label: String,
    val score: Int,
    val boardMm: Point2,
    /** Von der Erkennung bestätigt oder vom Spieler bestätigt/korrigiert. */
    val confirmed: Boolean,
    /** Vom Spieler bestätigt oder korrigiert. */
    val byPlayer: Boolean,
)

/**
 * Spielstand für die Anzeige. Vorerst lokal aus den Würfen der Runde; später liefert ihn das Darts-IQ-Backend
 * (X01, Cricket …) – dann wird nur [remaining]/[modeTitle] befüllt, die Anzeige bleibt gleich.
 */
data class ScoreboardState(
    val modeTitle: String,
    val roundDarts: List<DartView>,
    val roundTotal: Int,
    /** Restpunkte (X01) vom Backend; null, solange keine Spiellogik angebunden ist. */
    val remaining: Int? = null,
) {
    companion object {
        /** Lokale Grundlage: Würfe der aktuellen Runde (seit dem letzten Leerbild), keine eigene X01-Logik. */
        fun fromRound(state: ThrowUiState): ScoreboardState = fromRound(state.round)

        fun fromRound(round: List<ThrowEntry>): ScoreboardState {
            val darts = round.mapNotNull { it.toDartView() }
            return ScoreboardState("Freies Spiel", darts, darts.sumOf { it.score })
        }

        private fun ThrowEntry.toDartView(): DartView? {
            val r = result ?: return null
            val c = confirmed
            if (c == FieldLabels.NO_DART) return null
            val field = c?.let { fieldOfLabel(it) } ?: r.field
            return DartView(
                image = image,
                label = field.label,
                score = field.score,
                boardMm = correctedMm ?: r.boardMm,
                confirmed = c != null || r.status == HitStatus.CONFIRMED,
                byPlayer = c != null,
            )
        }

        /** Feld zu einer Bezeichnung wie „T20“, „SB“, „Miss“ (Umkehrung von BoardField.label). */
        fun fieldOfLabel(label: String): BoardField? = when (val l = FieldLabels.normalize(label)) {
            null -> null
            "Miss" -> BoardField(BoardRing.MISS, 0)
            "SB" -> BoardField(BoardRing.OUTER_BULL, 0)
            "DB" -> BoardField(BoardRing.DOUBLE_BULL, 0)
            else -> {
                val ring = when (l[0]) {
                    'T' -> BoardRing.TRIPLE
                    'D' -> BoardRing.DOUBLE
                    else -> BoardRing.SINGLE
                }
                BoardField(ring, l.substring(1).toInt())
            }
        }
    }
}

private val BoardBlack = Color(0xFF1B1B1B)
private val BoardCream = Color(0xFFE9DFC4)
private val BoardRed = Color(0xFFD9363E)
private val BoardGreen = Color(0xFF2FBF71)
private val WireColor = Color(0xFFB8B8B8)
private val DartBlue = Color(0xFF2A7FFF)
private val Muted = Color(0xFF9AA4AE)

/**
 * Spielscreen: oben die Darts der Aufnahme mit Punkten und Summe, darunter Feld und Status des ausgewählten
 * (standardmäßig letzten) Darts und die Scheibe. Ein Dart lässt sich bestätigen oder korrigieren: Markierung auf der Scheibe verschieben
 * (Feld ergibt sich aus der Lage über BoardField.at mit dem kalibrierten Profil) oder „Kein Dart“.
 */
@Composable
fun GameScreen(
    state: ThrowUiState,
    profile: BoardProfile?,
    statusText: String,
    statusOk: Boolean,
    /** Auffälliger Hinweis, solange nicht gezählt wird (Kalibrierung), sonst null. */
    notice: String?,
    /** Störung, bei der das Spiel weiterläuft (z. B. ein Dart nicht auswertbar), sonst null. */
    warning: String?,
    paused: Boolean,
    onPause: () -> Unit,
    onResume: () -> Unit,
    setupLabel: String,
    onSetup: () -> Unit,
    /** „Scheibe leer“: neue Runde von Hand nach dem Ziehen (Rückfallebene, wenn es nicht erkannt wurde). */
    onNewRound: () -> Unit,
    /** Nur in der Pause angeboten. */
    onShareDiagnostics: () -> Unit,
    /** Bestätigen bzw. korrigieren: Bild, Feld, korrigierte Lage (null = Lage der Erkennung). */
    onConfirm: (image: String, label: String, boardMm: Point2?) -> Unit,
    modifier: Modifier = Modifier,
) {
    val prof = profile ?: BoardProfile.NOMINAL
    val board = ScoreboardState.fromRound(state)
    var selectedImage by remember { mutableStateOf<String?>(null) }
    // Korrektur läuft: Lage der verschobenen Markierung (mm), sonst null
    var editImage by remember { mutableStateOf<String?>(null) }
    var editMm by remember { mutableStateOf<Point2?>(null) }

    val selected = board.roundDarts.firstOrNull { it.image == selectedImage } ?: board.roundDarts.lastOrNull()
    val editing = editImage != null && editMm != null && board.roundDarts.any { it.image == editImage }
    val editField = if (editing) BoardField.at(editMm!!, prof) else null

    Column(
        modifier
            .fillMaxSize()
            .background(Color(0xFF0B0D10))
            .safeDrawingPadding()
            .padding(16.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
            Box(Modifier.size(10.dp).clip(CircleShape).background(if (statusOk) Accent else Warning))
            Spacer(Modifier.width(8.dp))
            Text(if (paused) "Pausiert – es wird nichts gezählt" else statusText, color = Color.White, fontSize = 14.sp, modifier = Modifier.weight(1f))
        }
        Spacer(Modifier.height(6.dp))
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            HeaderButton("Scheibe leer", enabled = !paused && notice == null, onClick = onNewRound)
            HeaderButton(if (paused) "Fortsetzen" else "Pause", onClick = if (paused) onResume else onPause)
            HeaderButton(setupLabel, onClick = onSetup)
        }
        Spacer(Modifier.height(12.dp))
        RoundRow(board, selected?.image) { if (!editing) selectedImage = it }
        if (notice != null && !paused) {
            Spacer(Modifier.height(8.dp))
            Text(
                notice,
                color = Color.Black,
                fontSize = 18.sp,
                fontWeight = FontWeight.SemiBold,
                textAlign = androidx.compose.ui.text.style.TextAlign.Center,
                modifier = Modifier.fillMaxWidth().clip(RoundedCornerShape(12.dp)).background(Warning).padding(12.dp),
            )
        }
        if (warning != null) {
            Text(warning, color = Warning, fontSize = 14.sp, modifier = Modifier.fillMaxWidth().padding(top = 8.dp))
        }
        if (paused) TextButton(onClick = onShareDiagnostics) { Text("Diagnose teilen") }
        Spacer(Modifier.height(8.dp))

        // Ausgewählter Dart (bei Korrektur: Vorschau des neuen Felds mit Punkten)
        val title = when {
            editField != null -> "${editField.label} · ${editField.score}"
            else -> selected?.label ?: "Warte auf Wurf"
        }
        Row(verticalAlignment = Alignment.CenterVertically) {
            Text(title, color = Color.White, fontSize = 32.sp, fontWeight = FontWeight.SemiBold)
            if (!editing && selected != null) {
                Spacer(Modifier.width(12.dp))
                StatusChip(selected)
            }
        }
        Spacer(Modifier.height(8.dp))

        // Bestätigen / Korrigieren
        if (editing) {
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Button(onClick = {
                    onConfirm(editImage!!, editField!!.label, editMm)
                    editImage = null; editMm = null
                }) { Text("Übernehmen") }
                OutlinedButton(onClick = {
                    onConfirm(editImage!!, FieldLabels.NO_DART, null)
                    editImage = null; editMm = null
                }) { Text("Kein Dart") }
                OutlinedButton(onClick = { editImage = null; editMm = null }) { Text("Abbrechen") }
            }
            Text("Markierung auf der Scheibe ziehen oder an die richtige Stelle tippen", color = Muted, fontSize = 13.sp,
                modifier = Modifier.padding(top = 4.dp))
        } else if (selected != null) {
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                if (!selected.confirmed) {
                    Button(
                        onClick = { onConfirm(selected.image, selected.label, null) },
                        colors = ButtonDefaults.buttonColors(containerColor = Accent),
                    ) { Text("Bestätigen") }
                }
                OutlinedButton(onClick = { editImage = selected.image; editMm = selected.boardMm }) { Text("Korrigieren") }
            }
        } else if (state.info.isNotBlank()) {
            Text(state.info, color = Muted, fontSize = 13.sp)
        }
        Spacer(Modifier.height(8.dp))

        Box(Modifier.weight(1f).fillMaxWidth(), contentAlignment = Alignment.Center) {
            DartBoard(
                profile = prof,
                darts = board.roundDarts,
                highlight = (if (editing) editImage else selected?.image),
                editMm = if (editing) editMm else null,
                onEdit = { editMm = it },
                modifier = Modifier.aspectRatio(1f),
            )
        }
    }
}

@Composable
private fun androidx.compose.foundation.layout.RowScope.HeaderButton(text: String, enabled: Boolean = true, onClick: () -> Unit) {
    OutlinedButton(
        onClick = onClick,
        enabled = enabled,
        contentPadding = androidx.compose.foundation.layout.PaddingValues(horizontal = 4.dp),
        modifier = Modifier.weight(1f),
    ) { Text(text, fontSize = 13.sp, maxLines = 1) }
}

@Composable
private fun StatusChip(d: DartView) {
    val (color, text) = when {
        d.byPlayer -> DartBlue to "Bestätigt (Spieler)"
        d.confirmed -> Accent to "Bestätigt"
        else -> Warning to "Geschätzt"
    }
    Text(
        text,
        color = Color.Black,
        fontSize = 16.sp,
        fontWeight = FontWeight.SemiBold,
        modifier = Modifier.clip(RoundedCornerShape(8.dp)).background(color).padding(horizontal = 10.dp, vertical = 4.dp),
    )
}

@Composable
private fun RoundRow(board: ScoreboardState, selectedImage: String?, onSelect: (String) -> Unit) {
    Row(
        Modifier.fillMaxWidth().clip(RoundedCornerShape(12.dp)).background(Panel).padding(12.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        for (i in 0 until 3) {
            val d = board.roundDarts.getOrNull(i)
            val sel = d != null && d.image == selectedImage
            Column(
                Modifier
                    .weight(1f)
                    .clip(RoundedCornerShape(8.dp))
                    .background(if (sel) Color(0xFF26303A) else Color.Transparent)
                    .then(if (d != null) Modifier.clickable { onSelect(d.image) } else Modifier)
                    .padding(vertical = 4.dp),
                horizontalAlignment = Alignment.CenterHorizontally,
            ) {
                DartIcon(
                    filled = d != null,
                    color = if (d == null) Color.Gray else if (d.confirmed) Accent else Warning,
                    modifier = Modifier.padding(vertical = 4.dp).size(width = 44.dp, height = 20.dp),
                )
                Text(
                    d?.label ?: "–",
                    color = if (d == null) Color.Gray else if (d.confirmed) Color.White else Warning,
                    fontSize = 22.sp,
                    fontWeight = FontWeight.SemiBold,
                )
                Text(d?.score?.toString() ?: "", color = Muted, fontSize = 18.sp)
            }
        }
        Column(Modifier.weight(1.2f), horizontalAlignment = Alignment.CenterHorizontally) {
            Text(board.roundTotal.toString(), color = Accent, fontSize = 34.sp, fontWeight = FontWeight.Bold)
            Text(board.remaining?.let { "Rest $it" } ?: "Runde", color = Muted, fontSize = 14.sp)
        }
    }
}

/** Umriss eines Darts, Spitze links; x und y als Anteil der Breite bzw. Höhe. */
private val DART_OUTLINE = floatArrayOf(
    0.02f, 0.50f, 0.26f, 0.44f, 0.30f, 0.34f, 0.56f, 0.34f, 0.59f, 0.44f, 0.71f, 0.44f, 0.80f, 0.08f, 0.98f, 0.08f, 0.91f, 0.50f,
    0.98f, 0.92f, 0.80f, 0.92f, 0.71f, 0.56f, 0.59f, 0.56f, 0.56f, 0.66f, 0.30f, 0.66f, 0.26f, 0.56f,
)

/** Dart der Aufnahme: geworfen gefüllt, noch nicht geworfen nur als Umriss. */
@Composable
private fun DartIcon(filled: Boolean, color: Color, modifier: Modifier = Modifier) {
    Canvas(modifier) {
        val path = androidx.compose.ui.graphics.Path().apply {
            moveTo(DART_OUTLINE[0] * size.width, DART_OUTLINE[1] * size.height)
            for (i in 2 until DART_OUTLINE.size step 2) lineTo(DART_OUTLINE[i] * size.width, DART_OUTLINE[i + 1] * size.height)
            close()
        }
        if (filled) drawPath(path, color) else drawPath(path, color, style = Stroke(1.2.dp.toPx()))
    }
}

/** Umrechnung Scheiben-mm ↔ Pixel der gezeichneten Scheibe (x nach rechts, y nach oben, 20 oben). */
private class BoardMapping(profile: BoardProfile, w: Float, h: Float) {
    val outerMm = profile.doubleOuterMm + 28.0 // Rand für die Zahlen
    val scale = (min(w, h) / 2f) / outerMm.toFloat()
    val c = Offset(w / 2f, h / 2f)
    fun toPx(p: Point2) = Offset(c.x + (p.x * scale).toFloat(), c.y - (p.y * scale).toFloat())
    fun toMm(o: Offset) = Point2(((o.x - c.x) / scale).toDouble(), (-(o.y - c.y) / scale).toDouble())
}

/**
 * Maßstabsgetreue Scheibe aus dem kalibrierten Profil (Bandlagen dieser Scheibe), Darts an ihrer Position in
 * Scheiben-mm. Geschätzte Darts hohl und gestrichelt. Mit [editMm] wird die Korrektur-Markierung gezeichnet und per
 * Ziehen (relativ, damit der Finger sie nicht verdeckt) oder Tippen verschoben.
 */
@Composable
fun DartBoard(
    profile: BoardProfile,
    darts: List<DartView>,
    modifier: Modifier = Modifier,
    highlight: String? = null,
    editMm: Point2? = null,
    onEdit: (Point2) -> Unit = {},
) {
    val current by rememberUpdatedState(editMm)
    val edit by rememberUpdatedState(onEdit)
    val editing = editMm != null
    fun mapping(s: IntSize) = BoardMapping(profile, s.width.toFloat(), s.height.toFloat())
    Canvas(
        modifier
            .pointerInput(editing, profile) {
                if (editing) detectTapGestures { edit(mapping(size).toMm(it)) }
            }
            .pointerInput(editing, profile) {
                if (editing) {
                    detectDragGestures { change, drag ->
                        change.consume()
                        val m = mapping(size)
                        val p = current ?: return@detectDragGestures
                        edit(Point2(p.x + drag.x / m.scale, p.y - drag.y / m.scale))
                    }
                }
            },
    ) {
        val m = BoardMapping(profile, size.width, size.height)
        val scale = m.scale
        val c = m.c

        drawCircle(BoardBlack, radius = (m.outerMm * scale).toFloat(), center = c)
        val sectorDeg = Math.toDegrees(BoardDimensions.SECTOR_ANGLE).toFloat()
        fun ringWedges(radiusMm: Double, even: Color, odd: Color) {
            val r = (radiusMm * scale).toFloat()
            for (i in 0 until BoardDimensions.SECTOR_COUNT) {
                val centerDeg = Math.toDegrees(BoardDimensions.sectorCenterAngle(i)).toFloat()
                // Scheibenwinkel gegen den Uhrzeigersinn, Bildschirm im Uhrzeigersinn (y nach unten)
                drawArc(
                    color = if (i % 2 == 0) even else odd,
                    startAngle = -(centerDeg + sectorDeg / 2f),
                    sweepAngle = sectorDeg,
                    useCenter = true,
                    topLeft = Offset(c.x - r, c.y - r),
                    size = Size(2 * r, 2 * r),
                )
            }
        }
        ringWedges(profile.doubleOuterMm, BoardRed, BoardGreen)
        ringWedges(profile.doubleInnerMm, BoardBlack, BoardCream)
        ringWedges(profile.tripleOuterMm, BoardRed, BoardGreen)
        ringWedges(profile.tripleInnerMm, BoardBlack, BoardCream)
        drawCircle(BoardGreen, radius = (BoardDimensions.OUTER_BULL_RADIUS * scale).toFloat(), center = c)
        drawCircle(BoardRed, radius = (BoardDimensions.DOUBLE_BULL_RADIUS * scale).toFloat(), center = c)

        val wire = 1.dp.toPx()
        for (r in listOf(profile.doubleOuterMm, profile.doubleInnerMm, profile.tripleOuterMm, profile.tripleInnerMm,
            BoardDimensions.OUTER_BULL_RADIUS, BoardDimensions.DOUBLE_BULL_RADIUS)) {
            drawCircle(WireColor, radius = (r * scale).toFloat(), center = c, style = Stroke(wire))
        }
        for (i in 0 until BoardDimensions.SECTOR_COUNT) {
            val a = BoardDimensions.wireAngle(i)
            drawLine(WireColor, m.toPx(Point2(BoardDimensions.OUTER_BULL_RADIUS * cos(a), BoardDimensions.OUTER_BULL_RADIUS * sin(a))),
                m.toPx(Point2(profile.doubleOuterMm * cos(a), profile.doubleOuterMm * sin(a))), wire)
        }
        drawNumbers(profile, scale, c)

        // Darts der Runde: hervorgehobener größer; bestätigt gefüllt, geschätzt hohl und gestrichelt
        for (d in darts) {
            if (editMm != null && d.image == highlight) continue
            val p = m.toPx(d.boardMm)
            val r = if (d.image == highlight) 9.dp.toPx() else 6.dp.toPx()
            if (d.confirmed) {
                drawCircle(Color.White, radius = r + 2.dp.toPx(), center = p)
                drawCircle(if (d.byPlayer) Accent else DartBlue, radius = r, center = p)
            } else {
                drawCircle(Color.Black, radius = r + 2.dp.toPx(), center = p, style = Stroke(4.dp.toPx()))
                drawCircle(Warning, radius = r + 2.dp.toPx(), center = p,
                    style = Stroke(3.dp.toPx(), pathEffect = PathEffect.dashPathEffect(floatArrayOf(6f, 5f))))
                drawCircle(Warning, radius = 2.dp.toPx(), center = p)
            }
        }
        // Korrektur-Markierung: Fadenkreuz
        if (editMm != null) {
            val p = m.toPx(editMm)
            val r = 14.dp.toPx()
            drawCircle(Color.Black, radius = r, center = p, style = Stroke(5.dp.toPx()))
            drawCircle(Color.White, radius = r, center = p, style = Stroke(2.5.dp.toPx()))
            drawLine(Color.White, Offset(p.x - r * 1.6f, p.y), Offset(p.x - r * 0.5f, p.y), 2.dp.toPx())
            drawLine(Color.White, Offset(p.x + r * 0.5f, p.y), Offset(p.x + r * 1.6f, p.y), 2.dp.toPx())
            drawLine(Color.White, Offset(p.x, p.y - r * 1.6f), Offset(p.x, p.y - r * 0.5f), 2.dp.toPx())
            drawLine(Color.White, Offset(p.x, p.y + r * 0.5f), Offset(p.x, p.y + r * 1.6f), 2.dp.toPx())
            drawCircle(Color.White, radius = 2.dp.toPx(), center = p)
        }
    }
}

private fun DrawScope.drawNumbers(profile: BoardProfile, scale: Float, c: Offset) {
    val paint = android.graphics.Paint().apply {
        color = Color.White.toArgb()
        textSize = 13.dp.toPx()
        textAlign = android.graphics.Paint.Align.CENTER
        isAntiAlias = true
        isFakeBoldText = true
    }
    val rMm = profile.doubleOuterMm + 14.0
    drawIntoCanvas { canvas ->
        for (i in 0 until BoardDimensions.SECTOR_COUNT) {
            val a = BoardDimensions.sectorCenterAngle(i)
            val x = c.x + (rMm * cos(a) * scale).toFloat()
            val y = c.y - (rMm * sin(a) * scale).toFloat() + paint.textSize / 3f
            canvas.nativeCanvas.drawText(BoardDimensions.SECTORS[i].toString(), x, y, paint)
        }
    }
}
