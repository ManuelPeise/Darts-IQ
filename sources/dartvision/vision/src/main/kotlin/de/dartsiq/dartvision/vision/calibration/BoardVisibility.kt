package de.dartsiq.dartvision.vision.calibration

import de.dartsiq.dartvision.geometry.BoardDimensions
import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.max
import kotlin.math.min
import kotlin.math.sin
import kotlin.math.sqrt

/** Bewertung, wie gut die Scheibe aus der aktuellen Kameraposition zu sehen ist. */
data class VisibilityReport(
    /** Kleinste Auflösung auf der Scheibe (Pixel pro mm, in der am stärksten gestauchten Richtung). */
    val minPxPerMm: Double,
    val maxPxPerMm: Double,
    /** Verhältnis kurze/lange Achse der Scheibe im Bild (1 = frontal). */
    val aspect: Double,
    val fullyInImage: Boolean,
    /** Anteil gefundener Ring- bzw. Drahtmessungen (0..1). */
    val ringCoverage: Double,
    val wireCoverage: Double,
    val warnings: List<String>,
) {
    val isGood: Boolean get() = warnings.isEmpty()
}

/** Prüft Abstand, Vollständigkeit, Blickwinkel und Sichtbarkeit anhand einer Kalibrierung. */
object BoardVisibility {
    /** Vorläufige Grenzen – werden mit der Dart-Erkennung (Phase 3) festgelegt. */
    /** Hinweis ab hier (17.12. von 2,5 gesenkt: ohne Zoom darf die Scheibe kleiner sein; Genauigkeit sinkt etwas). */
    const val MIN_PX_PER_MM = 2.0
    const val MIN_ASPECT = 0.55
    const val MIN_COVERAGE = 0.7

    /** Maximal mögliche Messungen (2 Bänder × 360 Winkel bzw. 20 Drähte × 18 Radien). */
    private const val MAX_RING_SAMPLES = 720.0
    private const val MAX_WIRE_SAMPLES = 360.0

    fun assess(c: BoardCalibration): VisibilityReport {
        val imageFromBoard = c.boardFromImage.inverse()

        // Lokale Auflösung an Bull und auf dem Außenring
        var minScale = Double.MAX_VALUE
        var maxScale = 0.0
        val probes = listOf(Point2.ORIGIN) + (0 until 8).map {
            val a = 2 * PI * it / 8
            Point2(160 * cos(a), 160 * sin(a))
        }
        for (p in probes) {
            val (s1, s2) = localScale(imageFromBoard, p)
            minScale = min(minScale, s2)
            maxScale = max(maxScale, s1)
        }
        val (bullMax, bullMin) = localScale(imageFromBoard, Point2.ORIGIN)
        val aspect = bullMin / bullMax

        // Ganze Scheibe (knapp außerhalb des Double-Rings) im Bild?
        val margin = 5.0
        val outer = BoardDimensions.DOUBLE_OUTER_RADIUS + 3
        val fullyInImage = (0 until 72).all {
            val a = 2 * PI * it / 72
            val q = imageFromBoard.mapOrNull(Point2(outer * cos(a), outer * sin(a)))
            q != null && q.x >= margin && q.y >= margin && q.x <= c.imageWidth - margin && q.y <= c.imageHeight - margin
        }

        val ringCoverage = (c.rings.count / MAX_RING_SAMPLES).coerceAtMost(1.0)
        val wireCoverage = (c.wires.count / MAX_WIRE_SAMPLES).coerceAtMost(1.0)

        val warnings = buildList {
            if (!fullyInImage) add("Scheibe nicht vollständig im Bild – Kamera ausrichten")
            if (minScale < MIN_PX_PER_MM) {
                add("Scheibe zu weit entfernt (%.1f px/mm, mindestens %.1f) – näher heran".format(java.util.Locale.ROOT, minScale, MIN_PX_PER_MM))
            }
            if (aspect < MIN_ASPECT) add("Blickwinkel zu flach – Kamera weiter vor die Scheibe stellen")
            if (ringCoverage < MIN_COVERAGE || wireCoverage < MIN_COVERAGE) {
                add("Scheibe nur teilweise erkannt (zu wenige Punkte an Ringen oder Drähten) – verdeckt sie etwas? Sonst Kamera leicht versetzen")
            }
        }
        return VisibilityReport(minScale, maxScale, aspect, fullyInImage, ringCoverage, wireCoverage, warnings)
    }

    /** Singulärwerte (groß, klein) der lokalen Abbildung Scheibe → Bild in Pixel pro mm. */
    private fun localScale(h: Homography, p: Point2): Pair<Double, Double> {
        val d = 0.5
        val c0 = h.map(p)
        val ex = (h.map(Point2(p.x + d, p.y)) - c0) * (1 / d)
        val ey = (h.map(Point2(p.x, p.y + d)) - c0) * (1 / d)
        // Singulärwerte der 2×2-Matrix [ex ey]
        val a = ex.x * ex.x + ex.y * ex.y
        val b = ex.x * ey.x + ex.y * ey.y
        val cc = ey.x * ey.x + ey.y * ey.y
        val tr = a + cc
        val disc = sqrt(max(0.0, tr * tr / 4 - (a * cc - b * b)))
        return sqrt(tr / 2 + disc) to sqrt(max(0.0, tr / 2 - disc))
    }
}
