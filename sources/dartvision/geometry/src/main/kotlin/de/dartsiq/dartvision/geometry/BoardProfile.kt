package de.dartsiq.dartvision.geometry

/**
 * Tatsächliche Lage der Farbbänder einer bestimmten Scheibe in mm (Bandmitte und sichtbare Breite).
 * Scheiben weichen von den Normmaßen ab; die Kalibrierung misst das Profil mit.
 * Maßstab ist die Mitte des Double-Bands ([doubleCenterMm], Norm 166 mm).
 */
data class BoardProfile(
    val tripleCenterMm: Double = (BoardDimensions.TRIPLE_INNER_RADIUS + BoardDimensions.TRIPLE_OUTER_RADIUS) / 2,
    val tripleWidthMm: Double = BoardDimensions.TRIPLE_OUTER_RADIUS - BoardDimensions.TRIPLE_INNER_RADIUS,
    val doubleCenterMm: Double = (BoardDimensions.DOUBLE_INNER_RADIUS + BoardDimensions.DOUBLE_OUTER_RADIUS) / 2,
    val doubleWidthMm: Double = BoardDimensions.DOUBLE_OUTER_RADIUS - BoardDimensions.DOUBLE_INNER_RADIUS,
) {
    val tripleInnerMm: Double get() = tripleCenterMm - tripleWidthMm / 2
    val tripleOuterMm: Double get() = tripleCenterMm + tripleWidthMm / 2
    val doubleInnerMm: Double get() = doubleCenterMm - doubleWidthMm / 2
    val doubleOuterMm: Double get() = doubleCenterMm + doubleWidthMm / 2

    companion object {
        val NOMINAL = BoardProfile()
    }
}
