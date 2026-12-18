package de.dartsiq.dartvision.ui

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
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
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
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
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import de.dartsiq.dartvision.detection.ThrowEntry
import de.dartsiq.dartvision.detection.ThrowUiState
import de.dartsiq.dartvision.geometry.BoardDimensions
import de.dartsiq.dartvision.geometry.BoardProfile
import de.dartsiq.dartvision.geometry.Point2
import de.dartsiq.dartvision.vision.detection.HitStatus
import kotlin.math.cos
import kotlin.math.sin

/**
 * Anzeige eines Darts auf dem Spielscreen. Alles stammt aus der Erkennung (Feld, Punkte über BoardField.score,
 * Position in Scheiben-mm, Status) – der Spielscreen berechnet nichts selbst.
 */
data class DartView(val label: String, val score: Int, val boardMm: Point2, val confirmed: Boolean)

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
        fun fromRound(state: ThrowUiState): ScoreboardState {
            val darts = state.round.mapNotNull { it.toDartView() }
            return ScoreboardState("Freies Spiel", darts, darts.sumOf { it.score })
        }

        private fun ThrowEntry.toDartView(): DartView? {
            val r = result ?: return null
            return DartView(r.field.label, r.field.score, r.boardMm, r.status == HitStatus.CONFIRMED)
        }
    }
}

private val BoardBlack = Color(0xFF1B1B1B)
private val BoardCream = Color(0xFFE9DFC4)
private val BoardRed = Color(0xFFD9363E)
private val BoardGreen = Color(0xFF2FBF71)
private val WireColor = Color(0xFFB8B8B8)

/** Spielscreen: Punkte des letzten Darts groß, Feld und Status, Scheibe mit den Darts der Runde, Rundensumme. */
@Composable
fun GameScreen(
    state: ThrowUiState,
    profile: BoardProfile?,
    statusText: String,
    statusOk: Boolean,
    onSetup: () -> Unit,
    modifier: Modifier = Modifier,
) {
    val board = ScoreboardState.fromRound(state)
    val last = board.roundDarts.lastOrNull()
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
            Text(statusText, color = Color.White, fontSize = 14.sp, modifier = Modifier.weight(1f))
            OutlinedButton(onClick = onSetup) { Text("Einrichten") }
        }
        Spacer(Modifier.height(12.dp))

        // Letzter Dart: Punkte im Mittelpunkt, darunter Feld und Status
        Text(
            last?.score?.toString() ?: "–",
            color = Color.White,
            fontSize = 120.sp,
            fontWeight = FontWeight.Bold,
            lineHeight = 120.sp,
        )
        Row(verticalAlignment = Alignment.CenterVertically) {
            Text(last?.label ?: "Warte auf Wurf", color = Color.White, fontSize = 32.sp, fontWeight = FontWeight.SemiBold)
            if (last != null) {
                Spacer(Modifier.width(12.dp))
                StatusChip(last.confirmed)
            }
        }
        if (state.info.isNotBlank()) {
            Text(state.info, color = Color(0xFF9AA4AE), fontSize = 13.sp, modifier = Modifier.padding(top = 4.dp))
        }
        Spacer(Modifier.height(12.dp))

        Box(Modifier.weight(1f).fillMaxWidth(), contentAlignment = Alignment.Center) {
            DartBoard(profile ?: BoardProfile.NOMINAL, board.roundDarts, Modifier.aspectRatio(1f))
        }

        Spacer(Modifier.height(12.dp))
        RoundRow(board)
    }
}

@Composable
private fun StatusChip(confirmed: Boolean) {
    val (color, text) = if (confirmed) Accent to "Bestätigt" else Warning to "Geschätzt"
    Text(
        text,
        color = Color.Black,
        fontSize = 16.sp,
        fontWeight = FontWeight.SemiBold,
        modifier = Modifier.clip(RoundedCornerShape(8.dp)).background(color).padding(horizontal = 10.dp, vertical = 4.dp),
    )
}

@Composable
private fun RoundRow(board: ScoreboardState) {
    Row(
        Modifier.fillMaxWidth().clip(RoundedCornerShape(12.dp)).background(Panel).padding(12.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        for (i in 0 until 3) {
            val d = board.roundDarts.getOrNull(i)
            Column(Modifier.weight(1f), horizontalAlignment = Alignment.CenterHorizontally) {
                Text(d?.label ?: "–", color = if (d == null) Color.Gray else if (d.confirmed) Color.White else Warning, fontSize = 22.sp, fontWeight = FontWeight.SemiBold)
                Text(d?.score?.toString() ?: "", color = Color(0xFF9AA4AE), fontSize = 14.sp)
            }
        }
        Column(Modifier.weight(1.2f), horizontalAlignment = Alignment.CenterHorizontally) {
            Text(board.roundTotal.toString(), color = Accent, fontSize = 34.sp, fontWeight = FontWeight.Bold)
            Text(board.remaining?.let { "Rest $it" } ?: "Runde", color = Color(0xFF9AA4AE), fontSize = 14.sp)
        }
    }
}

/**
 * Maßstabsgetreue Scheibe aus dem kalibrierten Profil (Bandlagen dieser Scheibe), Darts an ihrer Position in
 * Scheiben-mm (x nach rechts, y nach oben, 20 oben). Geschätzte Darts hohl und gestrichelt.
 */
@Composable
fun DartBoard(profile: BoardProfile, darts: List<DartView>, modifier: Modifier = Modifier) {
    Canvas(modifier) {
        val outerMm = profile.doubleOuterMm + 28.0 // Rand für die Zahlen
        val scale = (size.minDimension / 2f) / outerMm.toFloat()
        val c = Offset(size.width / 2f, size.height / 2f)
        fun toPx(p: Point2) = Offset(c.x + (p.x * scale).toFloat(), c.y - (p.y * scale).toFloat())

        drawCircle(BoardBlack, radius = (outerMm * scale).toFloat(), center = c)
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

        // Drähte
        val wire = 1.dp.toPx()
        for (r in listOf(profile.doubleOuterMm, profile.doubleInnerMm, profile.tripleOuterMm, profile.tripleInnerMm,
            BoardDimensions.OUTER_BULL_RADIUS, BoardDimensions.DOUBLE_BULL_RADIUS)) {
            drawCircle(WireColor, radius = (r * scale).toFloat(), center = c, style = Stroke(wire))
        }
        for (i in 0 until BoardDimensions.SECTOR_COUNT) {
            val a = BoardDimensions.wireAngle(i)
            drawLine(WireColor, toPx(Point2(BoardDimensions.OUTER_BULL_RADIUS * cos(a), BoardDimensions.OUTER_BULL_RADIUS * sin(a))),
                toPx(Point2(profile.doubleOuterMm * cos(a), profile.doubleOuterMm * sin(a))), wire)
        }
        drawNumbers(profile, scale, c)

        // Darts der Runde: letzter größer; bestätigt gefüllt, geschätzt hohl und gestrichelt
        darts.forEachIndexed { i, d ->
            val p = toPx(d.boardMm)
            val r = if (i == darts.lastIndex) 9.dp.toPx() else 6.dp.toPx()
            if (d.confirmed) {
                drawCircle(Color.White, radius = r + 2.dp.toPx(), center = p)
                drawCircle(Color(0xFF2A7FFF), radius = r, center = p)
            } else {
                drawCircle(Color.Black, radius = r + 2.dp.toPx(), center = p, style = Stroke(4.dp.toPx()))
                drawCircle(Warning, radius = r + 2.dp.toPx(), center = p,
                    style = Stroke(3.dp.toPx(), pathEffect = PathEffect.dashPathEffect(floatArrayOf(6f, 5f))))
                drawCircle(Warning, radius = 2.dp.toPx(), center = p)
            }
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
