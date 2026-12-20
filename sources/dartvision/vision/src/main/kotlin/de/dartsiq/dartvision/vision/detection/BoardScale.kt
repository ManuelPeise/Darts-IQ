package de.dartsiq.dartvision.vision.detection

import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import kotlin.math.abs
import kotlin.math.min
import kotlin.math.sqrt

/** Mittlere Auflösung (Pixel je mm auf der Scheibe) am Bildpunkt [image]; gilt für eine Abbildung Bild → Scheibe. */
fun Homography.pxPerMmAt(image: Point2): Double {
    val toImage = inverse()
    val b = map(image)
    val c = toImage.map(b)
    val ex = toImage.map(Point2(b.x + 1, b.y)) - c
    val ey = toImage.map(Point2(b.x, b.y + 1)) - c
    return sqrt(abs(ex.x * ey.y - ex.y * ey.x))
}

/** Auflösung in der Mitte der Scheibe. */
fun Homography.pxPerMm(): Double = pxPerMmAt(inverse().map(Point2.ORIGIN))

/**
 * Die Pixelgrenzen der Erkennung sind an Fotos mit 3,7 bis 6,8 px/mm geprüft. Steht das Handy weiter weg, sind Darts im
 * Bild kleiner: Dann schrumpfen die Grenzen mit. Nach oben bleiben sie, wie sie geprüft sind.
 */
object BoardScale {
    const val CHECKED_PX_PER_MM = 3.6

    /** Verkleinerung für Längen; Flächen mit dem Quadrat. */
    fun factor(pxPerMm: Double): Double = min(1.0, pxPerMm / CHECKED_PX_PER_MM)
}
