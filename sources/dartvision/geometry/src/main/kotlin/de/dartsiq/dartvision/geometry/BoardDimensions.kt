package de.dartsiq.dartvision.geometry

import kotlin.math.PI

/**
 * Maße einer Standard-Steeldartscheibe (WDF/PDC) in Millimetern, gemessen ab Mitte Bull bis
 * Mitte bzw. Innenkante der Drähte, wie üblich angegeben.
 *
 * Scheibenkoordinaten: Ursprung im Bull, x nach rechts, y nach oben, die 20 liegt oben (+y).
 */
object BoardDimensions {
    const val DOUBLE_BULL_RADIUS = 6.35
    const val OUTER_BULL_RADIUS = 15.9
    const val TRIPLE_INNER_RADIUS = 99.0
    const val TRIPLE_OUTER_RADIUS = 107.0
    const val DOUBLE_INNER_RADIUS = 162.0
    const val DOUBLE_OUTER_RADIUS = 170.0

    /** Ringkanten, an denen die Kalibrierung Farbübergänge misst (von innen nach außen). */
    val RING_RADII = doubleArrayOf(
        DOUBLE_BULL_RADIUS,
        OUTER_BULL_RADIUS,
        TRIPLE_INNER_RADIUS,
        TRIPLE_OUTER_RADIUS,
        DOUBLE_INNER_RADIUS,
        DOUBLE_OUTER_RADIUS,
    )

    /** Zahlen im Uhrzeigersinn, beginnend oben. */
    val SECTORS = intArrayOf(20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5)

    const val SECTOR_COUNT = 20
    const val SECTOR_ANGLE = 2.0 * PI / SECTOR_COUNT

    /** Winkel (Scheibenkoordinaten, Radiant) der Mitte des Sektors mit Index [index] (0 = 20). */
    fun sectorCenterAngle(index: Int): Double = PI / 2.0 - index * SECTOR_ANGLE

    /**
     * Winkel der Drahtgrenze zwischen Sektor [index] und dem im Uhrzeigersinn folgenden Sektor.
     * Index 0 = Grenze zwischen 20 und 1.
     */
    fun wireAngle(index: Int): Double = sectorCenterAngle(index) - SECTOR_ANGLE / 2.0

    /** Sektor-Index (0..19) für einen Winkel in Scheibenkoordinaten. */
    fun sectorIndexAt(angle: Double): Int {
        // Abstand im Uhrzeigersinn von der oberen Grenze des Sektors 20
        val fromTop = PI / 2.0 + SECTOR_ANGLE / 2.0 - angle
        val turns = fromTop / (2.0 * PI)
        val normalized = (turns - kotlin.math.floor(turns)) * 2.0 * PI
        return (normalized / SECTOR_ANGLE).toInt().coerceIn(0, SECTOR_COUNT - 1)
    }

    fun sectorNumberAt(angle: Double): Int = SECTORS[sectorIndexAt(angle)]
}
