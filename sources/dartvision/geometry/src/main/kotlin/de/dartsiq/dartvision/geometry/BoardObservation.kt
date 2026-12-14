package de.dartsiq.dartvision.geometry

/** Messung im Kamerabild (Pixel), deren Lage auf der Scheibe bekannt ist. */
sealed interface BoardObservation {
    val image: Point2
    val weight: Double

    /** Bildpunkt liegt auf einer Ringkante mit Radius [radiusMm]. */
    data class OnRing(
        override val image: Point2,
        val radiusMm: Double,
        override val weight: Double = 1.0,
    ) : BoardObservation

    /** Bildpunkt liegt auf dem Draht [wireIndex] (siehe [BoardDimensions.wireAngle]). */
    data class OnWire(
        override val image: Point2,
        val wireIndex: Int,
        override val weight: Double = 1.0,
    ) : BoardObservation

    /** Bildpunkt entspricht genau dem Scheibenpunkt [board] (z. B. Bull-Mitte). */
    data class AtPoint(
        override val image: Point2,
        val board: Point2,
        override val weight: Double = 1.0,
    ) : BoardObservation
}
