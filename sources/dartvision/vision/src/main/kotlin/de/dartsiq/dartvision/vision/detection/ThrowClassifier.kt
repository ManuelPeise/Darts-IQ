package de.dartsiq.dartvision.vision.detection

import de.dartsiq.dartvision.geometry.BoardDimensions
import de.dartsiq.dartvision.geometry.BoardField
import de.dartsiq.dartvision.geometry.BoardProfile
import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import kotlin.math.abs
import kotlin.math.atan2
import kotlin.math.cos
import kotlin.math.floor
import kotlin.math.hypot
import kotlin.math.max
import kotlin.math.min
import kotlin.math.sin

/** Sicherheit eines erkannten Treffers. */
enum class HitStatus {
    /** Mindestens die Messunsicherheit von jeder Feldgrenze entfernt. */
    CONFIRMED,

    /** Nahe einer Feldgrenze oder Spitze nicht gesichert – Auswahl anbieten. */
    ESTIMATED,
}

/** Bewerteter Treffer. */
data class ThrowResult(
    val field: BoardField,
    /** Eintrittspunkt in Scheibenkoordinaten (mm), auf die gemessenen Drähte bezogen. */
    val boardMm: Point2,
    /** Abstand zur nächsten Feldgrenze (mm). */
    val boundaryMm: Double,
    val status: HitStatus,
    /** Infrage kommende Felder (bei CONFIRMED nur das erkannte), nach Bezeichnung sortiert. */
    val choices: List<BoardField>,
    val notes: List<String>,
)

/**
 * Bewertet die gefundene Spitze: misst die Drähte nahe der Spitze im Bild VOR dem Wurf
 * (dort noch nicht vom neuen Dart verdeckt) und prüft die Spitze gegen diese Linien
 * (Umsetzung von classify / wire_offset in tools/detect_reference.py).
 */
class ThrowClassifier(
    private val boardFromImage: Homography,
    private val profile: BoardProfile,
    private val params: DetectionParams = DetectionParams(),
) {
    private val imageFromBoard = boardFromImage.inverse()

    private val ringWires = doubleArrayOf(
        BoardDimensions.DOUBLE_BULL_RADIUS, BoardDimensions.OUTER_BULL_RADIUS,
        profile.tripleInnerMm, profile.tripleOuterMm, profile.doubleInnerMm, profile.doubleOuterMm,
    )

    private sealed interface Boundary {
        val distance: Double
        data class Ring(val radius: Double, override val distance: Double) : Boundary
        data class Radial(val angle: Double, override val distance: Double) : Boundary
    }

    fun fieldAt(boardMm: Point2): BoardField = BoardField.at(boardMm, profile)

    /** Felder rund um [boardMm] im Abstand ±[spread] mm (3×3-Raster), nach Bezeichnung sortiert. */
    fun fieldsAround(boardMm: Point2, spread: Double): List<BoardField> {
        val set = HashSet<BoardField>()
        for (dx in doubleArrayOf(-spread, 0.0, spread)) for (dy in doubleArrayOf(-spread, 0.0, spread)) {
            set += BoardField.at(boardMm + Point2(dx, dy), profile)
        }
        return set.sortedBy { it.label }
    }

    /**
     * [grayBefore]: Graustufen des Bildes vor dem Wurf. [detection]: Angaben der klassischen Spitzenverfolgung
     * (bei einer Modell-Spitze sind sie null und werden nicht geprüft).
     */
    fun classify(tip: Point2, grayBefore: GrayFrame, detection: DartDetection? = null): ThrowResult {
        val b = boardFromImage.map(tip)
        var corrected = b
        var minD = 99.0
        var spread = params.uncertaintyMeasuredMm
        val notes = ArrayList<String>()

        for (bd in nearbyBoundaries(b)) {
            val off = wireOffset(bd, b, grayBefore)
            if (off == null) {
                notes += "${kind(bd)} nicht messbar"
                spread = params.uncertaintyCalibrationMm
                minD = min(minD, abs(bd.distance) * params.uncertaintyMeasuredMm / params.uncertaintyCalibrationMm)
                continue
            }
            val normal = when (bd) {
                is Boundary.Radial -> Point2(-sin(bd.angle), cos(bd.angle))
                is Boundary.Ring -> b * (1.0 / b.length)
            }
            corrected -= normal * off
            minD = min(minD, abs(bd.distance - off))
            notes += "%s %+.2f mm -> %+.2f mm".format(java.util.Locale.ROOT, kind(bd), off, bd.distance - off)
        }

        val field = BoardField.at(corrected, profile)
        var status = if (minD >= params.uncertaintyMeasuredMm) HitStatus.CONFIRMED else HitStatus.ESTIMATED
        val ext = detection?.extensionPx
        // Ohne sichtbare Stahlspitze (verdeckt, Gruppe, Flight davor) ist der Eintrittspunkt nicht gesichert
        if (ext != null && ext < params.minTipPx && (detection.endRidge == null || detection.endRidge < params.tipRidgeEnd)) {
            status = HitStatus.ESTIMATED; notes += "Spitze nicht sichtbar"; spread = max(spread, params.uncertaintyCalibrationMm)
        }
        val maxExt = detection?.maxExtensionPx
        if (ext != null && maxExt != null && ext >= maxExt) {
            status = HitStatus.ESTIMATED; notes += "Spitze an Höchstlänge"; spread = max(spread, params.uncertaintyCalibrationMm)
        }
        val choices = if (status == HitStatus.CONFIRMED) listOf(field) else fieldsAround(corrected, spread)
        return ThrowResult(field, corrected, minD, status, choices, notes)
    }

    private fun kind(b: Boundary) = if (b is Boundary.Radial) "radial" else "ring"

    private fun nearbyBoundaries(b: Point2, maxD: Double = 3.0): List<Boundary> {
        val r = hypot(b.x, b.y)
        val a = atan2(b.y, b.x)
        val out = ArrayList<Boundary>()
        for (rr in ringWires) if (abs(r - rr) < maxD) out += Boundary.Ring(rr, r - rr)
        if (r > BoardDimensions.OUTER_BULL_RADIUS) {
            for (i in 0 until 20) {
                val wa = BoardDimensions.wireAngle(i)
                if (cos(a - wa) > 0) {
                    val d = r * sin(a - wa)
                    if (abs(d) < maxD) out += Boundary.Radial(wa, d)
                }
            }
        }
        return out
    }

    /** Versatz (mm) des im Bild gemessenen Drahts gegenüber der Kalibrierung, oder null. */
    private fun wireOffset(bd: Boundary, tipB: Point2, gray: GrayFrame): Double? {
        val step = 0.05
        val n = 101 // -2,5 … +2,5 mm
        val ws = DoubleArray(n) { -2.5 + it * step }
        val profileValues = DoubleArray(n)
        val offs = ArrayList<Double>()

        fun sample(p: Point2): Double {
            val q = imageFromBoard.map(p)
            val x0 = floor(q.x).toInt()
            val y0 = floor(q.y).toInt()
            val fx = q.x - x0
            val fy = q.y - y0
            return (gray.at(x0, y0) * (1 - fx) + gray.at(x0 + 1, y0) * fx) * (1 - fy) +
                (gray.at(x0, y0 + 1) * (1 - fx) + gray.at(x0 + 1, y0 + 1) * fx) * fy
        }

        when (bd) {
            is Boundary.Radial -> {
                val d = Point2(cos(bd.angle), sin(bd.angle))
                val nrm = Point2(-d.y, d.x)
                val r0 = tipB.x * d.x + tipB.y * d.y
                var t = r0 - 8.0
                while (t < r0 + 8.0 - 1e-9) {
                    if (t >= 17) {
                        for (i in 0 until n) profileValues[i] = sample(d * t + nrm * ws[i])
                        peak(profileValues, ws)?.let { offs += it }
                    }
                    t += 1.0
                }
            }
            is Boundary.Ring -> {
                val a0 = atan2(tipB.y, tipB.x)
                var t = -8.0
                while (t < 8.0 - 1e-9) {
                    val a = a0 + t / bd.radius
                    val d = Point2(cos(a), sin(a))
                    for (i in 0 until n) profileValues[i] = sample(d * (bd.radius + ws[i]))
                    peak(profileValues, ws)?.let { offs += it }
                    t += 1.0
                }
            }
        }
        return if (offs.size >= 4) DartDetector.median(offs) else null
    }

    /** Draht = schmale helle Linie, beidseitig (±0,8 mm) dunkler; gesucht ±1,5 mm um die Kalibrierlage. */
    private fun peak(raw: DoubleArray, ws: DoubleArray): Double? {
        val v = gaussian5(raw)
        val step = ws[1] - ws[0]
        val k = Math.rint(0.8 / step).toInt()
        val hh = DoubleArray(v.size) { -1e9 }
        for (i in k until v.size - k) if (abs(ws[i]) <= 1.5) hh[i] = v[i] - max(v[i - k], v[i + k])
        var best = 0
        for (i in 1 until hh.size) if (hh[i] > hh[best]) best = i
        if (hh[best] < params.wireContrast || best == 0 || best == hh.size - 1) return null
        if (hh[best - 1] < -1e8 || hh[best + 1] < -1e8) return null
        val den = hh[best - 1] - 2 * hh[best] + hh[best + 1]
        val off = if (den != 0.0) 0.5 * (hh[best - 1] - hh[best + 1]) / den else 0.0
        return ws[best] + off * step
    }

    private fun gaussian5(v: DoubleArray): DoubleArray {
        val k = doubleArrayOf(0.0625, 0.25, 0.375, 0.25, 0.0625)
        val n = v.size
        return DoubleArray(n) { i ->
            var s = 0.0
            for (j in 0..4) {
                var idx = i + j - 2
                if (idx < 0) idx = -idx
                if (idx >= n) idx = 2 * n - 2 - idx
                s += k[j] * v[idx]
            }
            s
        }
    }
}
