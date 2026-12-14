package de.dartsiq.dartvision.geometry

import kotlin.math.cos
import kotlin.math.sin

/**
 * Lochkamera, die von der Seite auf die Scheibe schaut (Drehung um die senkrechte Achse).
 * Liefert die exakte Abbildung Scheibe (mm) → Bild (Pixel) für Tests.
 */
object SyntheticCamera {
    fun imageFromBoard(
        yawDegrees: Double = 40.0,
        focalPx: Double = 3000.0,
        cx: Double = 1530.0,
        cy: Double = 2040.0,
        distanceMm: Double = 950.0,
        offsetXMm: Double = 20.0,
        offsetYMm: Double = 60.0,
    ): Homography {
        val b = Math.toRadians(yawDegrees)
        // Spalten: Bild der Scheibenachsen x, y (y nach oben → Bild nach unten) und Verschiebung
        val m = arrayOf(
            doubleArrayOf(cos(b), 0.0, offsetXMm),
            doubleArrayOf(0.0, -1.0, offsetYMm),
            doubleArrayOf(-sin(b), 0.0, distanceMm),
        )
        val k = arrayOf(
            doubleArrayOf(focalPx, 0.0, cx),
            doubleArrayOf(0.0, focalPx, cy),
            doubleArrayOf(0.0, 0.0, 1.0),
        )
        val h = DoubleArray(9)
        for (i in 0..2) for (j in 0..2) {
            var s = 0.0
            for (t in 0..2) s += k[i][t] * m[t][j]
            h[i * 3 + j] = s
        }
        return Homography(h)
    }
}
