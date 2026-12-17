package de.dartsiq.dartvision.vision.calibration

import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import kotlin.math.PI
import kotlin.math.abs
import kotlin.math.cos
import kotlin.math.max
import kotlin.math.min
import kotlin.math.sin

/**
 * Automatischer Zoom: so weit vergrößern, dass die Scheibe (äußerer Doppelring + Rand) das Bild gut ausfüllt,
 * höchstens [maxZoom]. Der Zoom schneidet mittig aus dem Sensorbild aus (digital zwischen 1× und 2×); die Scheibe
 * muss mit Rand im Ausschnitt bleiben.
 */
object AutoZoom {
    /** mm Rand um den äußeren Doppelring, der im Bild bleiben soll (Zahlenring). */
    const val MARGIN_MM = 30.0

    /** Anteil der halben Bildbreite/-höhe, den die Scheibe höchstens einnehmen soll. */
    const val FILL = 0.92

    /** Erst ab dieser Änderung wird der Zoom verstellt (keine Pendelei). */
    const val MIN_CHANGE = 0.05

    /**
     * Zoom, bei dem die Scheibe (Radius [boardRadiusMm] + Rand) gerade mit [FILL] ins Bild passt.
     * [boardFromImage] stammt aus einer Aufnahme mit [currentZoom].
     */
    fun suggest(
        boardFromImage: Homography,
        boardRadiusMm: Double,
        width: Int,
        height: Int,
        currentZoom: Double,
        maxZoom: Double,
        minZoom: Double = 1.0,
    ): Double {
        val imageFromBoard = boardFromImage.inverse()
        val cx = width / 2.0
        val cy = height / 2.0
        val r = boardRadiusMm + MARGIN_MM
        var scale = Double.MAX_VALUE
        for (k in 0 until 72) {
            val a = 2 * PI * k / 72
            val p = imageFromBoard.mapOrNull(Point2(r * cos(a), r * sin(a))) ?: continue
            val dx = abs(p.x - cx)
            val dy = abs(p.y - cy)
            if (dx > 1e-6) scale = min(scale, cx / dx)
            if (dy > 1e-6) scale = min(scale, cy / dy)
        }
        if (scale == Double.MAX_VALUE) return currentZoom
        return (currentZoom * scale * FILL).coerceIn(minZoom, max(minZoom, maxZoom))
    }

    /** Lohnt sich die Änderung von [current] auf [suggested]? */
    fun shouldChange(current: Double, suggested: Double): Boolean = abs(suggested - current) >= MIN_CHANGE
}
