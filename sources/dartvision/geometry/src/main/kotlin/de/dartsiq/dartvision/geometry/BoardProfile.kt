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

    /**
     * Lage auf dieser Scheibe → gleiche Lage im Feld einer Scheibe mit Normmaßen. Nur so liegt ein Treffer im schmalen
     * Triple auch in Anzeige und Statistik im Triple, obwohl die Ringe dieser Scheibe etwas anders sitzen.
     */
    fun toNominal(p: Point2): Point2 = rescale(p, rings(this), rings(NOMINAL))

    /** Umkehrung von [toNominal], z. B. für Korrekturen vom Board. */
    fun fromNominal(p: Point2): Point2 = rescale(p, rings(NOMINAL), rings(this))

    private fun rings(p: BoardProfile) =
        doubleArrayOf(0.0, BoardDimensions.OUTER_BULL_RADIUS, p.tripleInnerMm, p.tripleOuterMm, p.doubleInnerMm, p.doubleOuterMm)

    private fun rescale(p: Point2, from: DoubleArray, to: DoubleArray): Point2 {
        val r = p.length
        if (r < 1e-9) return p
        val i = (1 until from.size).firstOrNull { r <= from[it] }
        val target = if (i == null) r - from.last() + to.last()
        else to[i - 1] + (r - from[i - 1]) / (from[i] - from[i - 1]) * (to[i] - to[i - 1])
        return p * (target / r)
    }

    companion object {
        val NOMINAL = BoardProfile()
    }
}
