package de.dartsiq.dartvision.geometry

import kotlin.math.atan2
import kotlin.math.hypot

/** Punkt bzw. Vektor in der Ebene (Bildpixel oder Scheiben-Millimeter, je nach Kontext). */
data class Point2(val x: Double, val y: Double) {
    operator fun plus(o: Point2) = Point2(x + o.x, y + o.y)
    operator fun minus(o: Point2) = Point2(x - o.x, y - o.y)
    operator fun times(f: Double) = Point2(x * f, y * f)

    val length: Double get() = hypot(x, y)

    /** Winkel in Radiant, mathematisch positiv (gegen den Uhrzeigersinn), 0 = +x. */
    val angle: Double get() = atan2(y, x)

    fun distanceTo(o: Point2) = hypot(x - o.x, y - o.y)

    companion object {
        val ORIGIN = Point2(0.0, 0.0)
    }
}
